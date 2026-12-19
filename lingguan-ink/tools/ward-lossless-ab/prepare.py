"""Only mutates a non-repository scratch copy; shipped game remains unchanged."""
from pathlib import Path
import shutil,subprocess,sys
if len(sys.argv)!=2: raise SystemExit("python prepare.py /ABSOLUTE/SCRATCH/lingguan-ink")
p=Path(sys.argv[1]).resolve()
if subprocess.run(['git','-C',str(p),'rev-parse','--is-inside-work-tree'],
                  stdout=subprocess.DEVNULL,stderr=subprocess.DEVNULL).returncode==0:
    raise SystemExit("refusing to insert diagnostic sources into a real Git working tree")
scene=(p/'Main.tscn').read_text()
if 'name="ContactRelief"' not in scene: raise SystemExit('choose a source with the actual R3 contact overlay')
file=p/'Code/InkGame.cs'
if 'PrepareWardMovie()' not in file.read_text():
    subprocess.check_call([sys.executable,str(p/'tools/ward-movie/prepare.py'),str(p)])
a=file.read_text()
hooks=[('if(System.Array.IndexOf(userArgs,"--ink-ward-movie")>=0)PrepareWardMovie();',
        '\n        PrepareWardLosslessAb(userArgs);'),('        _hud.Refresh();','\n        QueueWardLosslessAb();')]
for src,target in hooks:
    if a.count(src)!=1:raise SystemExit(f'expected one known production hook: {src}')
    a=a.replace(src,src+target)
name=p/'Code/InkWardLosslessAB.cs'
if name.exists(): raise SystemExit("scratch copy's A/B controller already exists")
shutil.copyfile(Path(__file__).with_name('InkWardLosslessAB.cs.txt'),name)
file.write_text(a)
