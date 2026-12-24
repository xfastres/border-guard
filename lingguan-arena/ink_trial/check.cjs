// Replay deterministic controls without a browser. UI and rendering are tested separately.
const fs = require('node:fs')
const vm = require('node:vm')
const assert = require('node:assert/strict')
const el = {style:{},classList:{toggle(){}},getContext(){}}
const context = {
  document:{querySelector:()=>el},window:{addEventListener(){}},
  matchMedia:()=>({matches:false}),Image:class{decode(){return new Promise(()=>{})}},
  art:{unloaded:1},motionData:require('./motion.json'),poses:require('./poses.json'),assert,
}
vm.runInNewContext(fs.readFileSync(__dirname+'/stage.js','utf8')+`
function advance(seconds) {
  for(let i=0;i<seconds*120;i++)update(1/120)
}
for(let w of [0,1]){
  const length=(p,q)=>Math.hypot(p[0]-q[0],p[1]-q[1])
  let prev=sample(0,w),positions=[]
  for(let j=1;j<=200;j++){
    const r=sample(j/200,w)
    assert(Math.abs(length(r.shoulder,r.elbow)-76)<1e-5)
    assert(Math.abs(length(r.elbow,r.wrist)-64)<1e-5)
    assert(Math.abs(length(r.grip,r.tip)-motionData.lengths[w])<1e-5)
    assert(length(prev.grip,r.grip)<16)
    assert(r.lower<=r.upper)
    if(j>=88&&j<=140)assert(length(prev.grip,r.grip)>0.1)
    prev=r;positions.push(r.grip)
  }
  assert(length(positions[67],positions[121])>280)
  assert(length(prev.grip,sample(0,w).grip)<1e-5)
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
