#!/bin/sh
# Run the approved reference lock, native component checks and full Bootstrap pixel gate on macOS.
set -eu

usage() {
    cat <<'USAGE'
Usage: RunApprovedWarmScaffold.sh --output NEW_DIRECTORY [--controls-only] [--project UNITY_PROJECT] [--unity EDITOR]
Requires macOS, a graphical user session, Unity 2022.3.62f2 with Mac build support, and python3 with Pillow.
--project selects the Unity source to render (default: the project containing this script).
The comparison always uses the approved references and tools beside this script.
--unity accepts the Unity executable or .app. --output must not already exist.
Exit 0 means the frame, clickable categories, navigation icons, and all 20 real screenshots match exactly.
--controls-only checks the native components and a dedicated sample Player, and skips the Bootstrap screens.
Component results do not test heading font distribution rights.
Exit 1 means a completed image comparison found differences. Exit 2 indicates a setup or capture failure.
USAGE
}

fail() {
    echo "$*" >&2
    exit 2
}

has_visual_report() {
    python3 -c 'import json,sys; sys.exit(0 if isinstance(json.load(open(sys.argv[1]))["passed"], bool) else 1)' "$1"
}

player_binary() {
    python3 -c 'import pathlib,plistlib,sys; p=pathlib.Path(sys.argv[1])/"Contents"; print(p/"MacOS"/plistlib.load((p/"Info.plist").open("rb"))["CFBundleExecutable"])' "$1"
}

tools_dir=$(CDPATH= cd "$(dirname "$0")" && pwd -P)
reference_project=$(dirname "$tools_dir")
project=$reference_project
unity=/Applications/Unity/Hub/Editor/2022.3.62f2/Unity.app/Contents/MacOS/Unity
output=
controls_only=0
while [ "$#" -gt 0 ]; do
    case "$1" in
        --help|-h) usage; exit 0 ;;
        --controls-only) controls_only=1; shift ;;
        --project|--unity|--output)
            [ "$#" -ge 2 ] && [ -n "$2" ] || fail "Missing value for $1"
            case "$1" in
                --project) project=$2 ;;
                --unity) unity=$2 ;;
                --output) output=$2 ;;
            esac
            shift 2 ;;
        *) fail "Unknown option $1" ;;
    esac
done
[ -n "$output" ] || { usage >&2; exit 2; }
project=$(CDPATH= cd "$project" && pwd -P) || fail "Could not open Unity project: $project"
[ -f "$project/Assets/Scenes/Bootstrap.unity" ] || fail "Bootstrap scene missing in $project"
case "$unity" in *.app) unity="$unity/Contents/MacOS/Unity" ;; esac
[ -x "$unity" ] || fail "Unity executable missing: $unity"
python3 -c 'from PIL import Image, ImageChops' || fail "python3 needs Pillow to compare native images."

[ ! -e "$output" ] && [ ! -L "$output" ] || fail "Use an output path that does not already exist: $output"

# Resolve links before creating anything, so builds or screenshots cannot be imported as game assets.
output=$(python3 -c 'from pathlib import Path; import sys; print(Path(sys.argv[1]).resolve())' "$output") || fail "Invalid output path"
for root in "$project" "$reference_project"; do
    case "$output/" in
        "$root/Assets/"*|"$root/Design/"*|"$root/Packages/"*|"$root/ProjectSettings/"*)
            fail "Choose an output directory outside Unity sources and design references." ;;
    esac
done
mkdir -p "$(dirname "$output")" || fail "Could not create parent of $output"
mkdir "$output" || fail "Use an output path that does not already exist: $output"

echo "Verifying the approved references"
python3 "$tools_dir/VerifyApprovedWarmUI.py" --check-baseline > "$output/baseline.json" ||
    fail "The approved reference lock failed. See $output/baseline.json"

echo "Rendering and measuring the native Unity calibration"
YARN_WARM_FRAME_OUTPUT="$output/frame" "$unity" -batchmode -quit -projectPath "$project" \
    -executeMethod YarnScapes.Editor.ApprovedWarmFrameProof.Render -logFile "$output/frame.log" ||
    fail "Unity could not render the frame calibration. See $output/frame.log"
frame_result=0
python3 "$tools_dir/CheckApprovedWarmFrame.py" --frames "$output/frame" > "$output/frame-report.json" || frame_result=$?
has_visual_report "$output/frame-report.json" ||
    fail "Native calibration report missing or incomplete. See $output/frame.log"

