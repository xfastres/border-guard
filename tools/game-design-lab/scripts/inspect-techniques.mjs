import fs from 'node:fs';
import path from 'node:path';

const dir = path.resolve('src/data');
const files = [
  'techniques.returnEdge',
  'techniques.thunder',
  'techniques.lantern',
  'techniques.advanced',
  'techniques.combos',
];

for (const f of files) {
  const p = path.join(dir, `${f}.ts`);
  if (!fs.existsSync(p)) {
    console.log(`=== ${f} MISSING ===`);
    continue;
  }
  const src = fs.readFileSync(p, 'utf8');
  const re = /id:\s*'([^']+)',\s*\n\s*name:\s*'([^']+)',[\s\S]*?slots:\s*\[([^\]]*)\]/g;
  const out = [];
  let m;
  while ((m = re.exec(src))) {
    out.push(`${m[1]} | ${m[2]} | ${m[3].replace(/'/g, '').trim()}`);
  }
  console.log(`=== ${f} (${out.length}) ===`);
  console.log(out.join('\n'));
}
