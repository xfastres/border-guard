import { describe, expect, it } from 'vitest';
import { analyzeBuild, compareBuilds, generateRandomBuild } from '../src/lib/buildAnalysis';
import { seedConfig } from '../src/data/seed';
import { IssueBag, validateBuilds } from '../src/lib/validation';
import { ACTION_SLOTS } from '../src/types/domain';

const config = seedConfig();

describe('构筑分析', () => {
  it('12 套候选构筑都能分析，且没有未知剑诀', () => {
    expect(config.builds.length).toBe(12);
    for (const b of config.builds) {
      const a = analyzeBuild(b, config.techniques, config.combos);
      expect(a.unknown, b.id).toEqual([]);
      expect(a.buildId).toBe(b.id);
    }
  });

  it('理论 DPS 必须明确标注为理论估算并写明假设', () => {
    for (const b of config.builds) {
      const a = analyzeBuild(b, config.techniques, config.combos);
      expect(a.theoreticalDps.isTheoretical).toBe(true);
      expect(a.theoreticalDps.assumptions.length, b.id).toBeGreaterThan(0);
      expect(Number.isFinite(a.theoreticalDps.value)).toBe(true);
    }
  });

  it('不编造胜率、实际伤害或清场时间', () => {
    const a = analyzeBuild(config.builds[0], config.techniques, config.combos);
    const keys = Object.keys(a).join(' ');
    expect(keys).not.toMatch(/winRate|clearTime|actualDamage|realDps/);
  });

  it('能力评分为有限数值', () => {
    for (const b of config.builds) {
      const a = analyzeBuild(b, config.techniques, config.combos);
      for (const [k, v] of Object.entries(a.capability)) {
        expect(Number.isFinite(v), `${b.id}.${k}`).toBe(true);
      }
    }
  });

  it('伤害来源占比不超过 1 且都带说明', () => {
    for (const b of config.builds) {
      const a = analyzeBuild(b, config.techniques, config.combos);
      const total = a.damageSources.reduce((s, d) => s + d.estimatedShare, 0);
      expect(total).toBeLessThanOrEqual(1.0001);
      for (const d of a.damageSources) {
        expect(d.note.length).toBeGreaterThan(0);
        expect(d.estimatedShare).toBeGreaterThanOrEqual(0);
      }
    }
  });

  it('候选构筑本身没有冲突与槽位错误', () => {
    const bag = new IssueBag();
    validateBuilds(config.builds, config.techniques, bag);
    const errors = bag.issues.filter((i) => i.severity === 'error');
    expect(errors.map((e) => `${e.rule} @ ${e.targetId}: ${e.message}`)).toEqual([]);
  });

  it('激活的组合技与门派覆盖一致', () => {
    for (const b of config.builds) {
      const a = analyzeBuild(b, config.techniques, config.combos);
      for (const c of a.activeCombos) {
        // 组合技所需门派必须都出现在构筑覆盖里
        for (const s of c.schools) {
          expect(a.schools, `${b.id} 激活 ${c.id}`).toContain(s);
        }
      }
    }
  });

  it('未满足的组合条件会列出缺少的剑诀', () => {
    const a = analyzeBuild(config.builds[0], config.techniques, config.combos);
    for (const u of a.unmetCombo) {
      expect(u.missing.length).toBeGreaterThan(0);
      expect(u.techniqueName.length).toBeGreaterThan(0);
    }
  });

  it('覆盖范围条目对应实际槽位', () => {
    const a = analyzeBuild(config.builds[0], config.techniques, config.combos);
    for (const c of a.coverage) {
      expect(ACTION_SLOTS).toContain(c.slot);
      expect(Number.isFinite(c.range)).toBe(true);
    }
  });
});

