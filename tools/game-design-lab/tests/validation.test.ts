import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import { validateConfig, validateTechniques, IssueBag } from '../src/lib/validation';
import { seedConfig } from '../src/data/seed';
import { parseInkTrialLog } from '../src/lib/parsers';
import { detectAnomalies } from '../src/lib/anomaly';
import type { LabConfig, Technique, TrialRecord } from '../src/types/domain';

const IMPORT_DIR = join(process.cwd(), 'data', 'imported');

function loadRealRecords(): TrialRecord[] {
  const files = readdirSync(IMPORT_DIR).filter((f) => f.endsWith('.log')).sort();
  const all: TrialRecord[] = [];
  for (const f of files) {
    all.push(...parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f).records);
  }
  return all;
}

const base = seedConfig();
const sampleTechnique: Technique = base.techniques[0];

function cloneTechnique(overrides: Partial<Technique>): Technique {
  return { ...JSON.parse(JSON.stringify(sampleTechnique)), ...overrides };
}

function rulesOf(config: LabConfig): string[] {
  return validateConfig(config).issues.map((i) => i.rule);
}

describe('非法输入会被校验拦住', () => {
  it('重复 ID', () => {
    const dup = cloneTechnique({ id: sampleTechnique.id });
    const config = { ...base, techniques: [sampleTechnique, dup] };
    expect(rulesOf(config)).toContain('duplicate-id');
  });

  it('空名称', () => {
    const config = { ...base, techniques: [cloneTechnique({ name: '  ' })] };
    expect(rulesOf(config)).toContain('empty-name');
  });

  it('非法门派', () => {
    const config = { ...base, techniques: [cloneTechnique({ school: 'ghost' as never })] };
    expect(rulesOf(config)).toContain('invalid-school');
  });

  it('非法动作槽', () => {
    const config = { ...base, techniques: [cloneTechnique({ slots: ['legs' as never] })] };
    expect(rulesOf(config)).toContain('invalid-slot');
  });

  it('基础剑诀跨门派', () => {
    const config = {
      ...base,
      techniques: [cloneTechnique({ rarity: 'basic', schools: ['returnEdge', 'thunder'] })],
    };
    expect(rulesOf(config)).toContain('basic-multi-school');
  });

  it('组合技门派数量不对', () => {
    const dualWithThree = cloneTechnique({
      rarity: 'dual',
      schools: ['returnEdge', 'thunder', 'lantern'],
    });
    const config = { ...base, techniques: [dualWithThree] };
    expect(rulesOf(config)).toContain('dual-school-count');
  });

  it('等级小于 1', () => {
    const config = { ...base, techniques: [cloneTechnique({ level: 0 })] };
    expect(rulesOf(config)).toContain('invalid-level');
  });

  it('负数范围 / 数量', () => {
    const config = { ...base, techniques: [cloneTechnique({ range: -10, attackCount: -1 })] };
    expect(rulesOf(config)).toContain('negative-value');
  });

  it('引用不存在的触发下游', () => {
    const config = { ...base, techniques: [cloneTechnique({ triggers: ['no-such-id'] })] };
    expect(rulesOf(config)).toContain('dangling-trigger');
  });

  it('引用不存在的组合条件 / 冲突 / 进化目标', () => {
    expect(rulesOf({ ...base, techniques: [cloneTechnique({ comboRequires: ['nope'] })] })).toContain(
      'dangling-combo-require',
    );
    expect(rulesOf({ ...base, techniques: [cloneTechnique({ conflictsWith: ['nope'] })] })).toContain(
      'dangling-conflict',
    );
    expect(rulesOf({ ...base, techniques: [cloneTechnique({ evolvesTo: ['nope'] })] })).toContain(
      'dangling-evolve',
    );
  });

  it('自己引用自己', () => {
    expect(rulesOf({ ...base, techniques: [cloneTechnique({ conflictsWith: [sampleTechnique.id] })] })).toContain(
      'self-conflict',
    );
    expect(rulesOf({ ...base, techniques: [cloneTechnique({ comboRequires: [sampleTechnique.id] })] })).toContain(
      'self-combo-require',
    );
  });

  it('缺少六个设计问题的回答', () => {
    const t = cloneTechnique({});
    t.answers.balanceRisk = '';
    const config = { ...base, techniques: [t] };
    expect(rulesOf(config)).toContain('missing-answer');
  });

  it('无法满足的触发条件', () => {
    // 「剑意已满」只在绝技槽有意义
    const t = cloneTechnique({ triggerCondition: 'intentFull', slots: ['light'] });
    const config = { ...base, techniques: [t] };
    expect(rulesOf(config)).toContain('unsatisfiable-condition');
  });

  it('触发概率为 0 视为永不生效', () => {
    const t = cloneTechnique({ triggerChance: 0 });
    const config = { ...base, techniques: [t] };
    expect(rulesOf(config)).toContain('unsatisfiable-condition');
  });

  it('触发概率超过 1', () => {
    const t = cloneTechnique({ triggerChance: 1.5 });
    const config = { ...base, techniques: [t] };
    expect(rulesOf(config)).toContain('timing');
  });

  it('复制类剑诀没有单次出招上限', () => {
    const t = cloneTechnique({
      archetype: 'echo',
      loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: false, allowBackEdge: true },
    });
    const config = { ...base, techniques: [t] };
    expect(rulesOf(config)).toContain('unbounded-copy');
  });

  it('危险循环会被报为 error', () => {
    const a = cloneTechnique({
      id: 'loop-a',
      triggers: ['loop-b'],
      damageMult: 0,
      triggerEvent: 'onCast',
      loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: false, allowBackEdge: true },
    });
    const b = cloneTechnique({
      id: 'loop-b',
      triggers: ['loop-a'],
      damageMult: 0,
      triggerEvent: 'onCast',
      loopGuard: { cooldown: 0, maxPerCast: 0, consumesResource: false, allowBackEdge: true },
    });
    const result = validateConfig({ ...base, techniques: [a, b] });
    expect(result.issues.some((i) => i.rule === 'cycle-dangerous' && i.severity === 'error')).toBe(true);
    expect(result.errorCount).toBeGreaterThan(0);
  });

  it('进化链断裂导致不可到达', () => {
    const orphan = cloneTechnique({
      id: 'orphan-adv',
      rarity: 'advanced',
      evolvesFrom: [],
      evolvesTo: [],
    });
    // 让它带一个不存在的进化前置会被报 dangling；这里测试「有前置但前置不指向它」
    const src = cloneTechnique({ id: 'src-basic', evolvesTo: [] });
    orphan.evolvesFrom = ['src-basic'];
    const config = { ...base, techniques: [src, orphan] };
    const rules = rulesOf(config);
    expect(rules).toContain('evolve-asymmetric');
  });

  it('构筑装配了不存在的剑诀 / 槽位不匹配 / 冲突', () => {
    const b = JSON.parse(JSON.stringify(base.builds[0]));
    b.slots.light = ['no-such-technique'];
    expect(rulesOf({ ...base, builds: [b] })).toContain('build-dangling-technique');

    const b2 = JSON.parse(JSON.stringify(base.builds[0]));
    const onlyDash = base.techniques.find((t) => t.slots.length === 1 && t.slots[0] === 'dash');
    if (onlyDash) {
      b2.slots.light = [onlyDash.id];
      expect(rulesOf({ ...base, builds: [b2] })).toContain('build-slot-mismatch');
    }

    const conflicting = base.techniques.find((t) => t.conflictsWith.length > 0);
    if (conflicting) {
      const b3 = JSON.parse(JSON.stringify(base.builds[0]));
      const slot = conflicting.slots[0] ?? 'light';
      b3.slots[slot] = [conflicting.id, conflicting.conflictsWith[0]];
      expect(rulesOf({ ...base, builds: [b3] })).toContain('build-conflict');
    }
  });

  it('敌人参数越界', () => {
    const e = JSON.parse(JSON.stringify(base.enemies[0]));
    e.hp = 0;
    e.speed = -5;
    e.radius = 0;
    e.knockbackResist = 2;
    const rules = rulesOf({ ...base, enemies: [e] });
    expect(rules).toContain('enemy-hp');
    expect(rules).toContain('enemy-speed');
    expect(rules).toContain('enemy-radius');
    expect(rules).toContain('enemy-kbresist');
  });

  it('首领技能与阶段不足', () => {
    const boss = base.enemies.find((e) => e.tier === 'boss')!;
    const stripped = JSON.parse(JSON.stringify(boss));
    stripped.skills = stripped.skills.slice(0, 1);
    stripped.phases = stripped.phases.slice(0, 1);
    const rules = rulesOf({ ...base, enemies: [stripped] });
    expect(rules.some((r) => r.startsWith('boss'))).toBe(true);
  });

  it('时间轴引用不存在的敌人', () => {
    const tl = JSON.parse(JSON.stringify(base.timelines[0]));
    tl.segments[0].enemyId = 'no-such-enemy';
    const rules = rulesOf({ ...base, timelines: [tl] });
    expect(rules.some((r) => r.includes('enemy') || r.includes('wave'))).toBe(true);
  });

  it('时间轴片段时间区间颠倒', () => {
    const tl = JSON.parse(JSON.stringify(base.timelines[0]));
    tl.segments[0].startTime = 100;
    tl.segments[0].endTime = 50;
    const rules = rulesOf({ ...base, timelines: [tl] });
    expect(rules.length).toBeGreaterThan(0);
  });

  it('空配置不会抛异常', () => {
    expect(() =>
      validateConfig({
        schemaVersion: 1,
        configVersion: 1,
        updatedAt: 0,
        techniques: [],
        combos: [],
        builds: [],
        enemies: [],
        timelines: [],
      }),
    ).not.toThrow();
  });

  it('validateTechniques 可以单独使用', () => {
    const bag = new IssueBag();
    validateTechniques([cloneTechnique({ name: '' })], bag);
    expect(bag.issues.some((i) => i.rule === 'empty-name')).toBe(true);
  });
});

