#!/usr/bin/env bash
set -euo pipefail
mode=${1:?headless or render}
source_project=$(realpath "${2:?source lingguan-ink}")
out=$(realpath -m "${3:?new output directory}")
case "$mode" in headless|render) ;; *) echo "choose headless or render" >&2; exit 2;; esac
: "${GODOT_MONO:?point at pinned Godot Mono 4.7.2}"
mkdir "$out"
runner="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
for size in 1280x720 960x540; do
  report="$out/$size"
  mkdir "$report"
  python3 "$runner/prepare.py" "$source_project" "$report/game" "$size"
  (
    cd "$report/game"
    build=( dotnet build LingguanInk.csproj -p:NuGetAudit=false )
    if [[ -n "${GODOT_FEED:-}" ]]; then build+=("-p:RestoreSources=$GODOT_FEED"); fi
    "${build[@]}" >"$report/build.log" 2>&1 || { tail -70 "$report/build.log"; exit 3; }
    export INK_DRAFT_REVIEW_SIZE="$size"
    export XDG_DATA_HOME="$report/profile" XDG_CONFIG_HOME="$report/config" XDG_CACHE_HOME="$report/cache"
    timeout 75 "$GODOT_MONO" --headless --path . --import >"$report/import.log" 2>&1 || { tail -60 "$report/import.log"; exit 4; }
    args=( --path . --fixed-fps 60 --quit-after 900 )
    if [[ "$mode" == render ]]; then
      command -v xvfb-run >/dev/null || { echo "Xvfb unavailable; real raster not run" >&2; exit 6; }
      export LIBGL_ALWAYS_SOFTWARE=1
      timeout 360 xvfb-run -a -s "-screen 0 ${size}x24" "$GODOT_MONO" "${args[@]}" \
        --rendering-method gl_compatibility --resolution "$size" --write-movie "$report/actual.avi" \
        -- --ink-growth-preview >"$report/real.log" 2>&1 || { tail -60 "$report/real.log"; exit 7; }
      actual=$(ffprobe -v error -select_streams v:0 -show_entries stream=width,height -of csv=p=0 "$report/actual.avi")
      echo "actual native movie size=$actual, required=${size/x/,}"
      test "$actual" = "${size/x/,}"
      ffmpeg -nostdin -hide_banner -loglevel error -i "$report/actual.avi" -vf "select='eq(n,170)+eq(n,189)'" \
        -fps_mode vfr -frames:v 2 "$report/draft-%02d.png"
    else
      timeout 90 "$GODOT_MONO" --headless "${args[@]}" -- --ink-growth-preview >"$report/real.log" 2>&1 ||
        { tail -60 "$report/real.log"; exit 8; }
    fi
    if grep -Eq '^(SCRIPT ERROR:|ERROR:|FATAL:|Unhandled exception)' "$report/real.log"; then
      tail -70 "$report/real.log"; exit 9
    fi
    grep -E 'DRAFT JOURNAL REVIEW|GROWTH PREVIEW' "$report/real.log"
    for proof in frame=170 realMouseArchive=open realMouseArchive=close mousePicked= complete=True; do
      grep -Fq "$proof" "$report/real.log"
    done
  )
done
