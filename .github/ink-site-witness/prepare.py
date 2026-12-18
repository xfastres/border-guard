#!/usr/bin/env python3
import hashlib,io,subprocess,sys,tarfile
from pathlib import Path
repo,patch,target=map(Path,sys.argv[1:4])
ref=sys.argv[4] if len(sys.argv)>4 else "4c2eba45642da4cab7ec084e20724cbeff8f2328"
assert ref in ("4c2eba45642da4cab7ec084e20724cbeff8f2328","d81273791f8a36f650fafebc8b5b0bd41a82d5d5")
assert not target.exists() and repo.resolve() not in target.resolve().parents
assert hashlib.sha256(patch.read_bytes()).hexdigest()=="912b10ab036fb28ccc8b57b0db0c8806d42ec5d51f5a61f01311e2090b19137d"
def git(*a):return subprocess.check_output(["git","-C",str(repo),*a])
assert git("rev-parse",ref+":lingguan-ink").decode().strip()=="968a3cad4a21feda5301d88da7834720e41b5fcf"
with tarfile.open(fileobj=io.BytesIO(git("archive","--format=tar",ref,"lingguan-ink")),mode="r:") as archive:
    archive.extractall(target,filter="data")
subprocess.run(["git","apply","--check",str(patch.resolve())],cwd=target,check=True)
subprocess.run(["git","apply",str(patch.resolve())],cwd=target,check=True)
code=target/"lingguan-ink"/"Code"
(code/"InkSiteWitness.cs").write_bytes((Path(__file__).parent/"InkSiteWitness.cs.txt").read_bytes())
f=code/"InkGame.cs"
s=f.read_text(encoding="utf-8")
for a,b in [
    ("        var userArgs = OS.GetCmdlineUserArgs();","        PrepareSiteWitness(userArgs);"),
    ("        if (_growthPreview >= 0) frame = GrowthPreviewInput();","        if (_stReplay) frame = SiteWitnessStep(ref dt);"),
    ("        _hud.Refresh();\n        if (_shot >= 0)","        if (_stReplay) ObserveSiteWitnessSafely();")]:
    assert s.count(a)==1,a
    i=a.find("\n")
    s=s.replace(a,a+"\n"+b if i<0 else a[:i]+"\n"+b+a[i:])
f.write_text(s,encoding="utf-8")
print(ref,target/"lingguan-ink")
