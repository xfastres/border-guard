"""Inject a review-only replay controller into a disposable copy of Godot source."""
from pathlib import Path
import shutil,subprocess,sys
p=Path(sys.argv[1]).resolve()
if subprocess.run(['git','-C',str(p),'rev-parse','--is-inside-work-tree'],stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:
    raise ValueError('select a disposable source copy')
f=p/'Code/InkGame.cs';s=f.read_text();added=p/'Code/InkWardContactClip.cs'
if added.exists():raise ValueError('select a fresh stage')
for a,x in [('        var userArgs = OS.GetCmdlineUserArgs();','\n        PrepareR5ContactClip(userArgs);'),
('        if (_growthPreview >= 0) frame = GrowthPreviewInput();','\n        if (_r5Clip) frame = R5ContactClipInput();'),
('        _journal?.Observe(Sim);','\n        if (_r5Clip) ObserveR5ContactClip();')]:
     if s.count(a)!=1:raise ValueError('unexpected canonical hook: '+a)
     s=s.replace(a,a+x)
shutil.copyfile(Path(__file__).with_name('InkWardContactClip.cs.txt'),added)
f.write_text(s)
