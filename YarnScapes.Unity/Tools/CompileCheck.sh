#!/bin/bash
# Compile every runtime script against the editor's own reference assemblies.
# Not a Unity build: it catches syntax and type errors without opening the editor.
#
#   bash Tools/CompileCheck.sh            # whole project
#   bash Tools/CompileCheck.sh Foo.cs     # only the diagnostics that mention Foo.cs
#
# Only the assemblies the sources actually depend on are referenced. Assembly-CSharp.dll
# is deliberately excluded: its own copy of the sources would shadow the ones under test.
# The framework comes from UnityReferenceAssemblies/unity-4.8-api, the same profile the
# player compiles against; the mono 4.8-api directory has no Facades and cannot be used.
set -o pipefail
UNITY=/Applications/Unity/Unity.app/Contents
API="$UNITY/UnityReferenceAssemblies/unity-4.8-api"
PROJ="$(cd "$(dirname "$0")/.." && pwd)"
OUT=$(mktemp -d)
REF=()
for dll in "$UNITY"/Managed/UnityEngine/*.dll; do REF+=("-r:$dll"); done
for dll in "$API"/*.dll "$API"/Facades/*.dll; do REF+=("-r:$dll"); done
REF+=("-r:$PROJ/Library/ScriptAssemblies/UnityEngine.UI.dll")
REF+=("-r:$PROJ/Library/ScriptAssemblies/WeaveKit.Core.dll")
REF+=("-r:$PROJ/Library/ScriptAssemblies/WeaveKit.Unity.dll")
SOURCES=$(find "$PROJ/Assets/Scripts" -name "*.cs")
# The bundled csc wrapper and the .NET 6 Roslyn image both need a runtime this Mac lacks.
# The mono-hosted Roslyn csc.exe does run, and it understands the C# 8/9 the sources use.
"$UNITY/MonoBleedingEdge/bin/mono" "$UNITY/MonoBleedingEdge/lib/mono/msbuild/Current/bin/Roslyn/csc.exe" \
  -nologo -target:library -langversion:9 -nostdlib+ -nowarn:0436,1701,1702 \
  -out:"$OUT/check.dll" "${REF[@]}" $SOURCES > "$OUT/log.txt" 2>&1
STATUS=$?
if [ -n "$1" ]; then
  grep -E "error|warning CS" "$OUT/log.txt" | grep -F "$1"
else
  grep -E "error CS" "$OUT/log.txt" | head -60
fi
echo "errors=$(grep -c 'error CS' "$OUT/log.txt") exit=$STATUS"
rm -rf "$OUT"
