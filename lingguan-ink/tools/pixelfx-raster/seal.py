import hashlib,json,shutil,sys
from pathlib import Path
from PIL import Image
src=Path(sys.argv[1]);dst=Path(sys.argv[2]); p=src/'receipt.json'
info=json.loads(p.read_text())
assert sorted(info['arms'])==['low','normal']
pivot=info['shared_pivot'];assert pivot==3262
files=[]
for level, shots in info['arms'].items():
    assert {s['tick'] for s in shots}=={pivot+i for i in (-1,0,1,3,6)}
    for s in shots:
        for key in ('base','candidate'):
            rel=Path(f'{key}-{level}')/f"t{s['tick']:04d}.png"
            q=src/rel
            assert not q.is_symlink() and 0<q.stat().st_size<2*1024*1024
            assert hashlib.sha256(q.read_bytes()).hexdigest()==s[f'{key}_sha256']
            with Image.open(q) as im:
                assert im.format=='PNG' and im.size==(1280,720) and not getattr(im,"text",{})
            files.append(rel)
assert len(files)==20 and sum((src/p).stat().st_size for p in files)<24*1024*1024
dst.mkdir()
for f in files+[Path('receipt.json')]:
    q=dst/f;q.parent.mkdir(parents=True,exist_ok=True);shutil.copyfile(src/f,q)