echo "Rendering the category strips and checking native pointer selection"
categories="$output/categories"
mkdir "$categories" || fail "Could not create $categories"
python3 "$tools_dir/CheckApprovedWarmCategories.py" --fixture "$categories/fixture.json" ||
    fail "Could not prepare category geometry from the locked layout."
YARN_WARM_CATEGORY_FIXTURE="$categories/fixture.json" YARN_WARM_CATEGORY_OUTPUT="$categories" \
    "$unity" -batchmode -quit -projectPath "$project" -executeMethod YarnScapes.Editor.ApprovedWarmCategoryProof.Render \
    -logFile "$output/categories.log" || fail "Native category rendering or pointer checks failed. See $output/categories.log"
category_result=0
python3 "$tools_dir/CheckApprovedWarmCategories.py" --captures "$categories" > /dev/null || category_result=$?
has_visual_report "$categories/result.json" ||
    fail "Category comparison or pointer result missing. See $output/categories.log"

echo "Rendering the three navigation buttons in each approved state and viewport"
navigation="$output/nav"
python3 "$tools_dir/CalibrateWarmNavButtons.py" --fixture "$navigation" ||
    fail "Could not prepare navigation geometry from the locked layout."
YARN_WARM_NAV_BUTTON_OUTPUT="$navigation" "$unity" -batchmode -quit -projectPath "$project" \
    -executeMethod YarnScapes.Editor.ApprovedWarmNavButtonProof.Render -logFile "$output/nav.log" ||
    fail "Unity could not render or click the navigation buttons. See $output/nav.log"
navigation_result=0
python3 "$tools_dir/CalibrateWarmNavButtons.py" --captures "$navigation" || navigation_result=$?
has_visual_report "$navigation/result.json" || fail "Navigation evidence is incomplete. See $output/nav.log"

echo "Capturing both controls together in the isolated standalone player"
controls="$output/player-controls"
control_app="$output/Controls.app"
python3 "$tools_dir/CheckApprovedWarmControlPlayer.py" --fixture "$controls" || fail "Could not prepare the controls player fixture."
YARN_WARM_CONTROL_APP="$control_app" "$unity" -batchmode -quit -projectPath "$project" \
    -executeMethod YarnScapes.Editor.ApprovedWarmControlPlayerBuild.Build -logFile "$output/control-build.log" ||
    fail "Could not build the sample player. See $output/control-build.log"
control_bin=$(player_binary "$control_app") || fail "Cannot locate the sample player."
"$control_bin" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
    --warm-controls-output "$controls" -logFile "$output/control-player.log" || fail "Sample capture failed. See $output/control-player.log"
control_result=0
python3 "$tools_dir/CheckApprovedWarmControlPlayer.py" --captures "$controls" || control_result=$?
has_visual_report "$controls/result.json" || fail "Sample player result is incomplete. See $output/control-player.log"
controls_passed=0
if [ "$frame_result" -eq 0 ] && [ "$category_result" -eq 0 ] && [ "$navigation_result" -eq 0 ] && [ "$control_result" -eq 0 ]; then
    controls_passed=1
fi
if [ "$controls_only" -eq 1 ]; then
    [ "$controls_passed" -eq 1 ] || { echo "Native controls differ. See $output" >&2; exit 1; }
    echo "Native controls matched at all five viewports. See $controls/result.json"
    exit 0
fi

echo "Building and launching the Bootstrap player"
app="$output/ApprovedWarm.app"
"$unity" -batchmode -quit -projectPath "$project" -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build \
    -approvedWarmBuildPath "$app" -logFile "$output/build.log" ||
    fail "Unity build failed. See $output/build.log"
executable=$(player_binary "$app") || fail "Could not locate the built player in $app"
capture_result=0
"$executable" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 \
    --approved-warm-output "$output/actual" -logFile "$output/player.log" || capture_result=$?

echo "Comparing all 20 Bootstrap frames against the approved references"
comparison_result=0
python3 "$tools_dir/VerifyApprovedWarmUI.py" --actual "$output/actual" --output "$output/comparison" || comparison_result=$?
[ -f "$output/comparison/report.json" ] && [ -f "$output/comparison/index.html" ] ||
    fail "Could not generate comparison reports in $output/comparison"
[ "$capture_result" -eq 0 ] || fail "Unity capture failed. See $output/player.log and $output/comparison/index.html"
if [ "$controls_passed" -ne 1 ] || [ "$comparison_result" -ne 0 ]; then
    echo "Visual acceptance failed. See $controls/result.json and $output/comparison/index.html" >&2
    exit 1
fi
echo "Frame, categories, navigation and all 20 Bootstrap screenshots passed. See $output/comparison/index.html"
