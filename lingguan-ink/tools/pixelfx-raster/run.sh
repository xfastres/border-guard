#!/usr/bin/env bash
set -euo pipefail
if [ "$#" -ne 3 ]; then echo "usage: $0 exact-base/lingguan-ink candidate/lingguan-ink output-dir" >&2; exit 1; fi
home="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)"
lb="$(realpath "$1")"
lc="$(realpath "$2")"
o="$(realpath -m "$3")"
mkdir "$o"
mode="${INK_PIXEL_QA_MODE:-native}"
case "$mode" in native|trace) ;; *) exit 2;; esac
g="${GODOT_MONO:?set GODOT_MONO}"
sdk="${DOTNET_EXE:?set DOTNET_EXE}"
feed="${GODOT_FEED:?set GODOT_FEED}"
test "$("$g" --version)" = 4.7.2.stable.mono.official.ed1daf0bf
version=$("$sdk" --list-sdks | awk '$1 ~ /^8[.]0[.][0-9]+$/ { print $1 }' | sort -V | tail -1)
test -n "$version"
work="$(mktemp -d)"
trap 'rm -rf -- "$work"' EXIT
for tuple in "base:$lb" "candidate:$lc"; do
  key="${tuple%%:*}"; src="${tuple#*:}"
  p="$work/$key"
  mkdir "$p"
  ( cd "$src"; tar --exclude=.godot --exclude=.git --exclude=.melavonmen -cf - . ) | tar -C "$p" -xf -
  python3 "$home/prepare.py" "$p"
  printf '{"sdk":{"version":"%s","rollForward":"disable"}}\n' "$version" >"$p/global.json"
  python3 - "$p/NuGet.Config" "$feed" <<'CONFIG'
from xml.etree.ElementTree import Element, ElementTree, SubElement
import sys
config=Element("configuration")
sources=SubElement(config,"packageSources")
SubElement(sources,"clear")
SubElement(sources,"add",key="godot-bundled",value=sys.argv[2])
ElementTree(config).write(sys.argv[1],encoding="utf-8",xml_declaration=True)
CONFIG
  ( cd "$p"; "$sdk" build LingguanInk.csproj --source "$feed" --disable-build-servers -p:NuGetAudit=false ) > "$o/$key-build.log" 2>&1 || { tail -50 "$o/$key-build.log"; exit 3; }
done
for key in base candidate; do
  for level in normal low; do
    arm="$key-$level"
    p="$work/$key"
    mkdir "$o/$arm"
    low=0; [[ "$level" != low ]] || low=1
    if [ "$mode" = native ]; then
      gfx=(--display-driver x11 --rendering-method gl_compatibility --resolution 1280x720)
      native=1
    else
      gfx=(--headless); native=0
    fi
    INK_PIXEL_QA_OUT="$o/$arm" INK_PIXEL_QA_TICK=3262 INK_PIXEL_QA_LOW="$low" INK_PIXEL_QA_NATIVE="$native" \
      XDG_DATA_HOME="$work/data-$arm" XDG_CONFIG_HOME="$work/config-$arm" XDG_CACHE_HOME="$work/cache-$arm" \
      "$g" "${gfx[@]}" --fixed-fps 60 --audio-driver Dummy --path "$p" --quit-after 30 -- --ink-pixelfx-qa > "$o/$arm/engine.log" 2>&1
    if grep -qE '^ERROR: |^SCRIPT ERROR:' "$o/$arm/engine.log"; then cat "$o/$arm/engine.log"; exit 1; fi
  done
done
if [ "$mode" = native ]; then
  python3 "$home/compare.py" "$o"
else
  python3 - "$o" <<'PY'
import json,sys
from pathlib import Path
r=Path(sys.argv[1])
out=[]
for d in ('base-normal','candidate-normal','base-low','candidate-low'):
    v=(r/d/'engine.log').read_text().splitlines()
    shots=[json.loads(x[8:]) for x in v if x.startswith('PX_SHOT ')]
    done,=[json.loads(x[8:]) for x in v if x.startswith('PX_DONE ')]
    assert len(shots)==5 and done['pivot']==3262 and not done['actualNative'] and not any((r/d).glob('*.png'))
    out.append((shots,done['sha']))
assert out[0]==out[1] and out[2]==out[3]
assert len({a[1] for a in out})==1
strip_camera=lambda a:[{k:v for k,v in row.items() if k!='camera'} for row in a[0]]
assert strip_camera(out[0])==strip_camera(out[2])
print('ACTUAL HEADLESS PAIRED GAMEPLAY PASS; NO ORIGINAL PIXELS CLAIMED')
PY
fi
