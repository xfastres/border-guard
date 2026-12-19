#!/usr/bin/env bash
# READ/QA only. Run only on a fresh scratch clone from the exact requested Git ref.
set -euo pipefail
: "${GODOT:?set GODOT to an authorized Godot 4.7.2 .NET executable}"
repo=${1:?local checkout}; ref=${2:?exact locally available source sha}; report=${3:?new capture directory}
mode=${4:-}
[[ "$mode" = "" || "$mode" = --trace-only ]] || { echo "fourth arg is --trace-only or omit" >&2;exit 2; }
[[ ! -e "$report" ]] || { echo "capture output already exists" >&2;exit 2; }
mkdir -p "$report"
report=$(realpath "$report")
scripts=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd -P)
stage=$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/ward-ab.XXXXXXXX")
git -C "$repo" rev-parse "$ref^{commit}" > "$report/source.commit"
git -C "$repo" archive "$ref" lingguan-ink|tar -x -C "$stage"
prj="$stage/lingguan-ink"
(cd "$prj"; sha256sum Main.tscn project.godot Code/InkGame.cs Code/InkBossContactRelief.cs Code/InkDangerLayer.cs Code/InkJourneyDanger.cs Code/CombatSimulation.cs Code/InkActorArt.cs tools/ward-movie/InkWardMovie.cs.txt) > "$report/source-files.sha256"
python3 "$scripts/prepare.py" "$prj"
restore=()
if [[ -n ${GODOT_FEED:-} ]]; then restore=("-p:RestoreSources=$GODOT_FEED" -p:NuGetAudit=false);fi
"${DOTNET_EXE:-dotnet}" build "$prj/LingguanInk.csproj" -v:q "${restore[@]}" > "$report/build.log" 2>&1 || { cat "$report/build.log";exit 1; }
timeout 90 "$GODOT" --headless --path "$prj" --import > "$report/import.log" 2>&1
assembly="$prj/.godot/mono/temp/bin/Debug/LingguanInk.dll"
export INK_WARD_AB_COMMIT=$(cat "$report/source.commit")
export INK_WARD_AB_DLL_SHA256=$(sha256sum "$assembly"|awk '{print $1}')
printf '%s\n' "$INK_WARD_AB_DLL_SHA256" > "$report/assembly.sha256"
for variant in off on; do
 export INK_WARD_AB_OUT="$report/$variant"
 export XDG_DATA_HOME="$stage/$variant-data" XDG_CONFIG_HOME="$stage/$variant-conf" XDG_CACHE_HOME="$stage/$variant-cache"
 echo "Proof flag: $mode; visible cloth variant: $variant"
 if [[ "$mode" == --trace-only ]]; then
  engine=("$GODOT" --headless)
  extra=(--ink-ward-ab-trace-only)
 else
  command -v xvfb-run >/dev/null
  command -v ffmpeg >/dev/null
  export LIBGL_ALWAYS_SOFTWARE=1
  engine=(xvfb-run -a -s "-screen 0 1280x720x24" "$GODOT" --rendering-method gl_compatibility)
  extra=()
 fi
 timeout 360 "${engine[@]}" --path "$prj" --audio-driver Dummy --resolution 1280x720 --fixed-fps 60 --quit-after 905 \
   -- --ink-ward-movie "--ink-ward-ab=$variant" "${extra[@]}" > "$report/$variant.log" 2>&1 || { tail -n 60 "$report/$variant.log";exit 5; }
 grep '^WARD PNG COMPLETE ' "$report/$variant.log"
 grep '^WARD MOVIE' "$report/$variant.log" > "$report/$variant.witness"
done
cmp "$report/off.witness" "$report/on.witness"
cmp "$report/off/trace.csv" "$report/on/trace.csv"
sha256sum "$report/off/trace.csv" "$report/on/trace.csv"
if [[ "$mode" == --trace-only ]];then
 echo "Logic preflight only; no actual PNGs were produced and no visual gate was run."
else
 python3 "$scripts/compare_lossless.py" "$report/off" "$report/on" "$report/metrics.json" | tee "$report/gate.log"
fi
