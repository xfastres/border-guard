"""Package a self-contained offline preview. Run from any working directory."""
import base64
import json
from pathlib import Path
import sys

here = Path(__file__).resolve().parent
assets = here.parent / 'assets'
sources = {n: here / 'art' / (n + '.png') for n in ['snow', 'crane', 'clouds', 'stances', 'arm']}
for name, source in [('floor', 'env/ground_court'), ('lamp', 'env/lantern'),
                     ('wisp', 'sprites/enemy_wisp'), ('boss', 'sprites/enemy_boss')]:
    sources[name] = assets / (source + '.png')
images = {k: 'data:image/png;base64,' + base64.b64encode(v.read_bytes()).decode()
          for k, v in sources.items()}
html = (here / 'stage.html').read_text()
code = (here / 'stage.js').read_text()
poses = json.loads((here / 'poses.json').read_text())
assert all(len(f) == 9 for f in poses) and len(poses) == 8
Path(sys.argv[1]).write_text(html.replace('/*GAME*/', code)
    .replace('/*MOTION*/', (here/'motion.json').read_text())
    .replace('/*POSES*/', json.dumps(poses)).replace('/*ART*/', json.dumps(images)))
