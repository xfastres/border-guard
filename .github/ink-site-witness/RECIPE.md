# Optional ground label: raw site-vs-decoration witness, not product

Fixture target is d81273791f8a36f650fafebc8b5b0bd41a82d5d5 (game-tree
968a3cad4a21feda5301d88da7834720e41b5fcf), with the identified opt-in Windows
worker patch SHA 912b10ab036fb28ccc8b57b0db0c8806d42ec5d51f5a61f01311e2090b19137d.
Nothing is enabled by default. The proof uses one same compiled scratch project
with the experiment off/on. It never touches a public build, device save or CI.
The accepted runner logic is pinned but optional, not shipped.

Prepare from a Git repository containing the exact tree:

    python3 prepare.py "$REPO" "$SITE_TAG_PATCH" "$NEW_SCRATCH" 4c2eba45642da4cab7ec084e20724cbeff8f2328

Use the canonical commit argument instead if your repository has that Git object
instead of the verified local mirror. Set PROJECT="$NEW_SCRATCH/lingguan-ink".
Build with .NET SDK8 and Godot4.7.2 Mono ed1daf0bf; use only the already available
local official feed, an isolated HOME/XDG/TMP, NuGet.Config with cleared package
sources, then dotnet restore/build and Godot headless editor import.

Graphical capture is only for a graphical worker with GL, supported Chinese
font (e.g. Noto Sans CJK SC), and a configured display or working Xvfb. In fresh
empty CAP directory with actual Godot executable:

    for MODE in walk warning; do
      for FLAG in off on; do
        export INK_SITE_WITNESS_OUT="$CAP/$MODE-$FLAG"
        mkdir -p "$INK_SITE_WITNESS_OUT"
        OPT=
        if [ "$FLAG" = on ]; then OPT=--journey-site-tags; fi
        xvfb-run -a -s '-screen 0 1280x720x24' "$GODOT_MONO" --fixed-fps 60 \
          --resolution 1280x720 --path "$PROJECT" -- "--ink-site-witness=$MODE" \
          --site-warn-lead=2 $OPT > "$INK_SITE_WITNESS_OUT/game.log" 2>&1
      done
    done
    python3 compare.py "$CAP" > "$CAP/receipt.json"

For headless proof only: remove xvfb-run and use Godot --headless, adding the
user argument --ink-site-witness-trace after the delimiter. It never writes PNGs.
Both actual on/off arms per mode have passed headless on the final fixture. Native
frames, fonts and raster comparisons were not run here (no DISPLAY or Xvfb).

- Spawn t0: original near decorative lamp projected at ~584,321; purely procedural
  landmark, no F prompt even on an actual F press. Memory remains unclaimed.
- t30: normal steering from origin to (201,197) Memory. True range is106.17
  inside 108. Expected optional [F] 收魄 fits around (660..740,446..468).
- t31: actual Godot F grants one ordinary 12 XP orb, no duplicate reward from a
  second F, changes the original Memory to claimed, no label in either arm.
- Separate natural warning replay: seed128 normal authored world from t0. Route2
  approaches the genuine Memory after steering NE; intentionally turns off Light,
  Heavy and Flying assist through real settings at t1165 to let the last swing
  finish naturally. No actor placement, added enemies, stat/clock edits or early
  claims. A quiet eligible label at t1199 around (510..590,395..417) must disappear
  at t1200 while the same Memory remains legal and unclaimed. The authored amber
  Gallery really crosses the center of the would-be badge; neither a Boss red
  zone nor a synthetic marker. Raw arms should match exactly at warning onset.
- Real pixel gate on a capable renderer: expect the two positive on/off frames
  to differ only inside the projected bounds with 2px antialias margin; exact
  matching negative frames. Inspect CJK glyph/readability and warning on top.
  This is fixed-step capture, not Windows/real-time FPS/user approval evidence.