describe('异常检测', () => {
  const records = loadRealRecords();

  it('对真实数据不会抛异常，并给出数据说明', () => {
    const report = detectAnomalies(records);
    expect(typeof report.dataNote).toBe('string');
    expect(report.dataNote.length).toBeGreaterThan(0);
    expect(Array.isArray(report.missingFields)).toBe(true);
  });

  it('每条异常都必须写明样本量、条件、方法、偏差与复现条件', () => {
    const report = detectAnomalies(records);
    for (const a of report.anomalies) {
      expect(a.sampleSize, a.title).toBeGreaterThan(0);
      expect(a.conditions.length, a.title).toBeGreaterThan(0);
      expect(a.method.length, a.title).toBeGreaterThan(0);
      expect(a.bias.length, a.title).toBeGreaterThan(0);
      expect(a.reproduction.length, a.title).toBeGreaterThan(0);
      expect(a.missing.length, a.title).toBeGreaterThan(0);
      expect(['high', 'medium', 'low']).toContain(a.severity);
    }
  });

  it('真实数据里没有的字段会被列为缺失，而不是被编造', () => {
    const report = detectAnomalies(records);
    const text = report.missingFields.join(' ');
    // 现有 INK TRIAL 输出不含受伤、死亡时间、首次组合技时间、积压峰值
    expect(text).toMatch(/受伤|死亡|组合技|积压/);
  });

  it('夹具数据会被明确标记', () => {
    const fixtures = records.slice(0, 20).map((r) => ({ ...r, isFixture: true }));
    const report = detectAnomalies(fixtures);
    expect(report.hasFixture).toBe(true);
    expect(report.dataNote).toMatch(/测试|夹具/);
  });

  it('空记录不会抛异常', () => {
    expect(() => detectAnomalies([])).not.toThrow();
    expect(detectAnomalies([]).anomalies).toEqual([]);
  });

  it('异常 ID 唯一', () => {
    const report = detectAnomalies(records);
    const ids = report.anomalies.map((a) => a.id);
    expect(new Set(ids).size).toBe(ids.length);
  });

  it('无法清场的记录会被识别', () => {
    const failed = records.slice(0, 30).map((r) => ({ ...r, clear: 0 }));
    const report = detectAnomalies(failed);
    expect(report.anomalies.some((a) => a.kind === 'unclearable-pack' || a.kind === 'low-success-rate')).toBe(
      true,
    );
  });
});
