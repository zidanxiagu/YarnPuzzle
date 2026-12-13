# YarnScapes Offline Core

## Subject album (2026-12-12)

The playable collection contains 14 pieces. Ginger Kitten retains its original artwork, chart ID and saved stitches. Each of the 13 themes also has a new knitted subject. Gallery, collection and completion previews fit the full subject against a shared warm white background (`#F6F3ED`). The kitten has its own transparent album cutout in `Assets/Resources/LevelArtwork/Subjects/`.

Library, featured and collection thumbnails start in grayscale. Each saved stitch reveals the original color at its position. Completing the piece reveals the entire image in color, including the fine fibers around its edge.

Rebuild the catalog and the new charts with `python3 Tools/BuildGalleryCollection.py` (Pillow required). Use `--check` to verify them. The 13 new 40×40 charts derive their playable cells from the PNG alpha mask. Archived gallery resources and their previous catalogs live in `Design/Archive/RetiredGallery/` outside the player’s Resources folders.


## Stitch and spool feedback (2026-12-13)

The [current mix](Acceptance/2026-12-13/b2-volume-plus3/Plus3.wav) raises the music
and all five effects by 3 dB relative to the [balanced recording](Acceptance/2026-12-13/b2-audio-mix/Balanced.wav).
The [earlier audio comparison](Acceptance/2026-12-13/b2-audio-mix/index.html) includes
both Unity listener recordings with music enabled, from the first spool pick
to the end of the reveal. The [earlier C + 4 recording](Acceptance/2026-12-13/b2-c4/C4.mp4)
shows the stitch animation with music muted before the volume changes.
[Slow motion](Acceptance/2026-12-13/b2-stitch-feedback/Settle.mp4) shows the same
flower and empty spool at one third speed.

- The reel, outlet and shadow tilt together about the lower rim. A damped spring
  responds to the unwinding yarn. The number and button stay still.
- WeavingAudio plays C (fine thread through the needle) across all active
  needles. Cue 4 (a short shimmer) plays with the region highlight. Its
  700 ms tail can continue after the sweep stops. Nearly simultaneous
  finishes share a shimmer. Mismatches and spool selection keep their own cues.
- Run `python3 Tools/BakeWeavingAudio.py` with NumPy and SciPy to rebuild
  the five effects from the masters in `Design/Audio/Weaving` and the cue
  synthesizer. The reference is the loudest K-weighted 100 ms of C at normal
  tension. The two needle sounds and the final reward are balanced separately
  in the 4.60 s settlement clip. Edit the masters to avoid compounding gains.
- The original music loop stays intact. `MusicLevels` in `YarnScapesRuntime`
  interpolates the measured gain for each three-second phrase. Recheck these
  levels if the track changes. The settlement fade takes precedence.
  Keep `MusicOutputGain` in sync with `OUTPUT_GAIN_DB` in the audio bake.
  Both apply the output boost once, after balancing.
- Each needle tracks its own committed cells. After a region finishes, those loops
  catch the light for up to 580 ms. A temporary mask keeps this separate from saved
  progress and the fitted overview. Reduce motion leaves a brief stationary tint.
- The last stitch on each spool requests a single light touch, including the last
  color of the artwork. The result animation skips a second pulse. Haptic feedback
  can be switched off independently of sound and movement.

The opt-in Bootstrap player run with `--approved-warm-output <fresh-directory> --b2-review`
checks concurrent patches, sound and motion settings, single-color completion,
the last stitch, and manual color selection. The desktop `--b2-feedback` mode
uses a separate test save and writes RGBA frames, timing CSVs and the game mix
as floating-point PCM. Allow several GB for raw footage. Native haptic strength
must be evaluated on physical devices.

For an audio-only run, add `--full-mix` to `--approved-warm-output <fresh-directory> --b2-feedback`.
This plays the final two patches of the sunflower with music and effects enabled
and writes interleaved float PCM to `mix.f32`. The player log includes the
sample rate, channel count and build ID.

## Historical artwork integration (2026-11-20)

All 103 local playable levels now load their approved 1254×1254 artwork from
`Assets/Resources/LevelArtwork/Approved/`. These files are byte-identical to
`../aigc/level-art-style-2026-11-19/images/`; SHA-256 provenance is recorded in
`Assets/Resources/LevelArtwork/approved-artwork.json`.
`Tools/ImportApprovedLevelArtwork.py` verifies source hashes and catalog coverage
before copying. `ApprovedArtworkImport` preserves resolution, sRGB and uncompressed
color; no mipmaps, resizing or additional dye pass are used.

