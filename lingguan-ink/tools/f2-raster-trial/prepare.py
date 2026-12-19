"""Wire a lossless diagnostic solely in an exported, non-git scratch project."""
from pathlib import Path
import shutil, subprocess, sys
if len(sys.argv)!=2:
    raise SystemExit("prepare.py ABSOLUTE_SCRATCH/lingguan-ink")
project=Path(sys.argv[1]).resolve(strict=True)
if subprocess.run(["git","-C",str(project),"rev-parse","--is-inside-work-tree"],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:
    raise SystemExit("refusing to instrument an actual working tree")
p=project/"Code"
def edit(name,swaps):
    f=p/name
    src=f.read_text(encoding="utf-8")
    for a,b in swaps:
        assert src.count(a)==1,(f,a,src.count(a))
        src=src.replace(a,b)
    f.write_text(src,encoding="utf-8")
edit("InkParticleDrawBudget.cs",[
    ("    private bool _throttled;","    private bool _throttled;\n    internal static bool CaptureBypass;"),
    ("_throttled = world.LowVfx &&","_throttled = !CaptureBypass && world.LowVfx &&"),
])
edit("InkActorArt.cs",[("    private static Vector2[] Outline(","    internal static Vector2[] Outline(")])
edit("InkGame.cs",[
    ("        var userArgs = OS.GetCmdlineUserArgs();","        var userArgs = OS.GetCmdlineUserArgs();\n        try { PrepareFxRaster(userArgs); } catch (System.Exception ex) { FailFxRaster(ex.ToString()); return; }\n        if (_fxRasterOut!=null) return;"),
    ("        float dt = (float)delta;","        if (_fxRasterOut!=null)\n        {\n            if (!AdvanceFxRaster()) return;\n        }\n        else\n        {\n        float dt = (float)delta;"),
    ("        _camera.GlobalPosition = Sim.World.CameraPos","        }\n        _camera.GlobalPosition = Sim.World.CameraPos"),
    ("        _hud.Refresh();","        _hud.Refresh();\n        QueueFxRaster();"),
])
target=p/"InkFxRasterWit.cs"
if target.exists():raise SystemExit("trace controller already exists")
shutil.copyfile(Path(__file__).with_name("InkFxRasterWit.cs.txt"),target)
