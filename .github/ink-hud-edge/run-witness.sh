#!/usr/bin/env bash
# Scratch-only; uses the existing site diagnostics' stock Mono/Noto/Xvfb setup.
# Pass "native" for raw screenshots, or "trace" for a layout-only smoke.
set -euo pipefail
: "${GODOT_MONO:?official Godot .NET 4.7.2}"
: "${GODOT_FEED:?official bundled .NET package source}"
tool=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
repo=$(realpath "${1:?isolated or repository source}")
ref="${2:?exact ref containing R9 HUD}"
out=$(realpath -m "${3:?new output directory}")
mode="${4:-trace}"
[[ "$mode" == trace || "$mode" == native ]]
python="${PYTHON:-python3}"
if [[ "$mode" == native ]]; then
  command -v xvfb-run >/dev/null || { echo 'No Xvfb; native raster explicitly NOT RUN' >&2; exit 2; }
  "$python" -c "import PIL"
fi
[[ "$out" != "$repo" && "$out" != "$repo/"* ]]
mkdir "$out"
for role in old fixed; do
  patch=()
  flags=()
  if [[ "$role" == fixed ]]; then patch=(--patch "$tool/candidate.patch"); else flags+=(--hud-edge-old); fi
  "$python" "$tool/prepare.py" "$repo" "$ref" "$out/$role-source" "${patch[@]}"
  (
    cd "$out/$role-source/lingguan-ink"
    printf '<configuration><packageSources><clear/><add key="godot" value="%s" /></packageSources></configuration>\n' "$GODOT_FEED" > NuGet.Config
    dotnet build LingguanInk.csproj -p:NuGetAudit=false >"$out/$role-build.log" 2>&1 ||
      { tail -50 "$out/$role-build.log"; exit 3; }
    XDG_DATA_HOME="$out/profiles/$role/import/data" XDG_CONFIG_HOME="$out/profiles/$role/import/config" XDG_CACHE_HOME="$out/profiles/$role/import/cache" \
      timeout 90 "$GODOT_MONO" --headless --audio-driver Dummy --path . --import >"$out/$role-import.log" 2>&1 ||
      { tail -50 "$out/$role-import.log"; exit 4; }
    for size in 1280x720 960x540; do
      width=${size%x*}; height=${size#*x}
      [[ $(grep -Ec '^window/size/window_(width|height)_override=[0-9]+$' project.godot) == 2 ]]
      sed -Ei -e "s@^window/size/window_width_override=[0-9]+\$@window/size/window_width_override=$width@" \
        -e "s@^window/size/window_height_override=[0-9]+\$@window/size/window_height_override=$height@" project.godot
      runner=("$GODOT_MONO" --headless)
      native=()
      if [[ "$mode" == native ]]; then
        runner=(xvfb-run -a -s "-screen 0 ${size}x24" "$GODOT_MONO" --rendering-method gl_compatibility)
        native=(--hud-edge-native)
      fi
      capture="$out/$size/$role"
      mkdir -p "$capture"
      profile="$out/profiles/$role/$size"
      LIBGL_ALWAYS_SOFTWARE=1 INK_HUD_EDGE_OUT="$capture" INK_HUD_EDGE_SIZE="$size" \
      XDG_DATA_HOME="$profile/data" XDG_CONFIG_HOME="$profile/config" XDG_CACHE_HOME="$profile/cache" \
        timeout 45 "${runner[@]}" --path . --audio-driver Dummy --fixed-fps 60 --resolution "$size" -- \
        --ink-journey-hud-witness "${flags[@]}" "${native[@]}" >"$capture/game.log" 2>&1 ||
        { cat "$capture/game.log"; exit 5; }
      ! grep -Eq '^(SCRIPT ERROR:|ERROR:|FATAL:|Unhandled exception)' "$capture/game.log" ||
        { cat "$capture/game.log"; exit 6; }
    done
  )
done
for size in 1280x720 960x540; do
  "$python" "$tool/compare.py" "$out/$size" "$size" "$mode" >"$out/$size/receipt.json"
done
echo "verified HUD at 1280x720 and 960x540 ($mode); only native can be original-pixel evidence"