`LevelArtwork` shares and releases textures by level ID. `KnitGalleryPreview` uses
an untinted image for home, resume, daily, collection and completion art. Thumbnails
show the complete artwork centered at 94% of the fitted size. `ArtworkThumbnail`
extends a narrow strip of the same image's outer fabric to fill the rounded slot,
so the subject is neither cropped nor stretched and there are no side bars.
Full artwork and gameplay views retain the complete image.

Each thumbnail also reserves a 38-unit footer for its saved progress state:
`Completed` (green), `In progress · N%` (gold) or `Not started` (ivory).
The footer does not cover the artwork or intercept clicks. Home, featured/resume
and collection cards read the same save record when rebuilt after gameplay;
zero progress remains unstarted and incomplete work never displays 100%.
Unavailable catalog placeholders retain `Coming soon`.
[Status examples on home](Acceptance/2026-11-20/thumbnail-status/runtime-theme/01-home.png)
and [completed collection](Acceptance/2026-11-20/thumbnail-status/runtime-theme/05-collection.png).
The status integration passed 34 UI checks and 25 gameplay checks, including fresh
state, the first saved weave and natural completion; see
[verification](Acceptance/2026-11-20/thumbnail-status/verification.json).

The accepted UI layout and control assets remain intact.
The thumbnail fill correction is captured in
[home](Acceptance/2026-11-20/thumbnail-centered/runtime/01-home.png) and
[collection](Acceptance/2026-11-20/thumbnail-centered/runtime/05-collection.png).


The gameplay board uses `BoardViewSettings.RevealFilledArtwork` and the
`ArtworkReveal` shader. Filled cells show the approved image, unfinished cells show
a desaturated guide with the existing number overlays, and nonpaintable background
is visible immediately. Original grids, palette IDs, connected-region routing,
progress saving, reset and restore are retained. The plush appearance is baked into
the approved image; it is not reconstructed with the old 3D yarn geometry. The old
renderer remains available to other WeaveKit consumers and levels without this art.

Run **YarnScapes / Verify Approved Artwork and Build Mac** to check all 103 hashes
and import settings, mask orientation, selection, restore/reset and completed-image
GPU fidelity, then run the existing core checks and build
`Builds/YarnScapes-ApprovedArtwork.app`. Evidence is written to
`Acceptance/2026-11-20/approved-level-artwork/`. Runtime theme and framework captures
use isolated saves; historical visual results below do not describe this renderer.

The macOS verification passed: 215 artwork/build checks, 30 theme checks,
22 gameplay checks and 6 restart checks, with no runtime failures. The completed
shader matched the direct PNG render with a maximum RGB byte difference of zero.
All 107 level/configuration JSON files are unchanged. See
[integration results](Acceptance/2026-11-20/approved-level-artwork/integration-checks.json),
[home](Acceptance/2026-11-20/approved-level-artwork/runtime-theme/01-home.png),
[playable board](Acceptance/2026-11-20/approved-level-artwork/runtime-theme/03-gameplay.png),
[collection](Acceptance/2026-11-20/approved-level-artwork/runtime-theme/05-collection.png)
and [natural completion](Acceptance/2026-11-20/approved-level-artwork/runtime-framework/06_complete.png).
The full-art board capture `03c-gameplay-completed-art.png` is an explicit rendering
fixture; its HUD retains the seeded 68% progress. Mobile devices were not tested in
this pass.


## Historical Round-7 UI and wool correction (2026-11-19)

The UI source remains `../aigc/market-study-2026-11-17/round-7-selected-ui`.
The current gallery material source is the user's collection-page reference,
`Design/References/2026-11-19/rounded-chenille/collection-material-reference.png`.
The latest side-by-side color target and rejected gray result are saved in
`Design/References/2026-11-19/bright-yarn-color/`.
`Round7Surface` supplies individual control skins and dynamic progress. `ReferenceInk`
keeps reference glyph/icon shading within transparent coverage; alternate states and
changing text remain native controls. No complete reference page is displayed.
Dynamic text and reconstructed blank panel regions are not pixel-identical.

