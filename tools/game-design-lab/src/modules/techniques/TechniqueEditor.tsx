import React, { useMemo, useState } from 'react';
import type { Archetype, Technique } from '../../types/domain';
import {
  ACTION_SLOTS,
  ARCHETYPE_NAME,
  CONDITION_NAME,
  MOTION_NAME,
  RARITY_NAME,
  SCHOOLS,
  SCHOOL_NAME,
  SLOT_NAME,
  TRIGGER_NAME,
} from '../../types/domain';
import { SLOT_BASELINE } from '../../data/gameBaseline';
import { useLab } from '../../store/useLab';
import { checkSatisfiable } from '../../lib/triggerGraph';
import { Field, MultiToggle, NumberInput, SchoolTag, Tag } from '../../components/ui';

const ARCHETYPES = Object.keys(ARCHETYPE_NAME) as Archetype[];
const TRIGGERS = Object.keys(TRIGGER_NAME) as Technique['triggerEvent'][];
const CONDITIONS = Object.keys(CONDITION_NAME) as Technique['triggerCondition'][];
const MOTIONS = Object.keys(MOTION_NAME) as Technique['visual']['motion'][];

/** 不同 archetype 关注的数值字段。空数组表示通用字段。 */
const ARCHETYPE_FIELDS: Record<Archetype, string[]> = {
  echo: ['attackCount', 'maxTargets', 'damageMult', 'duration'],
  chase: ['range', 'attackCount', 'pierce', 'damageMult'],
  chain: ['bounces', 'range', 'maxTargets', 'damageMult'],
  charge: ['maxStacks', 'pulses', 'range', 'damageMult', 'baseDamage'],
  burn: ['duration', 'pulses', 'baseDamage', 'range'],
  spread: ['range', 'maxTargets', 'bounces', 'duration'],
  zone: ['range', 'duration', 'pulses', 'baseDamage'],
  sustain: ['duration', 'pulses', 'range'],
  control: ['range', 'duration', 'attackCount'],
  buff: ['duration', 'maxStacks', 'pulses'],
  summon: ['attackCount', 'duration', 'maxTargets', 'damageMult'],
  convert: ['maxStacks', 'duration', 'damageMult', 'range'],
};

const FIELD_META: Record<string, { label: string; hint: string; min?: number; step?: number }> = {
  damageMult: { label: '伤害倍率', hint: '相对槽位基础伤害。0 表示不使用倍率。', min: 0, step: 0.05 },
  baseDamage: { label: '固定基础伤害', hint: '大于 0 时优先于倍率。', min: 0, step: 1 },
  duration: { label: '持续时间（秒）', hint: '0 表示瞬时。', min: 0, step: 0.1 },
  range: { label: '作用范围（像素）', hint: '与游戏内单位一致。', min: 0, step: 1 },
  attackCount: { label: '攻击数量', hint: '投射物 / 剑影 / 雷印数量。', min: 0, step: 1 },
  maxTargets: { label: '最大目标数', hint: '0 表示不限。', min: 0, step: 1 },
  maxStacks: { label: '最大叠加层数', hint: '0 表示不可叠加。', min: 0, step: 1 },
  pierce: { label: '穿透次数', hint: '0 表示命中即消失。', min: 0, step: 1 },
  bounces: { label: '弹射 / 传导跳数', hint: '0 表示不弹射。', min: 0, step: 1 },
  pulses: { label: '生效次数', hint: '区域跳数 / 脉冲数。', min: 0, step: 1 },
};

const ANSWER_FIELDS: { key: keyof Technique['answers']; label: string; hint: string }[] = [
  { key: 'behaviorChange', label: '1. 它改变了玩家的什么行为？', hint: '写具体的操作变化，不要写「伤害更高」。' },
  { key: 'whyChoose', label: '2. 玩家为什么愿意选择它？', hint: '它提供的价值。' },
  { key: 'howToObserve', label: '3. 玩家怎样观察到它已经生效？', hint: '视觉、听觉或数值上的可感知信号。' },
  { key: 'synergy', label: '4. 它与什么技能具有协同关系？', hint: '写具体剑诀名称。' },
  { key: 'weakness', label: '5. 它的弱点和限制是什么？', hint: '什么情况下它不如别的选择。' },
  { key: 'balanceRisk', label: '6. 它会产生什么潜在平衡问题？', hint: '已知的失控风险。' },
];

