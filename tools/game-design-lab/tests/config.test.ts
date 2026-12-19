import { describe, expect, it } from 'vitest';
import { seedConfig } from '../src/data/seed';
import { diffConfigs } from '../src/store/useLab';
import { validateConfig } from '../src/lib/validation';
import type { LabConfig } from '../src/types/domain';

describe('配置导出 / 导入往返', () => {
  it('JSON 序列化后再解析，内容完全一致', () => {
    const original = seedConfig();
    const round = JSON.parse(JSON.stringify(original)) as LabConfig;
    expect(round).toEqual(original);
  });

  it('往返后的配置仍然通过校验', () => {
    const original = seedConfig();
    const round = JSON.parse(JSON.stringify(original)) as LabConfig;
    const before = validateConfig(original);
    const after = validateConfig(round);
    expect(after.errorCount).toBe(before.errorCount);
    expect(after.warningCount).toBe(before.warningCount);
    expect(after.issues.length).toBe(before.issues.length);
  });

  it('往返后再次导出的 JSON 文本完全相同（幂等）', () => {
    const a = JSON.stringify(seedConfig());
    const b = JSON.stringify(JSON.parse(a));
    expect(b).toBe(a);
  });

  it('恢复默认内容后与初始内容一致', () => {
    const edited = seedConfig();
    edited.techniques[0].name = '被改过';
    edited.techniques.pop();
    edited.builds.length = 0;

    const restored = seedConfig();
    expect(restored).toEqual(seedConfig());
    expect(restored.techniques.length).toBe(114);
    expect(restored.builds.length).toBe(12);
  });

  it('导出内容不包含任何运行期状态（撤销栈、导入批次等）', () => {
    const text = JSON.stringify(seedConfig());
    expect(text).not.toContain('undoStack');
    expect(text).not.toContain('redoStack');
    expect(text).not.toContain('editLog');
    expect(text).not.toContain('trials');
  });
});

describe('配置差异比较', () => {
  const base = seedConfig();

  it('相同配置没有差异', () => {
    const d = diffConfigs(base, seedConfig());
    expect(d.entries).toEqual([]);
    expect(d.added).toBe(0);
    expect(d.removed).toBe(0);
    expect(d.modified).toBe(0);
  });

  it('识别新增', () => {
    const next = seedConfig();
    const copy = JSON.parse(JSON.stringify(next.techniques[0]));
    copy.id = 'brand-new';
    copy.name = '新剑诀';
    next.techniques.push(copy);
    const d = diffConfigs(base, next);
    expect(d.added).toBe(1);
    expect(d.entries.some((e) => e.id === 'brand-new' && e.change === 'added')).toBe(true);
  });

  it('识别删除', () => {
    const next = seedConfig();
    const removed = next.techniques.pop()!;
    const d = diffConfigs(base, next);
    expect(d.removed).toBe(1);
    expect(d.entries.some((e) => e.id === removed.id && e.change === 'removed')).toBe(true);
  });

  it('识别修改并列出字段前后值', () => {
    const next = seedConfig();
    const t = next.techniques[0];
    const oldName = t.name;
    t.name = '改名后';
    t.damageMult = t.damageMult + 1;
    const d = diffConfigs(base, next);
    expect(d.modified).toBe(1);
    const entry = d.entries.find((e) => e.id === t.id)!;
    expect(entry.change).toBe('modified');
    const nameField = entry.fields.find((f) => f.field === 'name')!;
    expect(nameField.before).toBe(oldName);
    expect(nameField.after).toBe('改名后');
    expect(entry.fields.some((f) => f.field === 'damageMult')).toBe(true);
  });

  it('各类内容都能比较', () => {
    const next = seedConfig();
    next.combos[0].name = '组合技改名';
    next.builds[0].name = '构筑改名';
    next.enemies[0].name = '敌人改名';
    next.timelines[0].name = '时间轴改名';
    const d = diffConfigs(base, next);
    const kinds = new Set(d.entries.map((e) => e.kind));
    expect(kinds).toContain('combo');
    expect(kinds).toContain('build');
    expect(kinds).toContain('enemy');
    expect(kinds).toContain('timeline');
  });

  it('数组顺序变化不算修改（同 ID 内容一致）', () => {
    const next = seedConfig();
    next.techniques.reverse();
    const d = diffConfigs(base, next);
    expect(d.modified).toBe(0);
    expect(d.added).toBe(0);
    expect(d.removed).toBe(0);
  });
});
