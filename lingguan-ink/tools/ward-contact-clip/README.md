# Ward footwork comparison (optional diagnostic only)

Takes the opt-in Ward body-contact experiment through the actual Godot scene and inputs. Production has no command-line hook. This tool creates a disposable Git archive, injects the fixture and compiles once. It starts the same approved Boss at the same footpoints, with the same clock and test goal. It never moves a player or Boss directly after the recording starts. The opening 34 forward-input and 10 tangent-input ticks are shared; afterwards both arms steer toward the same scripted goal (coordinates can differ because of collision).

Onset and move receipt from Godot 4.7.2 .NET at fixed 60 simulation ticks/s:
- Closest ordinary approach: 0.50763 off, 56.00018 on. Ten horizontal-to-stance tangent ticks move 47.66868 in both.
- Both dash on frame 221, pass through, land on frame 230 after approximately 190 world units, then pay the real Z response (two cracks) on frame 236. One earned/cast/credited counter, 120/120 HP.
- The lab intentionally pre-rolls the genuine stage and sets initial test position. This is not an ordinary campaign recording or a judgement about commercial feel.

Invoke from anywhere against an exact local Git commit containing the optional body-contact implementation (first reference b789a04). DOTNET_ROOT and a supported SDK plus GODOT pointing to the mono executable; optional GODOT_FEED for offline restore. The physical runner requires xvfb/xauth, ffmpeg, and optionally the Noto Sans CJK system font for the pair labels.

    GODOT=/path/to/Godot-mono bash lingguan-ink/tools/ward-contact-clip/run.sh /path/to/source-checkout COMMIT /new/output/directory

The arguments are git checkout, immutable source commit, a nonexistent output directory; append --trace-only to explicitly skip all screenshots/film. The internal generated flags are --ink-ward-contact-clip=off or =on. Two 1280×720 original-rate files and a 1:1-center-crop split-screen file are only emitted in visual mode: off.mp4, on.mp4, Lingguan-R5-Ward-Input-AB.mp4. All are 270 engine-drawn frames / 4.500 seconds at fixed 60 Hz. Files off.log/on.log and the source SHA carry the receipts. The display engine and previews do not touch the owner's profile.

Budget: one Godot process/movie writer at a time and one assembly; the harness does not retain a frame array (one 1280×720 RGBA buffer is about 3.52 MiB). Temporary graphical capture filesystem needs at least 512 MiB; do not run it inside a small local tmpfs. A verified full viewport MP4 displaces each regenerable AVI before the next arm. Full viewport MP4s and the A/B stay in the output. Peak real RAM/CPU/60 fps were not measured. Native graphics were not run in the development sandbox; both operation/control receipts were obtained there in --trace-only. Review the actual capture and sound before reporting visible success.
