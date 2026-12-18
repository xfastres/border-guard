import { readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';
import {
  buildRecord,
  guessFormat,
  parseAny,
  parseCsv,
  parseInkTrialLog,
  parseJson,
  splitCsv,
  toCsv,
} from '../src/lib/parsers';

const IMPORT_DIR = join(process.cwd(), 'data', 'imported');

function realLogs(): string[] {
  return readdirSync(IMPORT_DIR).filter((f) => f.endsWith('.log')).sort();
}

describe('真实 CI 日志导入（INK TRIAL）', () => {
  const files = realLogs();

  it('存在 4 份真实日志', () => {
    expect(files.length).toBe(4);
  });

  it('每份日志解析出 90 条记录且没有失败行', () => {
    for (const f of files) {
      const text = readFileSync(join(IMPORT_DIR, f), 'utf8');
      const result = parseInkTrialLog(text, f);
      expect(result.records.length, f).toBe(90);
      expect(result.failures, `${f} 存在解析失败行`).toEqual([]);
      expect(result.batch.format).toBe('ink-trial-log');
    }
  });

  it('真实数据不会被标记为测试夹具', () => {
    const f = files[0];
    const result = parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f);
    expect(result.records.every((r) => r.isFixture === false)).toBe(true);
  });

  it('从文件名识别出 commit SHA 作为数据版本', () => {
    for (const f of files) {
      const result = parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f);
      expect(result.batch.dataVersion).toMatch(/^[0-9a-f]{7,40}$/);
      expect(result.batch.dataVersion).not.toBe('unknown');
    }
  });

  it('四个数据版本互不相同（确实是四个不同 commit）', () => {
    const versions = new Set(
      files.map((f) => parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f).batch.dataVersion),
    );
    expect(versions.size).toBe(4);
  });

  it('heavy / flying 是施放次数，light 是伤害（不能当成技能伤害占比）', () => {
    const f = files[0];
    const result = parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f);
    const r = result.records[0];
    expect(r.lightDamage).toBeGreaterThan(0);
    // 施放次数是小整数，伤害是数千量级
    expect(r.heavyCasts).toBeLessThan(1000);
    expect(r.flyingCasts).toBeLessThan(1000);
    // 总伤害应不小于普攻伤害
    expect(r.damage).toBeGreaterThanOrEqual(r.lightDamage);
  });

  it('记录包含种子、预设、策略等必需字段', () => {
    const f = files[0];
    const result = parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f);
    for (const r of result.records) {
      expect(Number.isFinite(r.seed)).toBe(true);
      expect(r.preset).toBeGreaterThanOrEqual(1);
      expect(r.mode).toBeGreaterThanOrEqual(0);
      expect(r.kills).toBeGreaterThanOrEqual(0);
      expect(r.seconds).toBeGreaterThan(0);
    }
  });

  it('预设与策略编号能映射到真实名称', () => {
    const f = files[0];
    const result = parseInkTrialLog(readFileSync(join(IMPORT_DIR, f), 'utf8'), f);
    for (const r of result.records) {
      expect(r.presetName).not.toMatch(/^预设\d+$/);
      expect(r.modeName).not.toMatch(/^策略\d+$/);
    }
  });
});

describe('坏数据不会让应用崩溃', () => {
  it('完全没有 INK TRIAL 行的文件', () => {
    const result = parseInkTrialLog('这是一段无关的日志\n没有任何试验行\n', 'x.log');
    expect(result.records).toEqual([]);
    expect(result.failures).toEqual([]);
    expect(result.batch.warnings?.length ?? 0).toBeGreaterThan(0);
  });

  it('空文件', () => {
    expect(() => parseInkTrialLog('', 'empty.log')).not.toThrow();
    expect(parseInkTrialLog('', 'empty.log').records).toEqual([]);
  });

  it('缺少必需字段的行进入失败列表而不是抛异常', () => {
    // 故意缺少 clear（清场秒数）
    const text = 'INK TRIAL seed=1 preset=1 mode=0 kills=100 seconds=4.63\n';
    const result = parseInkTrialLog(text, 'x.log');
    expect(result.records.length).toBe(0);
    expect(result.failures.length).toBe(1);
    expect(result.failures[0].reason).toContain('缺少必需字段');
    expect(result.failures[0].reason).toContain('clear');
  });

  it('无法识别的片段产生警告但仍能解析其余字段', () => {
    const text = 'INK TRIAL seed=1 preset=1 mode=0 kills=100 seconds=4.63 clear=4.63 乱码片段 damage=100\n';
    const result = parseInkTrialLog(text, 'x.log');
    expect(result.records.length).toBe(1);
    expect(result.batch.warnings?.some((w) => w.includes('无法识别'))).toBe(true);
  });

  it('数值字段写成非数字时不会被静默当成 0', () => {
    const text = 'INK TRIAL seed=abc preset=1 mode=0 kills=100 seconds=4.63 clear=4.63\n';
    const result = parseInkTrialLog(text, 'x.log');
    expect(result.records.length).toBe(0);
    expect(result.failures.length).toBe(1);
  });

  it('未知字段原样保留在 extra 里', () => {
    const text =
      'INK TRIAL seed=1 preset=1 mode=0 kills=100 seconds=4.63 clear=4.63 brandNewField=42 anotherFlag=yes\n';
    const result = parseInkTrialLog(text, 'x.log');
    expect(result.records.length).toBe(1);
    expect(result.records[0].extra.brandNewField).toBe('42');
    expect(result.records[0].extra.anotherFlag).toBe('yes');
  });

  it('带 Actions 前缀（job/step/timestamp）的行也能解析', () => {
    const text =
      'smoke\tBuild\t2026-12-18T03:06:42.4051886Z INK TRIAL seed=20261217 ticks=312 preset=1 mode=0 kills=100 seconds=4.63 clear=4.63 damage=5820 light=5820 heavy=0 flying=0\n';
    const result = parseInkTrialLog(text, 'x.log');
    expect(result.records.length).toBe(1);
    expect(result.records[0].seed).toBe(20261217);
    expect(result.records[0].ticks).toBe(312);
  });

  it('损坏的 JSON / JSONL 只会产生失败行', () => {
    const jsonl = '{"seed":1,"preset":1,"mode":0,"kills":1,"seconds":1,"clear":1}\n{坏的\n';
    const result = parseJson(jsonl, 'x.jsonl', { jsonl: true });
    expect(result.records.length).toBe(1);
    expect(result.failures.length).toBe(1);
  });

  it('完全非法的 JSON 不会抛异常', () => {
    expect(() => parseJson('这不是 JSON', 'x.json')).not.toThrow();
    expect(parseJson('这不是 JSON', 'x.json').records).toEqual([]);
  });

  it('CSV 表头缺失时给出警告', () => {
    const result = parseCsv('', 'x.csv');
    expect(result.records).toEqual([]);
    expect(result.batch.warnings?.length ?? 0).toBeGreaterThan(0);
  });
});

