import React, { useState } from 'react';
import {
  BASELINE_BRANCH,
  BASELINE_COMMIT,
  BASELINE_DATE,
  ENEMY_BASELINE,
  FORMATION_BASELINE,
  HERO_BASELINE,
  HORDE_BASELINE,
  INK_TRIAL_FIELDS,
  INK_TRIAL_SOURCE,
  LIGHT_COMBO,
  MODE_BASELINE,
  NOT_IMPLEMENTED,
  PRESET_BASELINE,
  SCHOOL_SLOT_EFFECTS,
  SLOT_BASELINE,
  BALANCE_CSV_COLUMNS,
  BALANCE_ENDS,
  BALANCE_FILES,
  BALANCE_SCHEMA_SOURCE,
  BALANCE_SCHEMA_VERSION,
  BALANCE_SOURCE,
  BALANCE_STRATEGIES,
  BALANCE_UNITS,
  CLOCK_BASELINE,
  LAB_PACK_BASELINE,
  METER_FORMATION_BASELINE,
} from '../data/gameBaseline';
import { SCHOOL_NAME, SLOT_NAME } from '../types/domain';
import { Callout, Disclosure, KV, Panel, SchoolTag, Tag } from '../components/ui';

type Tab = 'slots' | 'schools' | 'formations' | 'enemies' | 'hero' | 'horde' | 'trial' | 'balance';