`CozyYarnPalette.Soft` supplies bright chromatic dyes, charcoal outlines and warm
whites to the board, spools and thumbnails. Its former 16% saturation reduction is
removed; midtones are lifted while preserving the hue and ordering of palette IDs.
`GalleryBackground` supplies clear sky blue, candy pink, spring green and apricot,
with subject/category-specific backdrops instead of a shared dusty teal fallback.
The gallery shader preserves the neutral loop relief, removes the extra 7% exposure
reduction and adds highlights only within available color headroom. There is no
gray/white overlay over the dyes. The playable board retains one paired stitch per source
cell. Full-board thumbnail bakes lost their fibers at the actual home-card size.
The gallery uses `GalleryYarnDye` to retain the original cells' colors and outline,
plus `GalleryPlush` with the rounded, velvety `rounded-chenille-v1` neutral material.
The built-in image generator created only this grayscale textile swatch; no level
illustration was regenerated. Prompt and provenance live beside the reference.
Its six paired columns and eight rows repeat twice across the original image width;
the square material aspect stays intact. This gives 24 visible rounded lobes across
the source image width. Background and subject use continuous matching fabric phase,
with lower background contrast and no sticker drop shadow. Home, resume and collection
cards share this rendering path. Original maps, palette IDs, silhouettes and fill
groups remain unchanged. Overview stitch pitch differs from the playable board.

Use **YarnScapes / Material Study / Preview Native Knit** for four sample renders
and close-ups of the playable board's earlier material. **YarnScapes / Build T1 C1
Mac Preview** checks the rounded chenille asset and builds the current UI; it no
longer rebuilds the unused native thumbnail cache. `Tools/VerifyNativeGallery.py`
checks that historical cache, not the current gallery display path.

The native gallery cache remains a full-board reference, not the current thumbnail
display path. Current small-card captures and before/after comparison are in
`Acceptance/2026-11-19/bright-yarn-color/`. The previous `rounded-chenille/`, `plush-thumbnail-scale/`,
`native-gallery-and-ui/`, `round7-material-repair` and `collection-soft-yarn` results
are retained as historical evidence. Layout and interaction checks do not certify
material fidelity; review the actual-size captures.

## Approved warm UI scaffold (2026-12-12)

The [production UI comparison](Acceptance/2026-12-12/warm-game-complete/index.html) shows the Bootstrap player beside the approved Library, Daily, Collection and Weaving screens at five viewport sizes. It also covers settings, empty states, artwork details, completion and confirmation dialogs. The [design scaffold](Design/UIFidelity/ApprovedWarm/README.md) contains the layout measurements, native UGUI calibration and earlier captures.

The [production Library review](Acceptance/2026-12-12/warm-library-game/index.html) pairs the five approved viewports with native captures from Bootstrap, using the real catalog and seeded progress. The [isolated controls](Acceptance/2026-12-12/approved-warm-calibration/comparison/index.html) are also available. The [Baskerville verification](Design/UIFidelity/ApprovedWarm/HEADINGS.md) documents the two system faces used for local macOS previews and the pending distribution license.

## Earlier visual fidelity scaffold (2026-11-18)

The initial theme implementation below **does not meet the approved visual target**.
Use [the diagnosis and scaffold guide](Design/UIFidelity/README.md) and
[current visual evidence](Acceptance/2026-11-18/ui-fidelity/REPORT.md).
`Assets/Scenes/UIBlueprint.unity` and the three `Assets/Prefabs/UIBlueprint` prefabs
provide a separate native UGUI scaffold from a locked 941×1672 pixel contract.
The Unity menu **YarnScapes / UI Fidelity** generates prefabs, builds an isolated
preview, and opens reference/actual/overlay/difference comparison tools.
Missing assets, an unapproved font, reference-version mismatches and pixel differences
remain explicit blockers; structural/interaction tests cannot approve visual fidelity.

## Pre-migration game theme (2026-12-10)

The visual source for this earlier implementation was `../aigc/market-study-2026-11-17/round-7-selected-ui`.
The previous v3 result mixed a round-9 home image with round-7 game/collection;
its partial measurements must not be treated as approval against this target.

Production pages scale from a 941×1672 reference to the device safe area. Coral
actions, cyan selection controls and settings switches use navy text. Selected
categories and navigation tabs also carry an underline. A dark coral ring and
check badge identify the active spool. Restart confirmation uses a deep red
button with an ivory warning icon and caption. Progress bars use dark teal on
a light blue track. The original control skins and layout are documented in the
[unaltered reference / runtime comparison](Acceptance/2026-11-18/round7-alignment-v4/comparison.html)
and [scope and verification](Acceptance/2026-11-18/round7-alignment-v4/REPORT.md).

