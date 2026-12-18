#!/usr/bin/env bash
# Compare real Godot movie renders of declared lab setup. Windows/performance claim prohibited.
set -euo pipefail
: "${GODOT:?pinned mono editor required}"
root=${1:?local Git checkout}; ref=${2:?local commit containing the frozen opt-in}; out=${3:?new output directory}; headless=${4:-}
[[ "$headless" = "" || "$headless" = --trace-only ]]
[[ ! -e "$out" ]]
mkdir -p "$out";out=$(realpath "$out")
tools=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
tmp=$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/ward-contact-clip.XXXXXXXX")
if [[ "$headless" != --trace-only ]];then
 available=$(df -PB1 "$tmp" | awk 'END{print $4}')
 [[ "$available" -ge 536870912 ]] || { echo "Need 512 MiB free in temporary graphical capture filesystem"; exit 3; }
fi
git -C "$root" rev-parse "$ref^{commit}" > "$out/source.commit"
git -C "$root" archive "$ref" lingguan-ink|tar -x -C "$tmp"
prj="$tmp/lingguan-ink"
python3 "$tools/prepare.py" "$prj"
restore=()
if [[ -n ${GODOT_FEED:-} ]];then restore=("-p:RestoreSources=$GODOT_FEED" -p:NuGetAudit=false);fi
"${DOTNET_EXE:-dotnet}" build "$prj/LingguanInk.csproj" -v:q "${restore[@]}" > "$out/build.log" 2>&1 || { cat "$out/build.log";exit 1; }
for mode in off on;do
 avi=()
 if [[ "$headless" == --trace-only ]];then
   start=("$GODOT" --headless)
 else
   export LIBGL_ALWAYS_SOFTWARE=1
   start=(xvfb-run -a -s "-screen 0 1280x720x24" "$GODOT" --rendering-method gl_compatibility)
   avi=(--write-movie "$tmp/$mode.avi")
 fi
 XDG_DATA_HOME="$tmp/$mode-data" XDG_CONFIG_HOME="$tmp/$mode-config" XDG_CACHE_HOME="$tmp/$mode-cache" timeout 360 "${start[@]}" \
   --path "$prj" --resolution 1280x720 --fixed-fps 60 "${avi[@]}" --quit-after 270 -- "--ink-ward-contact-clip=$mode" > "$out/$mode.log" 2>&1 || { tail -30 "$out/$mode.log";exit 2; }
 grep '^R5 CLIP FINAL ' "$out/$mode.log"
 if [[ "$headless" != --trace-only ]];then
   ffmpeg -v error -nostdin -i "$tmp/$mode.avi" -c:v libx264 -preset fast -crf 19 -pix_fmt yuv420p -c:a aac -b:a 128k -movflags +faststart "$out/$mode.mp4"
   ffprobe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of compact=p=0 "$out/$mode.mp4" | tee "$out/$mode.video"
   if grep -q 'width=1280|height=720|r_frame_rate=60/1|duration=4.500000|nb_frames=270' "$out/$mode.video"; then
      # Only our own regenerable AVI, after the retained 270-frame full viewport movie is attested.
      python3 -c 'import sys; from pathlib import Path; Path(sys.argv[1]).unlink()' "$tmp/$mode.avi"
   fi
 fi
done
python3 - "$out" <<'PY'
from pathlib import Path
import re,sys
d=Path(sys.argv[1])
w=[]
for mode in ('off','on'):
    log=(d/f'{mode}.log').read_text()
    if 'ERROR:' in log:raise SystemExit('actual diagnostic error in '+mode)
    x=re.search(r'^R5 CLIP FINAL (.+)$',log,re.M)
    if not x:raise SystemExit('diagnostic did not reach real Z response')
    w.append(dict(k.split('=') for k in x.group(1).split()))
assert float(w[0]['approachMin'])<5 and 54<float(w[1]['approachMin'])<60
for k in ('dashAt','landingAt','paidAt','earned','casts','wardPaid','firstCutTotal','hp'):
    assert w[0][k]==w[1][k], (k,w[0][k],w[1][k])
assert abs(float(w[0]['tangent10'])-float(w[1]['tangent10']))<.05
for mode in ('off','on'):
    f=d/f'{mode}.video'
    if f.exists():
        p=f.read_text()
        for key in ('width=1280','height=720','r_frame_rate=60/1','nb_frames=270','duration=4.500000'):assert key in p,p
PY
if [[ "$headless" == --trace-only ]];then
 echo "Godot fixture and inputs passed. No graphical images or actual clip were rendered by this invocation."
 exit 0
fi
font='/usr/share/fonts/opentype/noto/NotoSansCJK-Regular.ttc'
if [[ -f "$font" ]];then
ffmpeg -nostdin -v error -threads 2 -i "$out/off.mp4" -threads 2 -i "$out/on.mp4" -filter_complex_threads 2 \
 -filter_complex "[0:v]crop=632:520:324:100,pad=640:560:4:34:color=#111921,drawtext=fontfile=$font:text='原规则 · 同按键脚本':fontcolor=white:fontsize=18:x=8:y=4[o];[1:v]crop=632:520:324:100,pad=640:560:4:34:color=#111921,drawtext=fontfile=$font:text='试验：只挡普通向内移动':fontcolor=white:fontsize=18:x=8:y=4[n];[o][n]hstack=inputs=2[v]" \
 -map '[v]' -map 1:a:0? -frames:v 270 -c:v libx264 -preset fast -threads 2 -crf 18 -pix_fmt yuv420p -c:a aac -movflags +faststart "$out/Lingguan-R5-Ward-Input-AB.mp4"
else
ffmpeg -nostdin -v error -threads 2 -i "$out/off.mp4" -threads 2 -i "$out/on.mp4" -filter_complex_threads 2 \
 -filter_complex "[0:v]crop=632:520:324:100,pad=640:560:4:34:color=#111921,drawtext=text='Off / original':fontcolor=white:fontsize=18:x=8:y=4[o];[1:v]crop=632:520:324:100,pad=640:560:4:34:color=#111921,drawtext=text='On / ordinary inward only':fontcolor=white:fontsize=18:x=8:y=4[n];[o][n]hstack=inputs=2[v]" \
 -map '[v]' -map 1:a:0? -frames:v 270 -c:v libx264 -preset fast -threads 2 -crf 18 -pix_fmt yuv420p -c:a aac -movflags +faststart "$out/Lingguan-R5-Ward-Input-AB.mp4"
fi
ffprobe -v error -select_streams v:0 -show_entries stream=width,height,r_frame_rate,nb_frames,duration -of compact=p=0 "$out/Lingguan-R5-Ward-Input-AB.mp4"
