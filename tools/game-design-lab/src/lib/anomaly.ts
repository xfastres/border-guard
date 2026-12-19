/**
 * 异常检测。
 *
 * 覆盖：
 * - 某种构筑异常强势
 * - 某个技能几乎没有贡献
 * - 自动操作收益接近主动操作
 * - 特定种子出现异常结果
 * - 部分敌群无法正常清场
 * - 敌人数量持续积压
 *
 * 每条结论都带样本数量、测试条件、数据缺失情况、统计方法和可能的偏差。
 */

import type { TrialRecord } from '../types/domain';
import { mean, modifiedZScores, quantile, stdDev } from './stats';

export type AnomalyKind =
  | 'dominant-build'
  | 'weak-skill'
  | 'auto-equals-active'
  | 'outlier-seed'
  | 'unclearable-pack'
  | 'backlog-growth'
  | 'low-success-rate'
  | 'high-variance';

export const ANOMALY_NAME: Record<AnomalyKind, string> = {
  'dominant-build': '构筑异常强势',
  'weak-skill': '技能几乎没有贡献',
  'auto-equals-active': '自动操作收益接近主动操作',
  'outlier-seed': '特定种子结果异常',
  'unclearable-pack': '敌群无法正常清场',
  'backlog-growth': '敌人数量持续积压',
  'low-success-rate': '成功率偏低',
  'high-variance': '结果波动过大',
};

export interface Anomaly {
  id: string;
  kind: AnomalyKind;
  severity: 'high' | 'medium' | 'low';
  title: string;
  detail: string;
  /** 样本数量。 */
  sampleSize: number;
  /** 测试条件。 */
  conditions: string;
  /** 数据缺失情况。 */
  missing: string;
  /** 统计方法。 */
  method: string;
  /** 可能的偏差。 */
  bias: string;
  /** 涉及的对象。 */
  subjects: string[];
  /** 复现条件。 */
  reproduction: string;
}

export interface AnomalyReport {
  anomalies: Anomaly[];
  /** 数据整体说明。 */
  dataNote: string;
  /** 缺失字段清单。 */
  missingFields: string[];
  /** 是否包含测试夹具数据。 */
  hasFixture: boolean;
}

let seq = 0;
function nextId() {
  return `anomaly-${++seq}`;
}

