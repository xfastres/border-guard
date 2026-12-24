// Replay deterministic controls without a browser. UI and rendering are tested separately.
const fs = require('node:fs')
const vm = require('node:vm')
const assert = require('node:assert/strict')
const el = {style:{},classList:{toggle(){}},getContext(){}}
const context = {
  document:{querySelector:()=>el},window:{addEventListener(){}},
  matchMedia:()=>({matches:false}),Image:class{decode(){return new Promise(()=>{})}},
  art:{unloaded:1},poses:require('./poses.json'),assert,
}
vm.runInNewContext(fs.readFileSync(__dirname+'/stage.js','utf8')+`
function advance(seconds) {
  for(let i=0;i<seconds*120;i++)update(1/120)
}
for(let w of [0,1]){
  clearStage()
  weapon=w
  act('KeyC')
  assert(pair)
  act('Enter')
  assert(!pair)
  pressed=true
  advance(14)
  assert.equal(mode,'won')
  assert.equal(kills,4)
}
act('Enter')
advance(27)
assert.equal(mode,'lost')
act('Enter')
assert.equal(hero.hp,5)
keys.add('KeyA')
const x=hero.x
act('Space')
advance(.13)
assert(hero.x<x-220 && hero.immune>0)
keys.clear()
act('Escape')
assert.equal(mode,'study')
assert.equal(enemies.length,0)
`,context)
console.log('PASS two swords, victory, defeat, retry, dodge, exit')
