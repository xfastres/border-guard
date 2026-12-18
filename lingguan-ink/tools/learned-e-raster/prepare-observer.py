#!/usr/bin/env python3
import io, subprocess, sys, tarfile
from pathlib import Path
from shutil import copytree
stage,target=map(Path,sys.argv[1:3])
assert not target.exists() and stage.resolve() not in target.resolve().parents
ref="9a3d4487deb3e395ba2fbe4dda01245f42b6ffe0"
p=target/"lingguan-ink"
copytree(stage/"lingguan-ink",p)
code=p/"Code"
def swap(f,anchor,new):
    s=f.read_text(encoding="utf-8");assert s.count(anchor)==1,anchor
    f.write_text(s.replace(anchor,new),encoding="utf-8")
w=(p/"tools/ward-movie/InkWardMovie.cs.txt").read_text(encoding="utf-8")
a="    private static InputFrame MovieHand("
b="    private void PrepareWardMovie()"
assert w.count(a)==w.count(b)==1
hand=a+w.split(a,1)[1].split(b,1)[0].rstrip()
(code/"InkLearnedEAudit.cs").write_text((Path(__file__).parent/"InkLearnedEAudit.cs.txt").read_text(encoding="utf-8").replace("    /* WARD_PILOT */",hand),encoding="utf-8")
a="        var userArgs = OS.GetCmdlineUserArgs();"
swap(code/"InkGame.cs",a,a+'\n        if (System.Array.IndexOf(userArgs, "--ink-learned-e-audit") >= 0) RunBatch(RunLearnedEAudit);')
a="        e.Hp -= finalDmg;"
swap(code/"CombatSimulation.cs",a,a+'\n        LearnedAuditDamage?.Invoke(e,source,automatic,finalDmg,_learnedAuditOrigin);')
swap(code/"CombatSimulation.cs","        UpdateFlyingSwords(dt);",'        using(LearnAuditOrigin("wave")) UpdateFlyingSwords(dt);')
a="            void Impact()\n            {"
swap(code/"InkCardCast.cs",a,a+'\n                using var __learnedAudit = LearnAuditOrigin(slot == ActionSlot.Flying ? "learned-card" : null);')
for h in ["Light","Flying","Heavy"]:
    a=f"        Meter.Cast(HitSource.{h}, automatic);"
    assert (code/"CombatSimulation.cs").read_text().count(a)==1,h
    swap(code/"CombatSimulation.cs",a,a+f"\n        LearnedAuditCast?.Invoke(HitSource.{h}, automatic);")
NL=chr(10)
(code/"InkLearnedEFrame.cs").write_bytes((Path(__file__).parent/"InkLearnedEFrame.cs.txt").read_bytes())
a="        var userArgs = OS.GetCmdlineUserArgs();"
swap(code/"InkGame.cs",a,a+NL+"        PrepareLearnedFrame(userArgs);")
a="        if (_growthPreview >= 0) frame = GrowthPreviewInput();"
swap(code/"InkGame.cs",a,a+NL+"        if (_learnedFrame) { frame = default; dt = 0; }")
a="        _hud.Refresh();"+NL+"        if (_shot >= 0)"
swap(code/"InkGame.cs",a,"        _hud.Refresh();"+NL+"        if (_learnedFrame && _learnedTrace) ReadLearnedFrame();"+NL+"        if (_shot >= 0)")
print("b126aff2a77120cf98ef081e70f402e83d371758",ref,p)
