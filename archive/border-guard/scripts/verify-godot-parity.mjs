import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { randomUUID } from 'node:crypto';
import { rm, writeFile } from 'node:fs/promises';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { createGameSystems } from '../src/app/bootstrap.js';
import { createRuntimeContext } from '../src/core/runtime-context.js';
import { BUILD_ROUTES } from '../src/data/index.js';
import { createDebugPresets } from '../src/debug/presets.js';

const ctx = createRuntimeContext();
const systems = createGameSystems(ctx);
const noop = () => {};
const presets = createDebugPresets(ctx, { systems, ui: {
  modals: { closeModal: noop },
  viewport: { fitCamera: noop, updateCamera: noop },
  hud: { renderAllUI: noop },
} });

const rows = {};
for (const wave of [1, 7, 10, 15, 20, 25, 29, 30]) {
  for (const build of Object.keys(BUILD_ROUTES)) {
    for (const tier of ['weak', 'standard', 'strong']) {
      presets.loadTestPreset({ seed: 2026, wave, build, tier });
      const hero = systems.heroStats.getHeroStats();
      const seal = systems.heroStats.getSealStats();
      const heroStats = {
        max_hp: ctx.game.hero.maxHp,
        dmg_mult: hero.dmgMult,
        skill_dmg_mult: hero.skillDmgMult,
        crit: hero.crit,
        crit_dmg: hero.critDmg,
        aspd: hero.aspd,
        move_speed: hero.moveSpd,
        range_mult: hero.rangeMult,
        skill_range_mult: hero.skillRangeMult,
        skill_cd_mult: hero.skillCdMult,
        lifesteal: hero.lifesteal,
      };
      assert(Object.values(heroStats).every(Number.isFinite));
      const sealStats = {};
      if (seal) {
        for (const key of ['dmg', 'cd', 'range', 'shots', 'chains', 'splash', 'pierce', 'beams', 'slow', 'slowDur', 'burn']) {
          assert(Number.isFinite(seal[key]), key);
          sealStats[key] = seal[key];
        }
        sealStats.route = seal.route ?? '';
      }
      rows[[wave, build, tier].join('/')] = { hero: heroStats, seal: sealStats };
    }
  }
}
assert.equal(Object.keys(rows).length, 168);

const root = fileURLToPath(new URL('../', import.meta.url));
const bundled = join(root, '.godot-tools', '4.7.2-stable', 'Godot_v4.7.2-stable_win64_console.exe');
const godot = process.env.GODOT_EXE || (process.platform === 'win32' ? bundled : 'godot');
const fixture = join(tmpdir(), `border-guard-parity-${randomUUID()}.json`);
const log = fixture + '.log';
await writeFile(fixture, JSON.stringify(rows), { flag: 'wx' });
try {
  const run = spawnSync(godot, [
    '--headless', '--log-file', log, '--path', join(root, 'godot'),
    '--script', 'res://tests/preset_parity.gd', '--', fixture,
  ], { encoding: 'utf8', timeout: 60_000, windowsHide: true });
  if (run.error) throw run.error;
  process.stdout.write(run.stdout);
  process.stderr.write(run.stderr);
  assert.equal(run.status, 0, 'Godot parity check failed');
  assert.match(run.stdout, /^PASS 168 practice presets\b/m);
} finally {
  await Promise.all([rm(fixture, { force: true }), rm(log, { force: true })]);
}
