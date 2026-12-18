# Optional R6: measure one Journey caption without including the candidate in production

The archived source is the unmodified R6 c37dd3a9f7922dd060675f5302f13900cf890d64. The local mirror ffa83b32e324796cfd00a9486a82249d49acbea7 is accepted only if its selected Git object modes and all 70 file hashes exactly match source.lock.json. The lock was independently checked against the canonical GitHub blobs. Other commits, including the earlier local caption-candidate commit, are rejected. This does not change default behavior or markup in the real project.

The test tool extracts only locked C# source, scenes, configuration and the two source replay helpers. It injects the Journey-only candidate condition and the diagnostic switches in a disposable projection, compiles one DLL, verifies the single SHA between arms and never captures an exported package. Old, new and transparent mask use identical existing R5 ward-contact OFF inputs. Capture is native unscaled 1280×720 PNG at frames 0, 15, 23, 31 and 42. The old and new arms keep every remaining world caption, HUD element, entrance ring and danger shape; only the auxiliary transparent mask isolates the selected title. Actual framebuffer projection and bounds come from FramePostDraw. Any RGB difference outside the original glyph-and-shadow alpha is a failed gate, even one pixel. Engine capture is not a native real-time frame-rate test.

The independent genuine normal entrance controls reuse the original Ward Movie pilot from tick zero through earned progress, no fixture placements, difficulty flags or saved progress. They require a visible named boss HUD and normal chime/ring; only old has the floating world title. After the strict pixel gate, still do a human side-by-side pass for readability before deciding whether the small presentation change belongs in the product.

Prerequisites: exact Godot 4.7.2 Godot Mono binary with GODOT_MONO, an installed .NET 8 SDK with DOTNET_ROOT when required, Python/Pillow, Chinese fonts and a graphics display. Builds select a locally installed .NET 8 SDK in their private stage (the local checked runtime is 8.0.428). An optional GODOT_FEED provides the authorized Mono NuGet feed.

Native graphical A/B, using a repository containing the directly pinned R6 commit:

    xvfb-run -a -s '-screen 0 1280x720x24' python3 lingguan-ink/tools/journey-caption-raster/run.py /path/to/pinned-checkout /tmp/r6-caption-pixels

Headless deterministic/identity preflight using the permitted local projection:

    python3 lingguan-ink/tools/journey-caption-raster/run.py /path/to/local-mirror /tmp/r6-caption-trace \
      --ref ffa83b32e324796cfd00a9486a82249d49acbea7 --trace-only

Headless manifests explicitly record raster not-run; no dummy images are saved. Graphical receipts contain no AVI or runtime/export data: only fifteen PNGs, logs, exact state equality records and manifest. In the optional separate workflow, explicitly include [ink-caption-raster] in the push's head message. Its second checkout is the full pinned canonical commit, not a moving branch. Its result never overrides an unrelated F2/smoke job.