describe('构筑对比', () => {
  const [a, b] = config.builds;

  it('共有 / 独有剑诀划分自洽', () => {
    const r = compareBuilds(a, b, config.techniques, config.combos);
    const idsA = new Set(ACTION_SLOTS.flatMap((s) => a.slots[s] ?? []));
    const idsB = new Set(ACTION_SLOTS.flatMap((s) => b.slots[s] ?? []));
    expect(r.sharedTechniques.length).toBe([...idsA].filter((x) => idsB.has(x)).length);
    expect(r.onlyA.length).toBe([...idsA].filter((x) => !idsB.has(x)).length);
    expect(r.onlyB.length).toBe([...idsB].filter((x) => !idsA.has(x)).length);
  });

  it('能力差值等于两者之差', () => {
    const r = compareBuilds(a, b, config.techniques, config.combos);
    for (const k of Object.keys(r.capabilityDiff) as (keyof typeof r.capabilityDiff)[]) {
      expect(r.capabilityDiff[k]).toBeCloseTo(r.a.capability[k] - r.b.capability[k], 0);
    }
  });

  it('DPS 差值带有「不代表实机表现」的说明', () => {
    const r = compareBuilds(a, b, config.techniques, config.combos);
    expect(r.dpsDiff).toBeCloseTo(r.a.theoreticalDps.value - r.b.theoreticalDps.value, 6);
    expect(r.dpsDiffNote).toMatch(/理论|不代表实机/);
  });
});

describe('随机构筑生成器', () => {
  it('相同种子生成相同构筑（可复现）', () => {
    const x = generateRandomBuild(config.techniques, { seed: 42 });
    const y = generateRandomBuild(config.techniques, { seed: 42 });
    expect(x.slots).toEqual(y.slots);
    const z = generateRandomBuild(config.techniques, { seed: 43 });
    expect(z.slots).not.toEqual(x.slots);
  });

  it('200 个种子生成的构筑全部合法（无 error）', () => {
    const failures: string[] = [];
    for (let seed = 1; seed <= 200; seed++) {
      const build = generateRandomBuild(config.techniques, { seed });
      const bag = new IssueBag();
      validateBuilds([build], config.techniques, bag);
      const errors = bag.issues.filter((i) => i.severity === 'error');
      if (errors.length > 0) {
        failures.push(`seed ${seed}: ${errors.map((e) => e.rule).join(',')}`);
      }
    }
    expect(failures).toEqual([]);
  });

  it('默认不装配绝技槽（当前游戏没有绝技门派插槽）', () => {
    for (let seed = 1; seed <= 30; seed++) {
      const build = generateRandomBuild(config.techniques, { seed });
      expect(build.slots.ult).toEqual([]);
    }
  });

  it('门派筛选生效', () => {
    const byId = new Map(config.techniques.map((t) => [t.id, t] as const));
    for (let seed = 1; seed <= 20; seed++) {
      const build = generateRandomBuild(config.techniques, { seed, schools: ['thunder'] });
      for (const slot of ACTION_SLOTS) {
        for (const id of build.slots[slot]) {
          expect(byId.get(id)!.schools).toContain('thunder');
        }
      }
    }
  });

  it('生成的构筑不会跨槽重复同一张剑诀', () => {
    for (let seed = 1; seed <= 50; seed++) {
      const build = generateRandomBuild(config.techniques, { seed });
      const all = ACTION_SLOTS.flatMap((s) => build.slots[s]);
      expect(new Set(all).size).toBe(all.length);
    }
  });

  it('生成的构筑不会同时装配互相冲突的剑诀', () => {
    const byId = new Map(config.techniques.map((t) => [t.id, t] as const));
    for (let seed = 1; seed <= 50; seed++) {
      const build = generateRandomBuild(config.techniques, { seed });
      const all = ACTION_SLOTS.flatMap((s) => build.slots[s]);
      for (const id of all) {
        const t = byId.get(id)!;
        for (const c of t.conflictsWith) {
          expect(all, `seed ${seed}: ${id} 与 ${c} 同时装配`).not.toContain(c);
        }
      }
    }
  });
});