export function TechniqueEditor({ technique }: { technique: Technique }) {
  const upsert = useLab((s) => s.upsertTechnique);
  const allTechniques = useLab((s) => s.config.techniques);
  const [refFilter, setRefFilter] = useState('');

  const update = (patch: Partial<Technique>) => {
    upsert({ ...technique, ...patch });
  };

  const relevantFields = ARCHETYPE_FIELDS[technique.archetype] ?? [];
  const satisfiableError = checkSatisfiable(technique);

  const referenceOptions = useMemo(() => {
    const q = refFilter.trim().toLowerCase();
    return allTechniques
      .filter((t) => t.id !== technique.id)
      .filter((t) => !q || t.name.toLowerCase().includes(q) || t.id.toLowerCase().includes(q))
      .slice(0, 200);
  }, [allTechniques, technique.id, refFilter]);

  const slotBaseline = (slot: string) => SLOT_BASELINE.find((s) => s.slot === slot);

  return (
    <div>
      <div className="row" style={{ marginBottom: 10 }}>
        <span style={{ fontWeight: 600, fontSize: 14 }}>{technique.name || '未命名剑诀'}</span>
        <span className="id mono dim">{technique.id}</span>
        <span className="grow" />
        <SchoolTags schools={technique.schools} />
      </div>

      {satisfiableError && (
        <div className="callout err">
          <strong>触发条件无法满足</strong>
          <div>{satisfiableError}</div>
        </div>
      )}

      <div className="section-title">基础</div>
      <div className="form-grid">
        <Field label="唯一 ID" hint="小写字母、数字、连字符。修改会断开引用。">
          <input
            className={/^[a-z0-9][a-z0-9-]{1,63}$/.test(technique.id) ? '' : 'invalid'}
            value={technique.id}
            readOnly
            title="ID 创建后不可修改"
          />
        </Field>
        <Field label="中文名称">
          <input
            className={technique.name.trim() ? '' : 'invalid'}
            value={technique.name}
            onChange={(e) => update({ name: e.target.value })}
          />
        </Field>
        <Field label="主门派">
          <select value={technique.school} onChange={(e) => update({ school: e.target.value as Technique['school'] })}>
            {SCHOOLS.map((s) => (
              <option key={s} value={s}>
                {SCHOOL_NAME[s]}
              </option>
            ))}
          </select>
        </Field>
        <Field label="品质">
          <select value={technique.rarity} onChange={(e) => update({ rarity: e.target.value as Technique['rarity'] })}>
            {Object.entries(RARITY_NAME).map(([k, v]) => (
              <option key={k} value={k}>
                {v}
              </option>
            ))}
          </select>
        </Field>
        <Field label="等级" hint="从 1 开始。">
          <NumberInput value={technique.level} min={1} max={9} onChange={(v) => update({ level: v })} />
        </Field>
        <Field label="内容状态">
          <select value={technique.status} onChange={(e) => update({ status: e.target.value as Technique['status'] })}>
            <option value="candidate">候选设计</option>
            <option value="implemented">已实现</option>
            <option value="future">未来机制</option>
          </select>
        </Field>
        <Field label="所属门派（可多选）" full hint="基础剑诀只能一个门派；组合技需要多个。">
          <MultiToggle
            options={SCHOOLS}
            value={technique.schools}
            labels={SCHOOL_NAME}
            onChange={(next) => update({ schools: next.length > 0 ? next : [technique.school] })}
          />
        </Field>
        <Field label="机制原型" full hint="决定下方显示哪些数值字段。">
          <select value={technique.archetype} onChange={(e) => update({ archetype: e.target.value as Archetype })}>
            {ARCHETYPES.map((a) => (
              <option key={a} value={a}>
                {ARCHETYPE_NAME[a]}
              </option>
            ))}
          </select>
        </Field>
      </div>

      <div className="section-title">动作槽</div>
      <div className="col">
        {ACTION_SLOTS.map((slot) => {
          const base = slotBaseline(slot);
          const active = technique.slots.includes(slot);
          return (
            <label key={slot} className="row" style={{ margin: 0 }}>
              <input
                type="checkbox"
                checked={active}
                onChange={(e) => {
                  const next = e.target.checked
                    ? [...technique.slots, slot]
                    : technique.slots.filter((s) => s !== slot);
                  update({ slots: next });
                }}
              />
              <span style={{ color: 'var(--text-1)', minWidth: 40 }}>{SLOT_NAME[slot]}</span>
              <span className="dim mono" style={{ fontSize: 11 }}>
                {base?.keyHint}
              </span>
              {base && !base.implemented && <span className="tag future">未实现为槽位</span>}
            </label>
          );
        })}
        {technique.slots.length === 0 && <div className="callout warn">没有指定动作槽，该剑诀无法装配。</div>}
      </div>

      <div className="section-title">触发</div>
      <div className="form-grid">
        <Field label="触发事件">
          <select value={technique.triggerEvent} onChange={(e) => update({ triggerEvent: e.target.value as Technique['triggerEvent'] })}>
            {TRIGGERS.map((t) => (
              <option key={t} value={t}>
                {TRIGGER_NAME[t]}
              </option>
            ))}
          </select>
        </Field>
        <Field label="触发条件">
          <select
            value={technique.triggerCondition}
            onChange={(e) => update({ triggerCondition: e.target.value as Technique['triggerCondition'] })}
          >
            {CONDITIONS.map((c) => (
              <option key={c} value={c}>
                {CONDITION_NAME[c]}
              </option>
            ))}
          </select>
        </Field>
        <Field label="触发概率" hint="0~1。1 表示必定触发。">
          <NumberInput value={technique.triggerChance} min={0} max={1} step={0.05} onChange={(v) => update({ triggerChance: v })} />
        </Field>
        <Field label="内置冷却（秒）" hint="限制同一剑诀的重复触发。">
          <NumberInput
            value={technique.loopGuard.cooldown}
            min={0}
            step={0.1}
            onChange={(v) => update({ loopGuard: { ...technique.loopGuard, cooldown: v } })}
          />
        </Field>
        <Field label="单次出招触发上限" hint="0 表示不限。复制 / 协攻 / 扩散类必须设置。">
          <NumberInput
            value={technique.loopGuard.maxPerCast}
            min={0}
            step={1}
            onChange={(v) => update({ loopGuard: { ...technique.loopGuard, maxPerCast: v } })}
          />
        </Field>
        <Field label="循环约束">
          <div className="col" style={{ gap: 4 }}>
            <label className="row" style={{ margin: 0 }}>
              <input
                type="checkbox"
                checked={technique.loopGuard.consumesResource}
                onChange={(e) => update({ loopGuard: { ...technique.loopGuard, consumesResource: e.target.checked } })}
              />
              <span style={{ color: 'var(--text-1)' }}>每次触发消耗资源</span>
            </label>
            <label className="row" style={{ margin: 0 }}>
              <input
                type="checkbox"
                checked={technique.loopGuard.allowBackEdge}
                onChange={(e) => update({ loopGuard: { ...technique.loopGuard, allowBackEdge: e.target.checked } })}
              />
              <span style={{ color: 'var(--text-1)' }}>允许被自己的上游再次触发</span>
            </label>
          </div>
        </Field>
      </div>

      <div className="section-title">
        数值
        <span className="dim" style={{ fontWeight: 400 }}>
          按「{ARCHETYPE_NAME[technique.archetype]}」原型显示相关字段
        </span>
      </div>
      <div className="form-grid">
        {relevantFields.map((key) => {
          const meta = FIELD_META[key];
          if (!meta) return null;
          return (
            <Field key={key} label={meta.label} hint={meta.hint}>
              <NumberInput
                value={technique[key as keyof Technique] as number}
                min={meta.min}
                step={meta.step}
                onChange={(v) => update({ [key]: v } as Partial<Technique>)}
              />
            </Field>
          );
        })}
      </div>
      <details className="disclosure">
        <summary>显示全部数值字段</summary>
        <div className="form-grid">
          {Object.entries(FIELD_META)
            .filter(([k]) => !relevantFields.includes(k))
            .map(([key, meta]) => (
              <Field key={key} label={meta.label} hint={meta.hint}>
                <NumberInput
                  value={technique[key as keyof Technique] as number}
                  min={meta.min}
                  step={meta.step}
                  onChange={(v) => update({ [key]: v } as Partial<Technique>)}
                />
              </Field>
            ))}
        </div>
      </details>

      <div className="section-title">表现</div>
      <div className="form-grid">
        <Field label="运动形态" hint="决定辨识度。">
          <select
            value={technique.visual.motion}
            onChange={(e) => update({ visual: { ...technique.visual, motion: e.target.value as Technique['visual']['motion'] } })}
          >
            {MOTIONS.map((m) => (
              <option key={m} value={m}>
                {MOTION_NAME[m]}
              </option>
            ))}
          </select>
        </Field>
        <Field label="主色门派">
          <select
            value={technique.visual.tintSchool ?? ''}
            onChange={(e) =>
              update({ visual: { ...technique.visual, tintSchool: (e.target.value || undefined) as Technique['school'] | undefined } })
            }
          >
            <option value="">中性色</option>
            {SCHOOLS.map((s) => (
              <option key={s} value={s}>
                {SCHOOL_NAME[s]}
              </option>
            ))}
          </select>
        </Field>
        <Field label="演出描述" full>
          <textarea
            value={technique.visual.description}
            onChange={(e) => update({ visual: { ...technique.visual, description: e.target.value } })}
          />
        </Field>
        <Field label="" full>
          <label className="row" style={{ margin: 0 }}>
            <input
              type="checkbox"
              checked={technique.visual.occludesHero}
              onChange={(e) => update({ visual: { ...technique.visual, occludesHero: e.target.checked } })}
            />
            <span style={{ color: 'var(--text-1)' }}>可能遮挡主角或敌方预警</span>
          </label>
        </Field>
        <Field label="音效表现" full>
          <input value={technique.audio} onChange={(e) => update({ audio: e.target.value })} />
        </Field>
      </div>

      <div className="section-title">描述与设计</div>
      <div className="col">
        <Field label="玩家可见描述">
          <textarea value={technique.description} onChange={(e) => update({ description: e.target.value })} />
        </Field>
        <Field label="设计目的">
          <textarea value={technique.designIntent} onChange={(e) => update({ designIntent: e.target.value })} />
        </Field>
        <Field label="风险说明">
          <textarea value={technique.risks} onChange={(e) => update({ risks: e.target.value })} />
        </Field>
        <Field label="标签" hint="用于筛选与构筑检索。多个标签用逗号分隔。">
          <input
            value={technique.tags.join(', ')}
            onChange={(e) =>
              update({
                tags: e.target.value
                  .split(/[,，]/)
                  .map((x) => x.trim())
                  .filter(Boolean),
              })
            }
          />
        </Field>
      </div>

      <div className="section-title">六个设计问题</div>
      <div className="col">
        {ANSWER_FIELDS.map((f) => (
          <Field key={f.key} label={f.label} hint={f.hint} error={!technique.answers[f.key]?.trim() ? '必填' : undefined}>
            <textarea
              className={technique.answers[f.key]?.trim() ? '' : 'invalid'}
              value={technique.answers[f.key]}
              onChange={(e) => update({ answers: { ...technique.answers, [f.key]: e.target.value } })}
            />
          </Field>
        ))}
      </div>

      <div className="section-title">引用关系</div>
      <div className="col">
        <input
          type="search"
          placeholder="筛选可引用的剑诀…"
          value={refFilter}
          onChange={(e) => setRefFilter(e.target.value)}
        />
        <RefPicker
          label="触发下游（联动）"
          hint="本剑诀会触发哪些剑诀。会产生触发链与循环风险。"
          selected={technique.triggers}
          options={referenceOptions}
          onChange={(next) => update({ triggers: next })}
        />
        <RefPicker
          label="组合条件"
          hint="需要同时装备哪些剑诀才能完整生效。"
          selected={technique.comboRequires}
          options={referenceOptions}
          onChange={(next) => update({ comboRequires: next })}
        />
        <RefPicker
          label="进化目标"
          hint="本剑诀可以进化成哪些剑诀。"
          selected={technique.evolvesTo}
          options={referenceOptions}
          onChange={(next) => update({ evolvesTo: next })}
        />
        <RefPicker
          label="进化前置"
          hint="哪些剑诀可以进化成本剑诀。"
          selected={technique.evolvesFrom}
          options={referenceOptions}
          onChange={(next) => update({ evolvesFrom: next })}
        />
        <RefPicker
          label="冲突关系"
          hint="不能与哪些剑诀同时装配。"
          selected={technique.conflictsWith}
          options={referenceOptions}
          onChange={(next) => update({ conflictsWith: next })}
        />
      </div>

      <div className="section-title">备注</div>
      <Field label="备注 / 溯源">
        <textarea value={technique.notes} onChange={(e) => update({ notes: e.target.value })} />
      </Field>
    </div>
  );
}