/** 执行异常检测。 */
export function detectAnomalies(records: readonly TrialRecord[]): AnomalyReport {
  seq = 0;
  const anomalies: Anomaly[] = [];
  const hasFixture = records.some((r) => r.isFixture);

  const missingFields: string[] = [];
  const hasTaken = records.some((r) => typeof r.extra.taken === 'number');
  const hasDeath = records.some((r) => typeof r.extra.deathTime === 'number');
  const hasCombo = records.some((r) => typeof r.extra.comboFirstTime === 'number');
  const hasBacklog = records.some((r) => typeof r.extra.backlogPeak === 'number');
  if (!hasTaken) missingFields.push('承伤（taken）');
  if (!hasDeath) missingFields.push('死亡时间（deathTime）');
  if (!hasCombo) missingFields.push('组合技首次触发时间（comboFirstTime）');
  if (!hasBacklog) missingFields.push('敌人积压峰值（backlogPeak）');

  if (records.length === 0) {
    return {
      anomalies: [],
      dataNote: '没有可分析的数据。',
      missingFields,
      hasFixture,
    };
  }

  const cleared = records.filter((r) => r.clear > 0);
  const conditionText = describeConditions(records);

  // 1. 构筑异常强势
  const byPreset = new Map<number, TrialRecord[]>();
  for (const r of records) {
    const list = byPreset.get(r.preset);
    if (list) list.push(r);
    else byPreset.set(r.preset, [r]);
  }
  const presetStats = Array.from(byPreset.entries())
    .map(([preset, list]) => {
      const vals = list.filter((r) => r.clear > 0).map((r) => r.clear);
      return {
        preset,
        name: list[0].presetName,
        n: list.length,
        clearedN: vals.length,
        mean: mean(vals),
        median: quantile(vals, 0.5),
        successRate: vals.length / list.length,
      };
    })
    .filter((s) => s.clearedN >= 3 && Number.isFinite(s.mean));

  if (presetStats.length >= 3) {
    const means = presetStats.map((s) => s.mean);
    const z = modifiedZScores(means);
    const med = quantile(means, 0.5);
    presetStats.forEach((s, i) => {
      // 明显快于中位数（清场时间更短）且超过 2.5 个修正标准差
      if (z[i] < -2.5 && s.mean < med * 0.85) {
        anomalies.push({
          id: nextId(),
          kind: 'dominant-build',
          severity: 'high',
          title: `构筑「${s.name}」清场明显快于其他预设`,
          detail: `平均清场 ${s.mean.toFixed(2)} 秒，全体中位数 ${med.toFixed(2)} 秒，修正 Z 分数 ${z[i].toFixed(2)}。`,
          sampleSize: s.clearedN,
          conditions: conditionText,
          missing: missingFields.length > 0 ? `缺少：${missingFields.join('、')}` : '无明显缺失',
          method: '按预设分组，对各组均值做修正 Z 分数（基于中位数与 MAD），阈值 −2.5 且均值低于中位数 15% 以上。',
          bias: '固定站桩、无敌、不升级的对照条件，不能代表真人操作下的强度。',
          subjects: [s.name],
          reproduction: `preset=${s.preset}，使用导入数据中的相同种子重新运行。`,
        });
      }
    });
  }

  // 2. 技能几乎没有贡献（普攻伤害占比过低或过高）
  const lightShares = records
    .filter((r) => r.damage > 0)
    .map((r) => r.lightDamage / r.damage)
    .filter((v) => Number.isFinite(v));
  if (lightShares.length >= 10) {
    const avgShare = mean(lightShares);
    if (avgShare < 0.25) {
      anomalies.push({
        id: nextId(),
        kind: 'weak-skill',
        severity: 'medium',
        title: '普攻伤害占比偏低',
        detail: `普攻（含剑影）平均只占总有效伤害的 ${(avgShare * 100).toFixed(1)}%。`,
        sampleSize: lightShares.length,
        conditions: conditionText,
        missing: 'INK TRIAL 只导出普攻伤害与重击 / 飞剑施放次数，没有各技能完整伤害拆分。',
        method: '对每条记录计算 lightDamage / damage，取算术平均。',
        bias: '重击与飞剑在日志里是施放次数而非伤害，无法直接换算成伤害占比。',
        subjects: ['普攻'],
        reproduction: '使用相同预设与种子重跑，比较 light 字段占比。',
      });
    }
    // 重击 / 飞剑施放次数为 0 的情况
    const zeroHeavy = records.filter((r) => r.heavyCasts === 0).length;
    const zeroFlying = records.filter((r) => r.flyingCasts === 0).length;
    if (zeroHeavy / records.length > 0.3) {
      anomalies.push({
        id: nextId(),
        kind: 'weak-skill',
        severity: 'low',
        title: '重击在多数记录中没有施放',
        detail: `${zeroHeavy} / ${records.length} 条记录的重击施放次数为 0。`,
        sampleSize: records.length,
        conditions: conditionText,
        missing: '日志没有重击伤害，只有施放次数。',
        method: '统计 heavyCasts = 0 的记录占比，阈值 30%。',
        bias: '策略 0 关闭自动协攻且不手动施放重击，零次是预期结果，不一定是设计问题。',
        subjects: ['重击'],
        reproduction: '按 mode 分组查看，确认零次是否集中在特定策略。',
      });
    }
    if (zeroFlying / records.length > 0.3) {
      anomalies.push({
        id: nextId(),
        kind: 'weak-skill',
        severity: 'low',
        title: '飞剑在多数记录中没有施放',
        detail: `${zeroFlying} / ${records.length} 条记录的飞剑施放次数为 0。`,
        sampleSize: records.length,
        conditions: conditionText,
        missing: '日志没有飞剑伤害，只有施放次数。',
        method: '统计 flyingCasts = 0 的记录占比，阈值 30%。',
        bias: '策略 0 关闭自动协攻且不手动施放飞剑，零次是预期结果。',
        subjects: ['飞剑'],
        reproduction: '按 mode 分组查看。',
      });
    }
  }

  // 3. 自动操作收益接近主动操作
  const mode1 = records.filter((r) => r.mode === 1 && r.clear > 0);
  const mode2 = records.filter((r) => r.mode === 2 && r.clear > 0);
  if (mode1.length >= 5 && mode2.length >= 5) {
    // 按 (seed, preset) 配对
    const key = (r: TrialRecord) => `${r.seed}|${r.preset}`;
    const map1 = new Map(mode1.map((r) => [key(r), r]));
    const diffs: number[] = [];
    const pairs: [TrialRecord, TrialRecord][] = [];
    for (const r2 of mode2) {
      const r1 = map1.get(key(r2));
      if (r1) {
        diffs.push(r1.clear - r2.clear);
        pairs.push([r1, r2]);
      }
    }
    if (diffs.length >= 5) {
      const avgDiff = mean(diffs);
      const avgClear = mean([...mode1, ...mode2].map((r) => r.clear));
      if (Math.abs(avgDiff) < avgClear * 0.03) {
        anomalies.push({
          id: nextId(),
          kind: 'auto-equals-active',
          severity: 'high',
          title: '自动协攻与脚本主动施放的清场时间几乎相同',
          detail: `配对 ${diffs.length} 组，平均差值 ${avgDiff.toFixed(3)} 秒，仅占平均清场时间 ${avgClear.toFixed(2)} 秒的 ${((Math.abs(avgDiff) / avgClear) * 100).toFixed(2)}%。`,
          sampleSize: diffs.length,
          conditions: conditionText,
          missing: '脚本主动施放不能代表真人选方向和出手时机的收益。',
          method: '按（种子, 预设）配对，计算 mode1 与 mode2 的清场时间差，取算术平均；阈值 3%。',
          bias: '两种策略都是无敌站桩、不移动、不闪避。真人操作的收益主要来自瞄准、走位和时机，这些都没有被测量。',
          subjects: ['自动协攻', '脚本主动施放'],
          reproduction: '在演武场用相同种子和预设分别跑策略 1 与策略 2。',
        });
      }
    }
  }

  // 4. 特定种子异常
  const bySeed = new Map<number, TrialRecord[]>();
  for (const r of cleared) {
    const list = bySeed.get(r.seed);
    if (list) list.push(r);
    else bySeed.set(r.seed, [r]);
  }
  const seedStats = Array.from(bySeed.entries()).map(([seed, list]) => ({
    seed,
    n: list.length,
    mean: mean(list.map((r) => r.clear)),
  }));
  if (seedStats.length >= 3) {
    const z = modifiedZScores(seedStats.map((s) => s.mean));
    seedStats.forEach((s, i) => {
      if (Math.abs(z[i]) > 3.5) {
        anomalies.push({
          id: nextId(),
          kind: 'outlier-seed',
          severity: 'medium',
          title: `种子 ${s.seed} 的结果异常`,
          detail: `该种子平均清场 ${s.mean.toFixed(2)} 秒，修正 Z 分数 ${z[i].toFixed(2)}。`,
          sampleSize: s.n,
          conditions: conditionText,
          missing: missingFields.length > 0 ? `缺少：${missingFields.join('、')}` : '无明显缺失',
          method: '按种子分组取均值，使用修正 Z 分数（基于中位数与 MAD），阈值 3.5。',
          bias: '样本量小时 MAD 可能为 0，此时退化为标准差，判定不稳定。',
          subjects: [`种子 ${s.seed}`],
          reproduction: `在演武场使用种子 ${s.seed}、相同预设与策略重跑。`,
        });
      }
    });
  }

  // 5. 敌群无法正常清场
  const byPack = new Map<string, TrialRecord[]>();
  for (const r of records) {
    const list = byPack.get(r.packLabel);
    if (list) list.push(r);
    else byPack.set(r.packLabel, [r]);
  }
  for (const [label, list] of byPack) {
    const failed = list.filter((r) => r.clear <= 0);
    if (failed.length > 0) {
      anomalies.push({
        id: nextId(),
        kind: 'unclearable-pack',
        severity: failed.length === list.length ? 'high' : 'medium',
        title: `敌群「${label}」存在未清场记录`,
        detail: `${failed.length} / ${list.length} 条记录未清场。`,
        sampleSize: list.length,
        conditions: conditionText,
        missing: '日志不记录未清场时的存活数与积压情况，无法判断是输出不足还是敌人不可达。',
        method: '统计 clear = 0 的记录数。',
        bias: '未清场可能是帧数上限（1200 帧）导致，不一定是敌群本身的问题。',
        subjects: [label],
        reproduction: `使用失败记录的种子与预设重跑：${failed
          .slice(0, 3)
          .map((r) => `seed=${r.seed} preset=${r.preset} mode=${r.mode}`)
          .join('；')}`,
      });
    }
  }

  // 6. 敌人数量持续积压
  const peaks = records.map((r) => r.extra.backlogPeak).filter((v): v is number => typeof v === 'number');
  if (peaks.length > 0) {
    const avgPeak = mean(peaks);
    const maxPeak = Math.max(...peaks);
    const high = records.filter((r) => typeof r.extra.backlogPeak === 'number' && (r.extra.backlogPeak as number) > avgPeak * 1.5);
    if (high.length > 0) {
      anomalies.push({
        id: nextId(),
        kind: 'backlog-growth',
        severity: 'medium',
        title: '存在敌人积压峰值明显偏高的记录',
        detail: `平均峰值 ${avgPeak.toFixed(1)}，最高 ${maxPeak}，${high.length} 条记录超过平均值 1.5 倍。`,
        sampleSize: peaks.length,
        conditions: conditionText,
        missing: '只有峰值，没有积压曲线，无法判断是持续积压还是瞬时峰值。',
        method: '比较每条记录的 backlogPeak 与平均值，阈值 1.5 倍。',
        bias: '峰值不能反映积压持续时间。',
        subjects: high.slice(0, 5).map((r) => `seed=${r.seed} preset=${r.preset}`),
        reproduction: '使用对应种子与预设重跑，观察存活曲线。',
      });
    }
  }

  // 7. 成功率偏低
  const overallSuccess = cleared.length / records.length;
  if (overallSuccess < 0.9) {
    anomalies.push({
      id: nextId(),
      kind: 'low-success-rate',
      severity: overallSuccess < 0.6 ? 'high' : 'medium',
      title: '整体成功率偏低',
      detail: `${cleared.length} / ${records.length} 条记录清场，成功率 ${(overallSuccess * 100).toFixed(1)}%。`,
      sampleSize: records.length,
      conditions: conditionText,
      missing: missingFields.length > 0 ? `缺少：${missingFields.join('、')}` : '无明显缺失',
      method: '清场（clear > 0）记录数 / 总记录数。',
      bias: '成功率受帧数上限、敌群规模和策略影响，跨批次比较时需确认条件一致。',
      subjects: ['全部记录'],
      reproduction: '按预设与策略分组查看失败集中在哪一类。',
    });
  }

  // 8. 结果波动过大
  if (cleared.length >= 10) {
    const vals = cleared.map((r) => r.clear);
    const m = mean(vals);
    const sd = stdDev(vals);
    const cv = m !== 0 ? sd / Math.abs(m) : NaN;
    if (Number.isFinite(cv) && cv > 0.25) {
      anomalies.push({
        id: nextId(),
        kind: 'high-variance',
        severity: 'medium',
        title: '清场时间波动过大',
        detail: `变异系数 ${cv.toFixed(3)}（标准差 ${sd.toFixed(2)} / 均值 ${m.toFixed(2)}）。`,
        sampleSize: cleared.length,
        conditions: conditionText,
        missing: '日志不记录中间过程，无法定位波动来源。',
        method: '变异系数 = 样本标准差 / 算术平均，阈值 0.25。',
        bias: '把不同预设与策略混在一起统计会人为放大波动，应分组查看。',
        subjects: ['全部清场记录'],
        reproduction: '按预设与策略分组后重新计算变异系数。',
      });
    }
  }

  const dataNote = hasFixture
    ? '当前数据包含测试夹具（fixture）。夹具不是真实游戏运行结果，不能用于设计结论。'
    : '当前数据来自导入的模拟日志。';

  return { anomalies, dataNote, missingFields, hasFixture };
}

function describeConditions(records: readonly TrialRecord[]): string {
  const seeds = Array.from(new Set(records.map((r) => r.seed))).sort((a, b) => a - b);
  const presets = Array.from(new Set(records.map((r) => r.preset))).sort((a, b) => a - b);
  const modes = Array.from(new Set(records.map((r) => r.mode))).sort((a, b) => a - b);
  const packs = Array.from(new Set(records.map((r) => r.packLabel)));
  const versions = Array.from(new Set(records.map((r) => r.dataVersion)));
  return [
    `种子 ${seeds.length} 个（${seeds.slice(0, 6).join(', ')}${seeds.length > 6 ? '…' : ''}）`,
    `预设 ${presets.join(', ')}`,
    `策略 ${modes.join(', ')}`,
    `敌群：${packs.join(' / ')}`,
    `数据版本：${versions.join(' / ')}`,
  ].join('；');
}