This is not full-page pixel approval: catalog artwork, dynamic type, logo and material
highlights still differ. Existing playable catalog data and player progress are retained.
No reference screen bitmap is displayed by the production UI.

Run **YarnScapes / Build T1 C1 Mac Preview** to build `Builds/YarnScapes-T1C1.app`
from Bootstrap. `Tools/BuildRound7Captions.py` regenerates caption/symbol contours
from the hash-locked Editor reference files. Typography fallback fonts and their
license/provenance are in `Assets/Resources/Fonts`.

## Current application framework (2026-11-16)

The default boot now opens the original three-tab Home structure: Library,
Daily, My. Library categories lead into the existing weaving engine; progress,
completion, replay confirmation, return navigation and settings are connected.
The APK snapshot contains 577 unique metadata entries in 15 categories plus
dated daily records; 103 entries have recovered playable local assets.
See [FRAMEWORK.md](FRAMEWORK.md) for configuration paths, evidence boundaries,
the editor catalog, and executable acceptance. The older reports below describe
earlier milestones and are not claims of full original-game parity.

Acceptance status on 2026-11-09: **FAILED**. This is a reconstruction prototype,
not a visually faithful version. See `Acceptance/2026-11-09/REPORT.md` and the
original runtime captures in that directory before evaluating completion.
The subsequent interaction repair is recorded separately under
`Acceptance/2026-11-09/interaction-fix`; it does not supersede the visual failure.

This is the first Unity reconstruction slice for the local YarnScapes APK set.
It implements only the offline pixel filling loop:

`load level -> choose color -> click matching cell -> weave connected region -> autosave -> completion placeholder`

The project uses Unity `2022.3.62f2` and has no online services, ads, subscriptions,
community, AI creation, or analytics.

## Reusable runtime package (2026-11-10)

Gameplay and reusable presentation now live in the embedded UPM package
[`Packages/com.weavekit.runtime`](Packages/com.weavekit.runtime/README.md).
Copy that whole folder into another project's `Packages/`, or add its
`package.json` through Package Manager. Import its Minimal Weave sample to run
a standalone two-color board without any YarnScapes level, UI, font or audio.

- `WeaveKit.Core` contains immutable grids, progress state, replaceable region
  routing and clock-free fill sessions. Its assembly has no Unity references.
- `WeaveKit.Unity` contains the board view, unscaled playback, viewport input,
  thread, independent pulse/flash and completion effects, and wool renderer.
  Colors, fonts, textures, shaders and timings are supplied explicitly.
- `Assets/Scripts/Presentation/YarnScapesComposition.cs` converts this project's
  recovered DTOs and loads its display palette/resources. `YarnScapesRuntime`
  retains screen composition, selection flow, audio and progress saving.
  Existing save JSON and level data remain compatible.

The package includes its shaders, filament map and thread strip, with import
metadata preserved. V8 shader sources and the active V3 filament map now reside
under `Packages/com.weavekit.runtime/Runtime/Resources/WeaveKit/Wool`; the thread
strip is under `.../WeaveKit`. The material generation scripts target these new
locations. Earlier `Record*Delivery` scripts and reports are historical records
of their pre-refactor source paths, not current release tooling.

Run **YarnScapes/Verify WeaveKit and Build** for the core contract suite and
Windows build. Refactor evidence and the standalone reuse project are under
`Acceptance/2026-11-10/refactor-reuse-v1`. The package guide documents event order,
ownership, cancellation, optional flat rendering, and integration limits.

## Open and run

Level loading uses batched UI geometry for wool boards. Saved progress becomes
playable immediately, with display-colored knit previews while the original wool
geometry is rebuilt over subsequent frames. Run **YarnScapes / Verify Level Loading**
in the Editor for board timings, rendering/input checks, and a real saved-game
smoke test using an isolated temporary save. The report is written to
`Path.GetTempPath()/yarn-level-loading.json`; screenshots are in
`Path.GetTempPath()/yarn-loading-captures`. This menu enters Play Mode if necessary.

1. Open this folder in Unity 2022.3.62f2.
2. Open `Assets/Scenes/Bootstrap.unity`.
3. Press Play.

