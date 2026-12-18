import { MAX_FLOATS, MAX_RINGS } from '../../data/index.js';

export function createVfxManager(runtimeCtx, battleVfx) {
  const freeRings = [];
  const freeFloats = [];

  function addRing(x, y, col, r){
    const { rings } = runtimeCtx.game;
    const record = (rings.length >= MAX_RINGS ? rings.shift() : freeRings.pop()) || {};
    record.x = x; record.y = y; record.col = col; record.r = r;
    record.t = record.max = 0.34;
    rings.push(record);
    battleVfx?.onRing(x, y, col, r);
  }

  let floatSeq = 0;

  function addFloat(x, y, txt, col = '#fff', big = false){
    const { floats } = runtimeCtx.game;
    let ox = x, oy = y;
    let nearby = 0;
    for (let i = Math.max(0, floats.length - 8); i < floats.length; i++) {
      const f = floats[i];
      if (Math.abs(f.x - ox) < 0.65 && Math.abs(f.y - oy) < 0.55) nearby++;
    }
    if (nearby > 0) {
      floatSeq = (floatSeq + 1) % 6;
      const lane = (floatSeq % 3) - 1;
      ox += lane * 0.34;
      oy -= Math.min(nearby, 3) * 0.38;
    }
    const record = (floats.length >= MAX_FLOATS ? floats.shift() : freeFloats.pop()) || {};
    record.x = ox; record.y = oy; record.txt = txt; record.col = col; record.big = big;
    record.t = record.max = big ? 1.05 : 0.72;
    floats.push(record);
    battleVfx?.onFloat(ox, oy, txt);
  }

  function age(list, dt, free, limit, moving = false) {
    let next = 0;
    for (const record of list) {
      record.t -= dt;
      if (moving) record.y -= dt * (record.big ? .95 : .68);
      if (record.t > 0) list[next++] = record;
      else if (free && free.length < limit) free.push(record);
    }
    list.length = next;
  }

  function updateVfx(dt){
    const game = runtimeCtx.game;
    game.shake = Math.max(0, game.shake - dt * 18);
    age(game.rings, dt, freeRings, MAX_RINGS);
    age(game.floats, dt, freeFloats, MAX_FLOATS, true);
    age(game.beams, dt);
    age(game.bolts, dt);
    battleVfx?.advance(dt);
  }

  return { addRing, addFloat, updateVfx };
}
