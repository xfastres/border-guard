#!/usr/bin/env bash
set -euo pipefail
kit=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
repo=$1
scratch=$2
base=9a3d4487deb3e395ba2fbe4dda01245f42b6ffe0
phase="source pin"
trap 'printf "::error::R15 native diagnostic stopped during %s\n" "$phase" >&2' ERR
test -n "${DISPLAY:-}"
test "$(git -C "$repo" rev-parse HEAD)" = "$base"
test "$("$GODOT_MONO" --version)" = 4.7.2.stable.mono.official.ed1daf0bf
test -d "$GODOT_FEED"
mkdir "$scratch"
mkdir "$scratch"/{base,frames,temp}
export TMPDIR="$scratch/temp" DOTNET_CLI_HOME="$scratch/dotnet-home" NUGET_PACKAGES="$scratch/nuget"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
git -C "$repo" archive "$base" lingguan-ink | tar -xf - -C "$scratch/base"
(
  cd "$kit"
  sha256sum --check --status <<'HASHES'
a2fb1a0c6957e0234c95cece3da640b43a71a4a020a328d1dbd853d72eccaa36  InkLearnedEAudit.cs.txt
9bf161d388729987e322e6b7528df0de749792719bc57c4f26b50f6e0c15fb29  InkLearnedEFrame.cs.txt
192b7471b436d768f350ba5d4438c3cff596cc309879ef9f824c01fd0da7ec22  prepare-observer.py
48da068b494c74a6bdabb1a63db5f20e3659fd1e836eca7e05cdbda5296b75ae  learned-e-one-beat-9a3.patch
HASHES
)
phase="scratch preparation"
project="$scratch/probe/lingguan-ink"
# Apply the exact production trial to the raw source before scratch-only audit
# anchors are added; those anchors intentionally overlap one patch context.
(
  cd "$scratch/base"
  git apply --check "$kit/learned-e-one-beat-9a3.patch"
  git apply "$kit/learned-e-one-beat-9a3.patch"
  /usr/bin/python3 -B "$kit/prepare-observer.py" "$scratch/base" "$scratch/probe"
) > "$scratch/prepare.log" 2>&1
phase="SDK restore/build and scene import"
sdk=$("$DOTNET_EXE" --list-sdks | awk '$1 ~ /^8[.]0[.][0-9]+$/ { print $1 }' | sort -V | tail -1)
test -n "$sdk"
printf '{"sdk":{"version":"%s","rollForward":"disable"}}\n' "$sdk" > "$project/global.json"
# Set source before SDK resolution; a build-time --source is too late for it.
/usr/bin/python3 -B - "$project/NuGet.Config" "$GODOT_FEED" <<'CONFIG'
import sys
from xml.etree.ElementTree import Element, ElementTree, SubElement
config = Element("configuration")
sources = SubElement(config, "packageSources")
SubElement(sources, "clear")
SubElement(sources, "add", key="godot-bundled", value=sys.argv[2])
ElementTree(config).write(sys.argv[1], encoding="utf-8", xml_declaration=True)
CONFIG
(
  cd "$project"
  test "$("$DOTNET_EXE" --version)" = "$sdk"
  "$DOTNET_EXE" build LingguanInk.csproj --source "$GODOT_FEED" --disable-build-servers -p:NuGetAudit=false
) > "$scratch/build.log" 2>&1
profile() {
  export XDG_DATA_HOME="$1/data" XDG_CONFIG_HOME="$1/config" XDG_CACHE_HOME="$1/cache"
  mkdir -p "$XDG_DATA_HOME" "$XDG_CONFIG_HOME" "$XDG_CACHE_HOME"
}
(
  profile "$scratch/import"
  timeout 150 "$GODOT_MONO" --headless --audio-driver Dummy --path "$project" --import
) > "$scratch/import.log" 2>&1
if grep -Eq '^(ERROR:|SCRIPT ERROR:|FATAL:)' "$scratch/import.log"; then
  echo "::error::R15 pinned source import reported a game error." >&2
  exit 1
fi
phase="fixed native capture"
export INK_LEARNED_FRAME_OUT="$scratch/frames"
for take in "Lantern:base:11" "Lantern:wait:11" "ReturnEdge:base:12" "ReturnEdge:wait:12"; do
  IFS=: read -r school arm age <<< "$take"
  (
    profile "$scratch/user-$school-$arm"
    timeout 150 "$GODOT_MONO" --display-driver x11 --rendering-method gl_compatibility \
      --audio-driver Dummy --path "$project" --resolution 1280x720 --fixed-fps 60 --quit-after 120 -- \
      "--ink-learned-frame=20261217:$school:$arm:$age"
  ) > "$scratch/$school-$arm.log" 2>&1
done
phase="PNG/receipt allowlist"
/usr/bin/python3 -B "$kit/seal.py" "$scratch" "$scratch/approved"