At full view, all unworked stitches matching the current spool appear in
charcoal against lighter gray yarn. No digits, next-region marker or hidden
button are shown. As cells grow from 16 to 18.25 logical pixels, the selected
numbers fade in white. At 22 to 27 pixels, other numbers fade in to two-thirds
opacity so they remain secondary. The yarn relief and silhouette stay
visible through the faint guide lines. Selected labels stop growing at 20
logical pixels and other labels at 17. A separate zoom gate keeps the fitted
view quiet on tablets.
Spool changes and region completion preserve the current zoom and position.
Find a stitch in Settings locates an unworked cell on the selected spool only.
Click a highlighted stitch to weave its connected region. Up to four separate
regions of the same color can weave at once. Other spools become available
when all active threads finish. After the last stitch of a color, the board
clears the selection and waits for the player to choose a spool. Saved games
retain the selected spool or the pending choice.
Drag the artwork to pan. Pinch with two fingers or use the mouse wheel to zoom
(1–8×). A double-tap or double-click toggles between a close view and the full
artwork. Swipe the spool strip to reach the remaining colors. Progress saves
automatically when a region finishes, when you leave the artwork and when the
app enters the background. You can start a completed artwork again from its
result screen. Desktop builds support resizable windows.

Desktop UI raycasts, zoom, drag and connected filling have executable acceptance
coverage. The physical two-finger gesture still needs verification on a device.

## Historical yarn material variants

The current filled surface uses **V9 compact wool with a soft display palette**.
`PlushYarnBoard` builds rounded interlocking tube meshes, a supporting yarn bed
and separate flyaway-fiber ribbons. A dedicated orthographic camera renders them
with depth testing into a transparent layer over the input grid; custom matte
shading uses actual tube normals. The mesh pops on filling. UI clipping and hit
testing stay on the original board. Render resolution adapts to zoom, and idle
frames reuse the rendered layer. `Assets/Resources/YarnMaterialsV2` contains the
shaders and fuzzy strand/spool assets. Regenerate those small assets with
`Tools/PreparePlushAssets.py`. V1 is retained for the blank surface and fallback.
V3 removes the continuous highlight and uses irregular cotton grain, two sparse
short-pile layers, and finer, tapered flyaways. It shares the original tube mesh
for the pile layers. The surface uses diffuse light without a specular lobe;
the strand ends sit slightly deeper in the knit bed while keeping the volume.
The soft-wool surface shaders and material data are in `Assets/Resources/YarnMaterialsV3`.
Regenerate the deterministic maps with `Tools/PrepareSoftWoolAssets.py`.

V4 replaces the square opaque backing with a recessed bed whose contour follows
filled neighbors. Same-color beds overlap; different-color edges share a small
curved boundary, and exposed edges retreat beneath the stitches. Strand ends
curve behind the bed and close to zero radius. Fine curved fibers are generated
on exposed/color boundaries and become less visible as adjacent cells fill.
Small spatially correlated changes in stitch position, tilt, thickness and loft
are fixed by board coordinates. These changes affect presentation only.
`Assets/Resources/YarnMaterialsV4` contains the new bed and boundary-fiber shaders.

V5 increases the filled surface from 2x2 to 3x3 stitches per logical cell, with
roughly one-third thinner strands and proportionally finer pile/flyaways.
Position drift, stitch-scale tension, slight bending, tilt and left/right
asymmetry vary deterministically across the weave. Curved same-color filament
detail and broad diffuse lighting retain fiber texture without polished edges.
The V5 surface and bed shaders are in `Assets/Resources/YarnMaterialsV5` and reuse
the V3 filament data and V4 neighbor-aware boundary fibers. Mesh chunks contain
16 cells to keep each mesh below the 16-bit index limit at the higher density.

V6 keeps the 3x3 stitch density, but uses narrower, almost constant-section legs
and a rounded crown extending into the following course. The neighboring foot
passes in front of that crown. This replaces the swollen isolated V5 capsules
with linked loops. Stitch tension and position have slightly wider, deterministic
variation. The surface and sparse pile use `Assets/Resources/YarnMaterialsV6`;
the bed and boundary-fiber shaders remain shared with V5/V4. The strand omits its
buried back section, surface flyaways decrease from 16 to 6 per leg, and boundary
fibers decrease from 8 to 4 per attachment. Complete 16-cell chunks release their
managed lists and mesh CPU copy after upload. Full-level unique vertices decrease
from 7,663,316 to 4,326,572; this count excludes repeated pile shader passes.

