#!/usr/bin/env bash
# Optional direct framebuffer A/B, not a player build or FPS benchmark.
set -euo pipefail
: "${GODOT_MONO:?pinned Godot .NET 4.7.2 Mono}"
: "${GODOT_FEED:?its official bundled .NET package feed}"
base=$(realpath "${1:?repository with exact R8 object}")
out=$(realpath -m "${2:?new witness output directory}")
ref=d81273791f8a36f650fafebc8b5b0bd41a82d5d5
tool=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
python=/usr/bin/python3 # Use the distro Python carrying the pinned runner's python3-pil.
command -v xvfb-run >/dev/null || { echo "No Xvfb; native raster not run" >&2; exit 2; }
mkdir "$out" "$out/proof"
printf '%s\n' "$ref" > "$out/proof/baseline.commit"
echo "912b10ab036fb28ccc8b57b0db0c8806d42ec5d51f5a61f01311e2090b19137d  $tool/experiment.patch" | sha256sum -c -
"$python" "$tool/prepare.py" "$base" "$tool/experiment.patch" "$out/scratch" "$ref"
game="$out/scratch/lingguan-ink"
cd "$game"
printf '<configuration><packageSources><clear/><add key="godot" value="%s" /></packageSources></configuration>\n' "$GODOT_FEED" > NuGet.Config
dotnet build LingguanInk.csproj -p:NuGetAudit=false >"$out/proof/build.log" 2>&1 ||
  { tail -65 "$out/proof/build.log"; exit 3; }
XDG_DATA_HOME="$out/import-profile/data" XDG_CONFIG_HOME="$out/import-profile/config" XDG_CACHE_HOME="$out/import-profile/cache" \
  timeout 90 "$GODOT_MONO" --headless --path . --import >"$out/proof/import.log" 2>&1 ||
  { tail -65 "$out/proof/import.log"; exit 4; }
export LIBGL_ALWAYS_SOFTWARE=1
for size in 1280x720 960x540; do
  width="${size%x*}"; height="${size#*x}"
  # CLI --resolution is not enough for every Godot recorder path. Never resize resulting PNGs.
  [[ $(grep -Ec '^window/size/window_(width|height)_override=[0-9]+$' project.godot) == 2 ]]
  sed -Ei -e "s@^window/size/window_width_override=[0-9]+\$@window/size/window_width_override=$width@" \
    -e "s@^window/size/window_height_override=[0-9]+\$@window/size/window_height_override=$height@" project.godot
  grep -xF "window/size/window_width_override=$width" project.godot
  grep -xF "window/size/window_height_override=$height" project.godot
  for mode in walk warning; do
    for state in off on; do
      capture="$out/proof/$size/$mode-$state"
      mkdir -p "$capture"
      profile="$out/profiles/$size/$mode-$state"
      opt=()
      if [[ "$state" == on ]]; then opt+=(--journey-site-tags); fi
      INK_SITE_WITNESS_OUT="$capture" INK_SITE_WITNESS_SIZE="$size" \
      XDG_DATA_HOME="$profile/data" XDG_CONFIG_HOME="$profile/config" XDG_CACHE_HOME="$profile/cache" \
        timeout 60 xvfb-run -a -s "-screen 0 ${size}x24" "$GODOT_MONO" --path . \
        --fixed-fps 60 --audio-driver Dummy --rendering-method gl_compatibility --resolution "$size" -- \
        "--ink-site-witness=$mode" --site-warn-lead=2 "${opt[@]}" >"$capture/game.log" 2>&1 ||
        { echo "engine failed $size/$mode-$state"; tail -85 "$capture/game.log"; exit 5; }
      if grep -Eq '^(SCRIPT ERROR:|ERROR:|FATAL:|Unhandled exception)' "$capture/game.log"; then
        tail -85 "$capture/game.log"; exit 6
      fi
    done
  done
  "$python" "$tool/compare.py" "$out/proof/$size" "$size" >"$out/proof/$size/receipt.json"
done
"$python" - "$out/proof" <<'PY'
import json,sys
from pathlib import Path
out=Path(sys.argv[1])
a,b=(json.loads((out/s/"receipt.json").read_text()) for s in ("1280x720","960x540"))
assert a["raster"] and b["raster"],"headless must not satisfy the native job"
skip={"physical","lampScreen","memoryScreen","tagRect"}
for arm in a["arms"]:
    for key,on in a["arms"][arm]["frames"].items():
        other=b["arms"][arm]["frames"][key]
        assert {k:v for k,v in on.items() if k not in skip}=={k:v for k,v in other.items() if k not in skip},(arm,key)
print("Native site raster matched at 1280×720 and 960×540; no output resizing.")
PY