function SchoolTags({ schools }: { schools: readonly Technique['school'][] }) {
  return (
    <span className="tag-list">
      {schools.map((s) => (
        <SchoolTag key={s} school={s} />
      ))}
    </span>
  );
}

function RefPicker({
  label,
  hint,
  selected,
  options,
  onChange,
}: {
  label: string;
  hint: string;
  selected: string[];
  options: Technique[];
  onChange: (next: string[]) => void;
}) {
  const [open, setOpen] = useState(false);
  const byId = new Map(options.map((o) => [o.id, o]));
  return (
    <div>
      <label>{label}</label>
      <div className="tag-list" style={{ marginBottom: 4 }}>
        {selected.length === 0 && <span className="dim">未设置</span>}
        {selected.map((id) => {
          const t = byId.get(id);
          return (
            <span className="tag" key={id}>
              {t?.name ?? `${id}（不存在）`}
              <span
                className="x"
                onClick={() => onChange(selected.filter((x) => x !== id))}
                title="移除"
                style={{ cursor: 'pointer', marginLeft: 4 }}
              >
                ✕
              </span>
            </span>
          );
        })}
        <button className="small ghost" onClick={() => setOpen((v) => !v)}>
          {open ? '收起' : '+ 添加'}
        </button>
      </div>
      <div className="hint" style={{ marginBottom: 4 }}>
        {hint}
      </div>
      {open && (
        <div
          style={{
            maxHeight: 180,
            overflowY: 'auto',
            border: '1px solid var(--line-2)',
            borderRadius: 4,
            padding: 4,
            background: 'var(--bg-0)',
          }}
        >
          {options.length === 0 && <div className="dim" style={{ padding: 6 }}>没有可选项</div>}
          {options.map((o) => {
            const on = selected.includes(o.id);
            return (
              <label key={o.id} className="row" style={{ margin: 0, padding: '2px 4px' }}>
                <input
                  type="checkbox"
                  checked={on}
                  onChange={(e) => {
                    if (e.target.checked) onChange([...selected, o.id]);
                    else onChange(selected.filter((x) => x !== o.id));
                  }}
                />
                <span style={{ color: 'var(--text-1)' }}>{o.name}</span>
                <span className="id">{o.id}</span>
                <span className="grow" />
                <Tag>{ARCHETYPE_NAME[o.archetype]}</Tag>
              </label>
            );
          })}
        </div>
      )}
    </div>
  );
}