V7 widens the stitch shoulders into diagonal legs and tucks internal crowns
behind the following course, breaking up the aligned oval chains of V6. A small
nonperiodic shift per global fabric course combines with local tension, tilt,
asymmetry and crossing-depth variation. Horizontal drift is reduced at exposed
color boundaries to preserve the pixel artwork. Surface and bed diffuse shading
are slightly softer, and the short-pile coat is marginally thicker. The surface,
pile and bed shaders are in `Assets/Resources/YarnMaterialsV7`; the V4 boundary
fiber shader remains shared. Density and geometry counts stay at 3x3 stitches
per logical cell and 4,326,572 unique vertices for the completed level.

V8 adds a separate orthographic height pass over the actual opaque loop geometry.
The height and coverage channels feed local horizon occlusion and a short ray
toward the shared light direction. These are 2.5D contact/soft-shadow approximations,
not Unity shadow maps or full volumetric light transport. The height pass excludes
the transparent bed, pile and flyaways, and refreshes with the animated geometry.
The strand and bed retain fill-order-independent shading. Directional diffuse
light now has a visible difference between the crown, sides and compressed gaps.

The V8 pile uses continuous length weighting so its outer layer is not removed
by a filtered texture-height threshold. Tuft coverage breaks up the outer shell;
curved sparse flyaways and a capped screen-space ribbon width support its edge.
The wider fibers and pile remain transparent. Shader sources are under
`Packages/com.weavekit.runtime/Runtime/Resources/WeaveKit/Wool`. The height target adds a full-board ARGBHalf
texture and a depth buffer: profile GPU time and memory on target devices.

The `--wool-swatch` acceptance option captures a deterministic neutral 12x12
fixture with exposed edges, an inset and a color boundary. Four switch states
share the same geometry: disabled effects, contact shadows, shadows plus fuzz,
and balanced final lighting. The fit/normal/close raw outputs let reviewers
separate visible changes from geometry or palette changes. This fixture has no
gameplay coverage. `--appearance-stage 0..3` and `--neutral-material` also work
with the existing opt-in material rendering fixture.

V9 separates horizontal stitch spacing from vertical course spacing: each logical
cell has 3 columns and 4 rows (12 stitches). Row pitch decreases from 1/3 to 1/4,
shortening the course by 25%. Paired legs approach each other sooner and the yarn
radius increases moderately to close the large triangular openings. Coordinate
drift, asymmetry, actual geometry contact shadows and short pile remain active.
The shared V8 shaders are unchanged; this revision adjusts geometry and dyes.
At 16 cells per chunk, body meshes remain below the 16-bit vertex limit.

`CozyYarnPalette` maps the recovered 13 color IDs of level_326863 to warm apricot,
dusty rose, butter cream, ivory, blue gray, cocoa, sage, moss, powder blue, denim,
and three muted purples. The board, supporting bed, spools and thread share the
same presentation lookup. This user-requested display redesign does not modify
the recovered level JSON or its fill groups. Other levels retain their source
palette with the existing dark-yarn lift. Acceptance checks the live UI and
thread colors against the board and bed, and records the 13 display hex colors.

V9 is currently built in the Windows player. Its dense geometry and render
texture require profiling before shipping on Android. Full-level playback,
reset screenshots, restored-board comparison and geometry close-ups are under
`Acceptance/2026-11-10/yarn-cozy-v9/runtime`; the accompanying report and
same-camera comparisons document the revision. Earlier evidence remains under
`Acceptance/2026-11-10/yarn-volume-v8`, `yarn-soft-v7`, `yarn-knit-v6`, `yarn-dense-v5`, `yarn-edge-v4` and `yarn-material-v3`.

The historical V9 material used for `level_326863` was dense soft
knit with 3x4 compact stitches per filled logical cell, matte crevice shading,
fine fibers and a soft outer shadow. Blank knit, spool wraps and the connecting
strand retain the earlier reference-inspired textures. It is a designed material variant
based on the supplied picture, rather than a recovered original-game shader.
Palette IDs, color definitions, cell layout and gameplay rules remain in the
unchanged level JSON. A small display-only dark-color lift keeps black yarn's
fibers visible.

