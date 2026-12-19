#!/usr/bin/env bash
# Opt in only. Keep output outside project and never publish automatically.
set -euo pipefail
if [[ $# != 3 || ( "$1" != headless && "$1" != render ) ]]; then
  echo 'usage: GODOT_MONO=/path/to/GodotMono ./run.sh headless|render /path/to/lingguan-ink /new/output' >&2
  exit 2
fi
mode="$1"
root="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source_dir="$(realpath "$2")"
out="$(realpath -m "$3")"
case "$out/" in "$source_dir/"*) echo 'Output must be outside the source project' >&2; exit 2;; esac
if [[ -e "$out" ]]; then echo 'Output directory must not exist' >&2; exit 2; fi
exe="${GODOT_MONO:?Set GODOT_MONO to the official Godot 4.7.2 .NET executable}"
exe="$(realpath "$exe")"
test -x "$exe"
if [[ "$mode" == render ]]; then
    command -v xvfb-run >/dev/null && command -v ffmpeg >/dev/null && command -v ffprobe >/dev/null || {
        echo 'Render requires xvfb-run, ffmpeg, and ffprobe; headless is not a substitute for video' >&2; exit 2; }
fi
mkdir -p "$out"
python3 "$root/prepare.py" "$source_dir" "$out/project"
cd "$out/project"
runtime=(dotnet build LingguanInk.csproj -p:NuGetAudit=false)
if [[ -n "${GODOT_FEED:-}" ]]; then runtime+=(--source "$GODOT_FEED"); fi
"${runtime[@]}" > "$out/build.log"
export XDG_DATA_HOME="$out/profile" # Isolate the game profile, not the SDK migration/cache.
args=(--path . --resolution 1280x720 --fixed-fps 60 --quit-after 900)
mode_args=()
if [[ "$mode" == headless ]]; then
  runner=("$exe")
  mode_args=(--headless)
else
  timeout 90 "$exe" --headless --path . --import > "$out/import.log" 2>&1
  export LIBGL_ALWAYS_SOFTWARE=1
  runner=(xvfb-run -a -s '-screen 0 1280x720x24' "$exe")
  mode_args=(--rendering-method gl_compatibility --write-movie "$out/memory.avi")
fi
talk=()
if [[ "${INK_MEMORY_CLEAN_WINDOW:-0}" == 1 ]]; then talk+=(--ink-memory-clean-window); fi
if ! timeout 400 "${runner[@]}" "${mode_args[@]}" "${args[@]}" -- --ink-memory-movie "--ink-memory-witness=$out/frames.tsv" "${talk[@]}" > "$out/movie.log" 2>&1; then
  tail -60 "$out/movie.log"; exit 1
fi
python3 "$root/verify_witness.py" "$out/frames.tsv" "$out/movie.log" | tee "$out/witness-verify.txt"
if [[ "$mode" == render ]]; then
  clip="$out/Lingguan-Ink-Memory-Fixed-Step.mp4"
  ffmpeg -hide_banner -loglevel error -i "$out/memory.avi" -map 0:v:0 -map 0:a:0 -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p     -c:a aac -b:a 128k -movflags +faststart "$clip"
  ffprobe -v error -count_frames -show_streams -of json "$clip" > "$out/media.json"
  ffmpeg -hide_banner -loglevel error -i "$clip" -map 0:v:0 -f framemd5 "$out/rendered-frames.md5"
  python3 - "$out/media.json" "$out/rendered-frames.md5" <<'PY'
import json, sys
streams = json.load(open(sys.argv[1]))['streams']
v, a = [s for s in streams if s['codec_type']=='video'], [s for s in streams if s['codec_type']=='audio']
frames = [s.strip().split(',')[-1] for s in open(sys.argv[2]) if not s.startswith('#')]
assert len(v)==len(a)==1 and (v[0]['width'],v[0]['height'],v[0]['r_frame_rate'])==(1280,720,'60/1')
assert int(v[0]['nb_read_frames']) == len(frames) == 900 and abs(float(v[0]['duration'])-15)<.02
assert len(set(frames)) > 100, 'not enough changing rendered frames'
print(f'MEMORY MEDIA PASS 15s/900 frames AAC distinct={len(set(frames))}; not a native-FPS benchmark')
PY
fi
