import { describe, expect, it } from 'vitest';
import { seedConfig, seedReport, QUOTA } from '../src/data/seed';
import { validateConfig } from '../src/lib/validation';
import { analyzeTriggerGraph } from '../src/lib/triggerGraph';

describe('初始候选内容（seed）', () => {
  const report = seedReport();

  it('满足全部内容配额', () => {
    expect(report.quotaGaps, `配额缺口：${report.quotaGaps.join('；')}`).toEqual([]);
    expect(report.quotaMet).toBe(true);
  });

  it('各门派基础 / 进阶剑诀数量正确', () => {
    for (const school of ['returnEdge', 'thunder', 'lantern'] as const) {
      expect(report.counts.basic[school]).toBe(QUOTA.basicPerSchool);
      expect(report.counts.advanced[school]).toBe(QUOTA.advancedPerSchool);
    }
  });

  it('双派 18 张、三派 6 张、构筑 12 套', () => {
    expect(report.counts.dual).toBe(18);
    expect(report.counts.triple).toBe(6);
    expect(report.counts.builds).toBe(12);
  });

  it('敌人 12 普通 / 6 精英 / 3 首领', () => {
    expect(report.counts.normal).toBe(12);
    expect(report.counts.elite).toBe(6);
    expect(report.counts.boss).toBe(3);
  });

  it('三条候选时间轴', () => {
    expect(report.counts.timelines).toBe(3);
  });

  it('没有悬空引用', () => {
    expect(report.issues, JSON.stringify(report.issues, null, 2)).toEqual([]);
  });

  it('每次调用返回独立副本（修改不污染模块常量）', () => {
    const a = seedConfig();
    const b = seedConfig();
    expect(a).not.toBe(b);
    expect(a.techniques).not.toBe(b.techniques);
    a.techniques[0].name = '被改坏了';
    a.techniques.pop();
    const c = seedConfig();
    expect(c.techniques.length).toBe(b.techniques.length);
    expect(c.techniques[0].name).toBe(b.techniques[0].name);
  });

  it('剑诀 ID 全局唯一', () => {
    const config = seedConfig();
    const ids = config.techniques.map((t) => t.id);
    expect(new Set(ids).size).toBe(ids.length);
  });

  it('进化引用双向一致', () => {
    const config = seedConfig();
    const byId = new Map(config.techniques.map((t) => [t.id, t]));
    for (const t of config.techniques) {
      for (const target of t.evolvesTo) {
        expect(byId.get(target)?.evolvesFrom, `${t.id} → ${target}`).toContain(t.id);
      }
      for (const src of t.evolvesFrom) {
        expect(byId.get(src)?.evolvesTo, `${src} → ${t.id}`).toContain(t.id);
      }
    }
  });

  it('进阶剑诀都能从基础剑诀到达', () => {
    const config = seedConfig();
    const advanced = config.techniques.filter((t) => t.rarity === 'advanced');
    expect(advanced.length).toBe(30);
    for (const t of advanced) {
      expect(t.evolvesFrom.length, `${t.id} 没有进化前置`).toBeGreaterThan(0);
    }
  });

  it('没有进化去向的基础剑诀会被校验标记为已知内容缺口', () => {
    const config = seedConfig();
    const terminal = config.techniques.filter((t) => t.rarity === 'basic' && t.evolvesTo.length === 0);
    const flagged = validateConfig(config).issues.filter((i) => i.rule === 'no-evolution-path');
    // 校验必须如实反映缺口数量，不能静默吞掉。
    expect(flagged.length).toBe(terminal.length);
    // 当前候选池的实际情况：60 张基础剑诀中有 19 张是成长链末端。
    // 这是一个待 Owner 决定的内容缺口（补进阶剑诀，还是接受为终点型），不是缺陷。
    expect(terminal.length).toBeLessThanOrEqual(20);
  });

  it('冲突引用双向存在且不指向自己', () => {
    const config = seedConfig();
    const byId = new Map(config.techniques.map((t) => [t.id, t]));
    for (const t of config.techniques) {
      for (const c of t.conflictsWith) {
        expect(c).not.toBe(t.id);
        expect(byId.has(c), `${t.id} 的冲突对象 ${c} 不存在`).toBe(true);
      }
    }
  });

  it('所有剑诀都是候选状态，没有伪装成已实现', () => {
    const config = seedConfig();
    const notCandidate = config.techniques.filter((t) => t.status !== 'candidate');
    expect(notCandidate.map((t) => `${t.id}:${t.status}`)).toEqual([]);
  });

  it('所有剑诀都回答了六个设计问题', () => {
    const config = seedConfig();
    const missing: string[] = [];
    for (const t of config.techniques) {
      const a = t.answers;
      const empty = Object.entries(a)
        .filter(([, v]) => !v || v.trim().length === 0)
        .map(([k]) => k);
      if (empty.length > 0) missing.push(`${t.id}: ${empty.join(',')}`);
    }
    expect(missing).toEqual([]);
  });
});

describe('初始候选内容通过配置校验', () => {
  const config = seedConfig();
  const result = validateConfig(config);

  it('没有 error 级问题', () => {
    const errors = result.issues.filter((i) => i.severity === 'error');
    expect(errors.map((e) => `${e.rule} @ ${e.targetId}: ${e.message}`)).toEqual([]);
  });

  it('危险 / 受限循环的枚举没有被截断', () => {
    const analysis = analyzeTriggerGraph(config.techniques, config.combos);
    expect(analysis.cycleStats.safetyTruncated).toBe(false);
  });

  it('合法循环不会淹没校验面板', () => {
    const safeInfos = result.issues.filter((i) => i.rule === 'cycle-safe');
    expect(safeInfos.length).toBeLessThanOrEqual(60);
  });
});