`aigc/yarn-knit-reference-v1.png` is the neutral AI-generated source swatch.
`Tools/BakeYarnMaterial.py` combines a periodic V-loop height field with the
generated cotton-fiber roughness, bakes the level atlas, and creates strand/spool textures under
`Assets/Resources/YarnMaterialsV1`. Run it with Python/Pillow/NumPy to regenerate
the assets. `Assets/Editor/YarnMaterialImport.cs` enables uncompressed 4K textures
and trilinear mipmaps for both fit and zoom views. Other levels retain the
original art fallback. Runtime images and checks are recorded separately under
`Acceptance/2026-11-09/yarn-material-v1`.

The runtime includes all 103 unique levels captured from the APK. Each
`Assets/Resources/Levels/level_<id>.json` uses the small `finished_url` PNG as
its authoritative pixel map: alpha >= 100, D65 Lab delta-E <= 2, and palette
groups ordered by first pixel occurrence. The larger `i512_url` art is kept as
local presentation art under `Assets/Resources/LevelImages/Local`.

Use **选关** in the top bar to open the offline level picker. A desktop player
can also start directly with `--level-id 326861` (or `--level-id=level_326861`).
The generated `Assets/Resources/Levels/level_catalog.json` is the runtime
catalog, while `Assets/Original/recovered_level_manifest.json` records each
source hash, dimensions, palette count and recovered resource path. The
`level_0001.json` fixture remains available for smoke tests.

The recovered local level catalog is stored in `Assets/Original/level_catalog.json`
and the imported source/finished images are under
`Assets/Resources/LevelImages/Local`. This gives the next vertical slice access
to the local level set without any network dependency.

## Original assets

`Tools/ExtractOriginalAssets.py` extracts game-facing resources from `base.apk`.
The extracted source files are kept under `Assets/Original/Raw`; converted textures
and the runtime audio/texture subset are under `Assets/Resources`.

The original Lottie files are preserved under `Assets/Original/Raw` and decoded
JSONs under `Assets/Original/LottieJson`. They are **not played by this runtime**.
The current completion burst is a custom placeholder using original textures;
reusing textures does not make its animation or timing match the original.
The unfilled grayscale texture and reconstructed spool layout are approximations.
The current shaded thread, eight-neighbour traversal presentation,
and completion burst are approximations. The original GLES yarn shader, exact
route/timing, camera transitions and completion sequence remain visual acceptance
blockers. Tintable mask derivatives preserve original alpha silhouettes while
converting their RGB to white; regenerate them with `Tools/PrepareUiMasks.py`.
The unsupported +10 gem reward was removed.

## Visual quality acceptance

The final core level must match the original game's visual quality and behavior.
That includes the original textures and materials, yarn and cell rendering,
animations, particles and completion effects, UI layout and typography, colors,
camera framing, transitions, and audio/visual timing. The current runtime UI,
fixture level, and simplified completion burst are scaffolding only; they are not
the final visual-quality implementation.

Acceptance is based on side-by-side comparison against recovered runtime captures
and the evidence images under the sibling `YarnScapes_Project/compare/evidence/S2`
folder when those files are available.

## Current evidence boundary

The APK set exposes Android/Compose classes and `com.gamebase.yarnscapescore` view
classes, but it does not expose `assets/bin/Data`, `libil2cpp.so`,
`global-metadata.dat`, or `libunity.so`. The pixel maps and color-analysis rules
are recoverable from PNGs and Android code; the absence of Unity data is not a
reason to substitute invented level values. Region membership now follows the
recovered eight-neighbour rule; matching the original traversal order, camera
movement and rendered thread remains separate work.

## Repeatable acceptance capture

Launch the Windows player with `-screen-fullscreen 0 -screen-width 540
-screen-height 960 --acceptance-output <absolute-output-directory>`. It saves
direct GPU frames and `interaction_report.json`, then exits. It raycasts the UI
to select all spools, zooms and pans, rejects a wrong color, weaves a region,
and then completes every remaining region through spool/cell pointer events.
It checks final completion and compares an empty-board rendering fixture with
the starting view. This opt-in mode uses an in-memory board and checks that
persistent progress stays intact. Append `--acceptance-smoke` to stop after the
first region for a quick layout and interaction check. The reports explicitly distinguish full playthrough from smoke
coverage, and do not claim original visual parity or physical touch testing.

`Tools/AuditLevel.py --source <original-small-PNG> --level <level-JSON> --output
<report-JSON>` checks cell IDs and group colors against recovered analysis rules.
It shares the recovered analyzer with the importer; matching the original
runtime's analysis cache is still a separate check.
