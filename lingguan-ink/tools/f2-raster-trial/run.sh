#!/usr/bin/env bash
# Offline / CI. On a disposable stage only, never mutates or pushes the checkout.
set -euo pipefail
: "${GODOT:?set GODOT to official 4.7.2 .NET engine executable}"
[ "$#" -ge 3 ] && [ "$#" -le 4 ] || { echo 'run.sh REPOSITORY EXACT_R4_COMMIT FRESH_OUTPUT_DIR [--trace-only|--visual]' >&2; exit 2; }
repo=$(realpath "$1");ref=$(git -C "$repo" rev-parse "$2^{commit}");report=$(realpath -m "$3")
profile=${4:---visual}
scripts=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")";pwd)
case "$ref" in 94efbb1c1c5ceca768356d64b32813be65f16ddf|86a3530e592ab9ed0e1843df97fb80558b8ecd76) ;; *) echo "only the pinned R4 tree is supported" >&2; exit 2;; esac
case "$profile" in
  --trace-only) ;;
  --visual)
    test -f "$scripts/locked-shots.csv"
    command -v xvfb-run >/dev/null || { echo 'CI Xvfb not available; no raster was run' >&2;exit 2; }
    command -v ffmpeg >/dev/null
    ;;
  *) exit 2;;
esac
[ ! -e "$report" ] || { echo 'destination must be new' >&2; exit 2; }
mkdir -p "$report"
git -C "$repo" ls-tree -r "$ref" -- lingguan-ink > "$report/source.tree"
cmp "$scripts/r4-lingguan.tree" "$report/source.tree"
stage=$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/ink-fx-ab.XXXXXXXX")
printf '%s\n' "$ref" > "$report/source.commit"
git -C "$repo" archive "$ref" lingguan-ink | tar -x -C "$stage"
( cd "$stage"; git apply --check "$scripts/f2-render-only.patch"; git apply "$scripts/f2-render-only.patch" )
prj="$stage/lingguan-ink"
( cd "$prj"; sha256sum Code/InkParticleDrawBudget.cs Code/InkGame.cs Code/InkActorRenderer.cs Code/InkVfxRenderer.cs ) > "$report/exact-trial-source.sha256"
python3 "$scripts/prepare.py" "$prj"
export INK_FX_RASTER_SOURCE="$ref"
export INK_FX_RASTER_PROPOSAL=b6d6c2346ba946253f8ed3fcd6b042fe776ea8be
if [ -f "$scripts/locked-shots.csv" ]; then
  export INK_FX_RASTER_LOCK="$scripts/locked-shots.csv"
else unset INK_FX_RASTER_LOCK; fi
export DOTNET_CLI_HOME="$stage/dotnet" XDG_DATA_HOME="$stage/build-data" XDG_CONFIG_HOME="$stage/build-config" XDG_CACHE_HOME="$stage/build-cache"
"$GODOT" --version > "$report/engine-version.txt"
grep -Eq '^4\.7\.2[.].*mono' "$report/engine-version.txt"
"${DOTNET_EXE:-dotnet}" --version > "$report/dotnet-version.txt"
grep -q '^8\.' "$report/dotnet-version.txt"
restore=()
if [[ -n ${GODOT_FEED:-} ]]; then restore=("-p:RestoreSources=$GODOT_FEED"); fi
"${DOTNET_EXE:-dotnet}" build "$prj/LingguanInk.csproj" -c Debug --nologo --disable-build-servers -p:NuGetAudit=false "${restore[@]}" > "$report/build.log" 2>&1 || { cat "$report/build.log";exit 1; }
timeout 90 "$GODOT" --headless --editor --import --path "$prj" > "$report/import.log" 2>&1
assembly="$prj/.godot/mono/temp/bin/Debug/LingguanInk.dll"
export INK_FX_RASTER_ASSEMBLY=$(sha256sum "$assembly"|awk '{print $1}')
printf '%s\n' "$INK_FX_RASTER_ASSEMBLY" > "$report/assembly.sha256"
for arm in off on; do
  export INK_FX_RASTER_OUT="$report/$arm"
  export XDG_DATA_HOME="$stage/$arm-data" XDG_CONFIG_HOME="$stage/$arm-config" XDG_CACHE_HOME="$stage/$arm-cache"
  case "$profile" in
    --trace-only) engine=("$GODOT" --headless); more=(--ink-fx-raster-trace-only);;
    --visual) export LIBGL_ALWAYS_SOFTWARE=1
      engine=(xvfb-run -a -s '-screen 0 1280x720x24' "$GODOT" --display-driver x11 --rendering-method gl_compatibility); more=();;
  esac
  timeout 180 "${engine[@]}" --path "$prj" --audio-driver Dummy --resolution 1280x720 --fixed-fps 60 --quit-after 2600 \
    -- "--ink-fx-raster=$arm" "${more[@]}" >"$report/$arm.engine.log" 2>&1 || { tail -n 60 "$report/$arm.engine.log";exit 5; }
  grep -F "FX RASTER COMPLETE $arm 7" "$report/$arm.engine.log"
  if grep -Eq '^(SCRIPT ERROR:|ERROR:|FATAL:|Unhandled exception)' "$report/$arm.engine.log"; then tail -n 80 "$report/$arm.engine.log";exit 5;fi
done
cmp "$report/off/trace.csv" "$report/on/trace.csv"
cmp "$report/off/shots.csv" "$report/on/shots.csv"
if [ "$profile" = --trace-only ]; then
  awk -F, '{print $1 "," $2}' "$report/off/shots.csv" > "$report/discovered-lock.csv"
  printf 'Deterministic trace only; zero raster samples, no visual gate and no timing.\n'
else
  python3 "$scripts/compare.py" "$report/off" "$report/on" "$report/screening.json" | tee "$report/screening.log"
fi
printf 'temporary compiled stage: %s\n' "$stage"