export function BaselineModule() {
  const [tab, setTab] = useState<Tab>('slots');

  const tabs: { key: Tab; label: string }[] = [
    { key: 'slots', label: '动作槽' },
    { key: 'schools', label: '门派效果' },
    { key: 'formations', label: '组合技' },
    { key: 'enemies', label: '敌人' },
    { key: 'hero', label: '主角' },
    { key: 'horde', label: '怪潮导演' },
    { key: 'trial', label: 'INK TRIAL 日志' },
    { key: 'balance', label: '批量平衡输出' },
  ];

  return (
    <div>
      <div className="page-head">
        <div>
          <h1>已实现基线</h1>
          <p className="desc">
            当前游戏（<span className="mono">lingguan-ink/</span>）的真实数值与机制。
            分支 <span className="mono">{BASELINE_BRANCH}</span>，提交{' '}
            <span className="mono">{BASELINE_COMMIT}</span>，提取日期 {BASELINE_DATE}。
            本页是只读参考，工作台不会写入游戏工程。
          </p>
        </div>
        <div className="actions">
          {tabs.map((t) => (
            <button key={t.key} className={tab === t.key ? 'active' : ''} onClick={() => setTab(t.key)}>
              {t.label}
            </button>
          ))}
        </div>
      </div>

      <Callout kind="info">
        每个数值都标注了来源文件与行号。候选设计在「剑谱与技能」「敌人设计」等模块中编辑，
        <strong>不会</strong>覆盖这里的已实现事实。
      </Callout>

      {tab === 'slots' && (
        <>
          <Panel title="动作槽实现状态">
            <table className="data">
              <thead>
                <tr>
                  <th style={{ width: 70 }}>槽位</th>
                  <th style={{ width: 70 }}>按键</th>
                  <th style={{ width: 80 }}>状态</th>
                  <th style={{ width: 80 }} className="num">
                    冷却(秒)
                  </th>
                  <th style={{ width: 70 }} className="num">
                    可叠派数
                  </th>
                  <th>说明</th>
                  <th style={{ width: 150 }}>来源</th>
                </tr>
              </thead>
              <tbody>
                {SLOT_BASELINE.map((s) => (
                  <tr key={s.slot}>
                    <td>{SLOT_NAME[s.slot]}</td>
                    <td className="mono">{s.keyHint}</td>
                    <td>
                      {s.implemented ? <span className="tag ok">已实现</span> : <span className="tag future">未实现为槽位</span>}
                    </td>
                    <td className="num">{s.cooldown > 0 ? s.cooldown.toFixed(2) : '—'}</td>
                    <td className="num">{s.maxSchools > 0 ? s.maxSchools : '—'}</td>
                    <td>{s.note}</td>
                    <td className="id">
                      {s.source.file}:{s.source.lines}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </Panel>

          <Panel title="普攻四段数值">
            <table className="data">
              <thead>
                <tr>
                  <th>段位</th>
                  <th className="num">冷却(秒)</th>
                  <th className="num">动画(秒)</th>
                  <th className="num">半径</th>
                  <th className="num">弧度(度)</th>
                  <th className="num">伤害</th>
                  <th className="num">击退</th>
                </tr>
              </thead>
              <tbody>
                {LIGHT_COMBO.map((c) => (
                  <tr key={c.step}>
                    <td>第 {c.step} 斩{c.step === 4 ? '（终结）' : ''}</td>
                    <td className="num">{c.cooldown.toFixed(2)}</td>
                    <td className="num">{c.anim.toFixed(2)}</td>
                    <td className="num">{c.radius}</td>
                    <td className="num">{c.arcDeg}</td>
                    <td className="num">{c.damage}</td>
                    <td className="num">{c.knockback}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="muted" style={{ marginTop: 8 }}>
              四段合计 0.99 秒，平均间隔 0.2475 秒，平均伤害 34.5。连段重置时间 0.92 秒。
              来源：CombatSimulation.cs:460-480。
            </div>
          </Panel>
        </>
      )}

      {tab === 'schools' && (
        <Panel title="门派在各槽位上的已实现效果">
          <table className="data">
            <thead>
              <tr>
                <th style={{ width: 60 }}>槽位</th>
                <th style={{ width: 70 }}>门派</th>
                <th>效果</th>
                <th style={{ width: 260 }}>关键数值</th>
                <th style={{ width: 80 }}>可传导</th>
                <th style={{ width: 150 }}>来源</th>
              </tr>
            </thead>
            <tbody>
              {SCHOOL_SLOT_EFFECTS.map((e, i) => (
                <tr key={i}>
                  <td>{SLOT_NAME[e.slot]}</td>
                  <td>
                    <SchoolTag school={e.school} />
                  </td>
                  <td>
                    {e.summary}
                    {e.source.note && <div className="dim">{e.source.note}</div>}
                  </td>
                  <td>
                    <div className="tag-list">
                      {Object.entries(e.numbers).map(([k, v]) => (
                        <span className="tag" key={k}>
                          {k} {v}
                        </span>
                      ))}
                    </div>
                  </td>
                  <td>{e.canTriggerChain ? <span className="tag warn">会</span> : <span className="tag">不会</span>}</td>
                  <td className="id">
                    {e.source.file}:{e.source.lines}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="muted" style={{ marginTop: 8 }}>
            「可传导」表示该效果命中后是否会触发鸣雷的链式传导。当前实现中，
            普攻剑影与火莲溅射都显式关闭了传导，这是防止无限连锁的关键约束。
          </div>
        </Panel>
      )}

      {tab === 'formations' && (
        <Panel title="已实现的三种组合技">
          <table className="data">
            <thead>
              <tr>
                <th style={{ width: 110 }}>名称</th>
                <th style={{ width: 130 }}>门派</th>
                <th>空间形态</th>
                <th className="num">半径</th>
                <th className="num">伤害</th>
                <th className="num">脉冲</th>
                <th className="num">间隔</th>
                <th className="num">总时长</th>
                <th className="num">冷却</th>
                <th style={{ width: 70 }}>递归</th>
              </tr>
            </thead>
            <tbody>
              {FORMATION_BASELINE.map((f) => (
                <tr key={f.key}>
                  <td>{f.name}</td>
                  <td>
                    <span className="tag-list">
                      {f.schools.map((s) => (
                        <SchoolTag key={s} school={s} />
                      ))}
                    </span>
                  </td>
                  <td>{f.shape}</td>
                  <td className="num">{f.radius}</td>
                  <td className="num">{f.damage}</td>
                  <td className="num">{f.pulses}</td>
                  <td className="num">{f.pulseInterval}</td>
                  <td className="num">{f.totalDuration}</td>
                  <td className="num">{f.cooldown}</td>
                  <td>{f.recursive ? <span className="tag err">允许</span> : <span className="tag ok">禁止</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="muted" style={{ marginTop: 8 }}>
            入口固定在飞剑槽两派叠装，第四斩附近有敌人且组合技就绪时发动。
            组合技的伤害、击杀和后续连锁不能递归发动下一式。
            来源：InkTechniques.cs:22-58、CombatSimulation.cs:295-316。
          </div>
        </Panel>
      )}

      {tab === 'enemies' && (
        <Panel title="已实现的四种敌人">
          <table className="data">
            <thead>
              <tr>
                <th style={{ width: 110 }}>名称</th>
                <th style={{ width: 60 }}>层级</th>
                <th className="num">生命</th>
                <th className="num">速度</th>
                <th className="num">半径</th>
                <th className="num">击退抗性</th>
                <th className="num">硬直(秒)</th>
                <th className="num">经验球</th>
                <th className="num">剑意</th>
                <th>攻击</th>
              </tr>
            </thead>
            <tbody>
              {ENEMY_BASELINE.map((e) => (
                <tr key={e.kind}>
                  <td>{e.name}</td>
                  <td>
                    <Tag kind={e.tier === 'normal' ? '' : e.tier === 'elite' ? 'warn' : 'err'}>
                      {e.tier === 'normal' ? '普通' : e.tier === 'elite' ? '精英' : '首领'}
                    </Tag>
                  </td>
                  <td className="num">{e.hp}</td>
                  <td className="num">
                    {e.speed}
                    {e.speedNote && <div className="dim">{e.speedNote}</div>}
                  </td>
                  <td className="num">{e.radius}</td>
                  <td className="num">{e.knockbackResist}</td>
                  <td className="num">{e.staggerSeconds}</td>
                  <td className="num">
                    {e.xpOrbs} × {e.xpValue}
                  </td>
                  <td className="num">{e.intentGain}</td>
                  <td>
                    {e.attackSummary}
                    <div className="tag-list" style={{ marginTop: 4 }}>
                      {Object.entries(e.attackNumbers).map(([k, v]) => (
                        <span className="tag" key={k}>
                          {k} {v}
                        </span>
                      ))}
                    </div>
                    <div className="id" style={{ marginTop: 3 }}>
                      {e.source.file}:{e.source.lines}
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </Panel>
      )}

      {tab === 'hero' && (
        <Panel title="主角基线">
          <KV
            items={[
              ['最大生命', HERO_BASELINE.maxHp],
              ['移动速度', `${HERO_BASELINE.moveSpeed}（出招中 ${HERO_BASELINE.moveSpeedWhileSwinging}）`],
              ['闪避速度', HERO_BASELINE.dashSpeed],
              ['暴击率', `${(HERO_BASELINE.critChance * 100).toFixed(0)}%`],
              ['暴击倍率', HERO_BASELINE.critMultiplier],
              ['受击无敌', `${HERO_BASELINE.hurtInvuln} 秒`],
              ['初始剑意', `${HERO_BASELINE.intentStart} / ${HERO_BASELINE.intentMax}`],
              ['命中获得剑意', `${HERO_BASELINE.intentPerHit}（首领 ${HERO_BASELINE.intentPerHitBoss}）`],
              ['升级经验', `${HERO_BASELINE.xpToNextBase} × ${HERO_BASELINE.xpToNextGrowth} + ${HERO_BASELINE.xpToNextFlat}`],
              ['经验吸附半径', HERO_BASELINE.xpMagnetRadius],
              ['经验拾取半径', HERO_BASELINE.xpPickupRadius],
              ['超时自动吸附', `${HERO_BASELINE.xpAutoMagnetAfter} 秒`],
              ['触发首领所需击杀', HERO_BASELINE.killsToBoss],
              ['固定模拟帧率', `${HERO_BASELINE.fixedHz} Hz（每帧最多 ${HERO_BASELINE.maxStepsPerFrame} 步）`],
              [
                '来源',
                <span className="id" key="src">
                  {HERO_BASELINE.source.file}:{HERO_BASELINE.source.lines}
                </span>,
              ],
            ]}
          />
        </Panel>
      )}

      {tab === 'horde' && (
        <Panel title="已实现的怪潮导演">
          <p className="muted" style={{ marginTop: 0 }}>{HORDE_BASELINE.summary}</p>
          <KV
            items={[
              ['同屏上限（高峰）', HORDE_BASELINE.capHigh],
              ['同屏上限（低谷）', HORDE_BASELINE.capLow],
              ['同屏上限（首领战）', HORDE_BASELINE.capBoss],
              ['30 秒后额外上限', `+${HORDE_BASELINE.capBonusAfter30s}`],
              ['高峰阈值', `sin(相位 × ${HORDE_BASELINE.surgePeriod}) > ${HORDE_BASELINE.surgeThreshold}`],
              ['低谷阈值', `sin(相位 × ${HORDE_BASELINE.surgePeriod}) < ${HORDE_BASELINE.surgeDropThreshold}`],
              ['刷怪包（常规 / 高峰 / 首领）', `${HORDE_BASELINE.packNormal} / ${HORDE_BASELINE.packSurge} / ${HORDE_BASELINE.packBoss}`],
              ['刷怪间隔（常规 / 高峰 / 首领）', `${HORDE_BASELINE.intervalNormal} / ${HORDE_BASELINE.intervalSurge} / ${HORDE_BASELINE.intervalBoss} 秒`],
              ['妖卒出现时间', `${HORDE_BASELINE.chargerAfter} 秒后`],
              ['魔傀出现时间', `${HORDE_BASELINE.bruteAfter} 秒后，最多 ${HORDE_BASELINE.maxBrutes} 只`],
              ['出生距离', `${HORDE_BASELINE.spawnMinDist} ~ ${HORDE_BASELINE.spawnMaxDist}`],
              ['开局敌群', `${HORDE_BASELINE.startPack} 只`],
              [
                '来源',
                <span className="id" key="src">
                  {HORDE_BASELINE.source.file}:{HORDE_BASELINE.source.lines}
                </span>,
              ],
            ]}
          />
          <Callout kind="warn">
            当前怪潮导演是固定正弦波，没有时间轴配置。工作台里的怪潮时间轴是<strong>候选设计</strong>，
            接入前需要先扩展游戏。
          </Callout>
        </Panel>
      )}

      {tab === 'trial' && (
        <>
          <Panel title="INK TRIAL 日志字段">
            <table className="data">
              <thead>
                <tr>
                  <th style={{ width: 110 }}>字段</th>
                  <th style={{ width: 70 }}>类型</th>
                  <th>说明</th>
                </tr>
              </thead>
              <tbody>
                {INK_TRIAL_FIELDS.map((f) => (
                  <tr key={f.key}>
                    <td className="mono">{f.key}</td>
                    <td>{f.type}</td>
                    <td>{f.note}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="muted" style={{ marginTop: 8 }}>
              来源：<span className="id">{INK_TRIAL_SOURCE.file}:{INK_TRIAL_SOURCE.lines}</span>
              。注意 <span className="mono">heavy</span> 和 <span className="mono">flying</span>{' '}
              是<strong>施放次数</strong>，不是伤害；只有 <span className="mono">light</span> 是伤害值。
            </div>
          </Panel>

          <Panel title="预设与操作策略编号">
            <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
              <div>
                <div className="section-title" style={{ marginTop: 0 }}>预设（preset）</div>
                <table className="data">
                  <thead>
                    <tr>
                      <th className="num" style={{ width: 50 }}>编号</th>
                      <th>名称</th>
                      <th>门派</th>
                    </tr>
                  </thead>
                  <tbody>
                    {PRESET_BASELINE.map((p) => (
                      <tr key={p.preset}>
                        <td className="num">{p.preset}</td>
                        <td>{p.name}</td>
                        <td>
                          <span className="tag-list">
                            {p.schools.map((s) => (
                              <SchoolTag key={s} school={s} />
                            ))}
                          </span>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
              <div>
                <div className="section-title" style={{ marginTop: 0 }}>操作策略（mode）</div>
                <table className="data">
                  <thead>
                    <tr>
                      <th className="num" style={{ width: 50 }}>编号</th>
                      <th>名称</th>
                      <th>条件</th>
                    </tr>
                  </thead>
                  <tbody>
                    {MODE_BASELINE.map((m) => (
                      <tr key={m.mode}>
                        <td className="num">{m.mode}</td>
                        <td>{m.name}</td>
                        <td className="muted">{m.detail}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
            <Callout kind="warn">
              三种策略都是<strong>无敌站桩</strong>、固定 100 敌、不升级、不闪避、不开绝技。
              脚本主动施放不能代表真人选方向和出手时机的收益。
            </Callout>
          </Panel>
        </>
      )}

      {tab === 'balance' && (
        <>
          <Callout kind="info">
            <strong>这是 INK TRIAL 之外的第二套真实数据出口。</strong>
            批量平衡输出（schema {BALANCE_SCHEMA_VERSION}）由 InkBench 写出，字段比 INK TRIAL 多得多，
            包含承伤、空放率、冷却闲置、首次组合技时间等 INK TRIAL 里没有的指标。
            「战斗数据分析」页可以直接导入 balance.csv 与 balance-example.json。
          </Callout>

          <Panel title={`balance.csv 列（${BALANCE_CSV_COLUMNS.length} 列）`}>
            <div className="row wrap" style={{ gap: 4 }}>
              {BALANCE_CSV_COLUMNS.map((c) => (
                <span key={c} className="tag mono">
                  {c}
                </span>
              ))}
            </div>
            <div className="muted" style={{ marginTop: 8 }}>
              来源：<span className="id">{BALANCE_SOURCE.file}:{BALANCE_SOURCE.lines}</span>
              。语义见 <span className="id">{BALANCE_SCHEMA_SOURCE.file}</span>。
            </div>
          </Panel>

          <Panel title="单位与空值语义">
            <table className="data">
              <thead>
                <tr>
                  <th style={{ width: 170 }}>字段</th>
                  <th>说明</th>
                </tr>
              </thead>
              <tbody>
                {Object.entries(BALANCE_UNITS).map(([k, v]) => (
                  <tr key={k}>
                    <td className="mono">{k}</td>
                    <td>{v}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <Callout kind="warn">
              <strong>空值不是 0。</strong>
              schema 2 用空单元格（JSON 中为 null）表示「没有发生」：技能从未施放时 whiff 为空，
              施放且全中才是 0。工作台导入时保留这一区别，不会把空值填成 0。
            </Callout>
          </Panel>

          <div style={{ display: 'grid', gridTemplateColumns: '1fr 1fr', gap: 16 }}>
            <Panel title="结局（end）">
              <table className="data">
                <tbody>
                  {Object.entries(BALANCE_ENDS).map(([k, v]) => (
                    <tr key={k}>
                      <td className="mono" style={{ width: 90 }}>{k}</td>
                      <td>{v}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Panel>

            <Panel title="操作策略（strategy）">
              <table className="data">
                <tbody>
                  {Object.entries(BALANCE_STRATEGIES).map(([k, v]) => (
                    <tr key={k}>
                      <td className="mono" style={{ width: 90 }}>{k}</td>
                      <td>{v}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </Panel>
          </div>

          <Panel title="输出文件">
            <table className="data">
              <thead>
                <tr>
                  <th style={{ width: 210 }}>文件</th>
                  <th>说明</th>
                </tr>
              </thead>
              <tbody>
                {Object.entries(BALANCE_FILES).map(([k, v]) => (
                  <tr key={k}>
                    <td className="mono">{k}</td>
                    <td>{v}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="muted" style={{ marginTop: 8 }}>
              汇总文件（balance-summary.json / anomalies.json / run-manifest.json）不是逐行战斗数据，
              导入时会被识别并拒绝，不会被当成记录。
            </div>
          </Panel>

          <Panel title="组合技计时（BattleMeter 新增）">
            <table className="data">
              <tbody>
                {Object.entries(METER_FORMATION_BASELINE.fields).map(([k, v]) => (
                  <tr key={k}>
                    <td className="mono" style={{ width: 150 }}>{k}</td>
                    <td>{v}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="muted" style={{ marginTop: 8 }}>
              {METER_FORMATION_BASELINE.note} 来源：
              <span className="id">
                {METER_FORMATION_BASELINE.source.file}:{METER_FORMATION_BASELINE.source.lines}
              </span>
              。
            </div>
          </Panel>

          <Panel title="模拟时钟与输入边沿">
            <KV
              items={[
                ['固定步长', `${CLOCK_BASELINE.fixedHz} Hz`],
                ['每帧最多补帧', CLOCK_BASELINE.maxCatchUpSteps],
              ]}
            />
            <table className="data" style={{ marginTop: 8 }}>
              <tbody>
                {Object.entries(CLOCK_BASELINE.fields).map(([k, v]) => (
                  <tr key={k}>
                    <td className="mono" style={{ width: 150 }}>{k}</td>
                    <td>{v}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="muted" style={{ marginTop: 8 }}>
              {CLOCK_BASELINE.note} 来源：
              <span className="id">
                {CLOCK_BASELINE.source.file}:{CLOCK_BASELINE.source.lines}
              </span>
              。
            </div>
          </Panel>

          <Panel title="演武场敌群类型">
            <table className="data">
              <tbody>
                {Object.entries(LAB_PACK_BASELINE.kinds).map(([k, v]) => (
                  <tr key={k}>
                    <td className="mono" style={{ width: 60 }}>{k}</td>
                    <td>{v}</td>
                  </tr>
                ))}
              </tbody>
            </table>
            <div className="muted" style={{ marginTop: 8 }}>
              {LAB_PACK_BASELINE.note} 来源：
              <span className="id">
                {LAB_PACK_BASELINE.source.file}:{LAB_PACK_BASELINE.source.lines}
              </span>
              。
            </div>
          </Panel>
        </>
      )}

      <div className="section-title">当前实现中不存在的机制</div>
      <Disclosure title={`${NOT_IMPLEMENTED.length} 项`} defaultOpen>
        <ul style={{ margin: 0, paddingLeft: 18, color: 'var(--text-2)' }}>
          {NOT_IMPLEMENTED.map((x, i) => (
            <li key={i} style={{ marginBottom: 3 }}>
              {x}
            </li>
          ))}
        </ul>
      </Disclosure>

      <div className="dim" style={{ marginTop: 12 }}>
        门派名称：{Object.values(SCHOOL_NAME).join('、')}。
      </div>
    </div>
  );
}