describe('CSV 解析与导出往返', () => {
  const csv = [
    'seed,preset,mode,kills,seconds,clear,damage,light,heavy,flying',
    '20261217,1,0,100,4.63,4.63,5820,5820,0,0',
    '20261217,1,1,100,3.87,3.87,5820,4273,1,2',
  ].join('\n');

  it('能解析标准 CSV', () => {
    const result = parseCsv(csv, 'a1b2c3d4.csv');
    expect(result.records.length).toBe(2);
    expect(result.records[0].seed).toBe(20261217);
    expect(result.records[1].mode).toBe(1);
    expect(result.records[1].heavyCasts).toBe(1);
  });

  it('导出后再导入，数值保持一致', () => {
    const first = parseCsv(csv, 'a1b2c3d4.csv');
    const exported = toCsv(first.records);
    const second = parseCsv(exported, 'a1b2c3d4.csv');
    expect(second.records.length).toBe(first.records.length);
    for (let i = 0; i < first.records.length; i++) {
      const a = first.records[i];
      const b = second.records[i];
      expect(b.seed).toBe(a.seed);
      expect(b.preset).toBe(a.preset);
      expect(b.mode).toBe(a.mode);
      expect(b.kills).toBe(a.kills);
      expect(b.seconds).toBe(a.seconds);
      expect(b.clear).toBe(a.clear);
      expect(b.damage).toBe(a.damage);
      expect(b.lightDamage).toBe(a.lightDamage);
      expect(b.heavyCasts).toBe(a.heavyCasts);
      expect(b.flyingCasts).toBe(a.flyingCasts);
    }
  });

  it('splitCsv 支持引号与逗号', () => {
    const rows = splitCsv('a,b\n"含,逗号","含""引号"""\n');
    expect(rows[0]).toEqual(['a', 'b']);
    expect(rows[1][0]).toBe('含,逗号');
    expect(rows[1][1]).toBe('含"引号"');
  });

  it('字段映射可以把源字段名映射到标准字段', () => {
    const mapped = buildRecord(
      {
        values: { rnd: 7, build: 2, strategy: 1, killCount: 100, sec: 5.5, clearSec: 5.5 },
        line: 1,
        text: '',
      },
      { source: 'x', dataVersion: 'v', gameVersion: 'v', isFixture: true },
      { rnd: 'seed', build: 'preset', strategy: 'mode', killCount: 'kills', sec: 'seconds', clearSec: 'clear' },
    );
    expect(mapped.record).not.toBeNull();
    expect(mapped.record!.seed).toBe(7);
    expect(mapped.record!.preset).toBe(2);
    expect(mapped.record!.kills).toBe(100);
  });

  it('测试夹具标记会被保留', () => {
    const result = parseCsv(csv, 'fixture.csv', { isFixture: true });
    expect(result.records.every((r) => r.isFixture)).toBe(true);
    expect(result.batch.isFixture).toBe(true);
  });
});

describe('格式识别', () => {
  it('按扩展名与内容识别', () => {
    expect(guessFormat('a.csv', 'seed,preset')).toBe('csv');
    expect(guessFormat('a.json', '[]')).toBe('json');
    expect(guessFormat('a.jsonl', '{}')).toBe('jsonl');
    expect(guessFormat('a.log', 'INK TRIAL seed=1')).toBe('ink-trial-log');
    expect(guessFormat('a.txt', '{"a":1}\n{"a":2}')).toBe('jsonl');
    expect(guessFormat('a.txt', '[{"a":1}]')).toBe('json');
  });

  it('parseAny 会按识别结果分发', () => {
    const csv = 'seed,preset,mode,kills,seconds,clear\n1,1,0,10,1.5,1.5\n';
    const result = parseAny(csv, 'a.csv');
    expect(result.records.length).toBe(1);
    expect(result.batch.format).toBe('csv');
  });
});
