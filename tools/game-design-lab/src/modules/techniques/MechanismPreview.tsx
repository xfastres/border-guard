/**
 * 技能机制示意预览。
 *
 * 这是本轮的重点功能：用户调整参数后，右侧立即看到机制怎么运作。
 *
 * 重要声明：
 *   这是**机制示意预览**，用二维图形说明「这个机制在做什么」，
 *   不是 Godot 里的实际战斗画面，也不代表实际伤害数字。
 *   预览完全由编辑中的参数驱动，参数变了图形立刻变。
 */

import React from 'react';
import type { Technique } from '../../types/domain';
import { ARCHETYPE_NAME, SLOT_NAME, TRIGGER_NAME } from '../../types/domain';

const W = 340;
const H = 200;
const CX = W / 2;
const CY = H / 2;

/**
 * 把像素范围压缩到预览画布能容纳的半径。
 *
 * 范围从 0 到 600 像素映射到 18~86 的画布半径：
 * 既不会因为范围小而看不清，也不会因为范围大而画出画布。
 */
function scaleRange(range: number): number {
  if (!Number.isFinite(range) || range <= 0) return 18;
  return Math.max(18, Math.min(86, 18 + (range / 600) * 68));
}

function Hero({ x = CX, y = CY }: { x?: number; y?: number }) {
  return (
    <g>
      <circle cx={x} cy={y} r={7} fill="#7fb4d9" />
      <text x={x} y={y + 20} textAnchor="middle" fontSize="9" fill="#7b8899">
        主角
      </text>
    </g>
  );
}

function Enemy({ x, y, dim = false }: { x: number; y: number; dim?: boolean }) {
  return <circle cx={x} cy={y} r={5} fill={dim ? '#3d4b60' : '#e06c6c'} opacity={dim ? 0.6 : 1} />;
}

/** 按机制原型画出示意图。 */
function ArchetypeSketch({ t }: { t: Technique }) {
  const r = scaleRange(t.range);
  const count = Math.max(0, Math.min(12, Math.round(t.attackCount)));
  const targets = Math.max(0, Math.min(10, Math.round(t.maxTargets)));
  const bounces = Math.max(0, Math.min(6, Math.round(t.bounces)));
  const duration = t.duration;

  switch (t.archetype) {
    /* 回返：飞剑出发后沿原路返回 */
    case 'chase':
    case 'echo': {
      const reach = Math.min(CX - 26, 40 + r);
      return (
        <g>
          <line
            x1={CX + 10}
            y1={CY}
            x2={CX + reach}
            y2={CY}
            stroke="#7fd6cf"
            strokeWidth="2"
            strokeDasharray="5 4"
          />
          <path
            d={`M ${CX + reach} ${CY - 9} Q ${CX + reach + 14} ${CY} ${CX + reach} ${CY + 9}`}
            fill="none"
            stroke="#7fd6cf"
            strokeWidth="2"
          />
          <path
            d={`M ${CX + reach - 6} ${CY - 5} L ${CX + 12} ${CY - 5}`}
            stroke="#7fd6cf"
            strokeWidth="1.5"
            opacity="0.6"
          />
          <polygon points={`${CX + 12},${CY - 9} ${CX + 4},${CY - 5} ${CX + 12},${CY - 1}`} fill="#7fd6cf" opacity="0.6" />
          {Array.from({ length: Math.max(1, targets) }, (_, i) => (
            <Enemy key={i} x={CX + 26 + ((reach - 30) * (i + 1)) / Math.max(1, targets)} y={CY} />
          ))}
          <text x={CX} y={H - 10} textAnchor="middle" fontSize="10" fill="#a9b6c7">
            {t.archetype === 'echo' ? '命中后留下残影，延迟再次攻击' : '出发后沿原路返回，再次攻击经过的敌人'}
          </text>
          <Hero />
        </g>
      );
    }

    /* 传导：从首个目标弹射到周围敌人 */
    case 'chain': {
      const nodes = Math.max(1, bounces + 1);
      const pts: [number, number][] = [];
      for (let i = 0; i < nodes; i++) {
        const a = -Math.PI / 2 + (i * Math.PI * 2) / Math.max(3, nodes + 2);
        pts.push([CX + Math.cos(a) * r, CY + Math.sin(a) * r * 0.75]);
      }
      return (
        <g>
          {pts.map((p, i) => (
            <polyline
              key={i}
              points={pts
                .slice(0, i + 1)
                .map((q) => `${q[0]},${q[1]}`)
                .join(' ')}
              fill="none"
              stroke="#b89cff"
              strokeWidth="1.6"
              opacity={0.35 + (0.65 * (i + 1)) / nodes}
            />
          ))}
          {pts.map((p, i) => (
            <Enemy key={i} x={p[0]} y={p[1]} />
          ))}
          <circle cx={CX} cy={CY} r={r} fill="none" stroke="#b89cff" strokeWidth="1" strokeDasharray="3 3" opacity="0.4" />
          <text x={CX} y={H - 10} textAnchor="middle" fontSize="10" fill="#a9b6c7">
            从首个目标传导 {bounces} 次，范围 {t.range} 像素
          </text>
          <Hero />
        </g>
      );
    }

    /* 区域 / 灼烧 / 扩散：范围圈持续存在 */
    case 'zone':
    case 'burn':
    case 'spread': {
      // 灼烧画成「目标身上持续跳伤害」，区域画成「地面留下一个圈」。
      const ring = Math.max(30, r);
      const victims = Math.max(1, Math.min(6, targets || 3));
      return (
        <g>
          <circle cx={CX} cy={CY} r={ring} fill="#f0a04b" opacity="0.12" />
          <circle
            cx={CX}
            cy={CY}
            r={ring}
            fill="none"
            stroke="#f0a04b"
            strokeWidth="1.8"
            strokeDasharray={t.archetype === 'burn' ? '4 3' : undefined}
          />
          {/* 扩散箭头：向圈外蔓延 */}
          {t.archetype === 'spread' &&
            Array.from({ length: 6 }, (_, i) => {
              const a = (i * Math.PI) / 3;
              const x1 = CX + Math.cos(a) * ring;
              const y1 = CY + Math.sin(a) * ring;
              const x2 = CX + Math.cos(a) * (ring + 16);
              const y2 = CY + Math.sin(a) * (ring + 16);
              return (
                <line key={i} x1={x1} y1={y1} x2={x2} y2={y2} stroke="#f0a04b" strokeWidth="1.4" opacity="0.7" />
              );
            })}
          {/* 圈内的敌人 */}
          {Array.from({ length: victims }, (_, i) => {
            const a = (i * Math.PI * 2) / victims - Math.PI / 2;
            const x = CX + Math.cos(a) * ring * 0.62;
            const y = CY + Math.sin(a) * ring * 0.62;
            return (
              <g key={i}>
                <Enemy x={x} y={y} />
                {/* 灼烧：敌人身上的火焰标记 */}
                {t.archetype === 'burn' && (
                  <path
                    d={`M ${x} ${y - 11} q 4 4 0 8 q -4 -4 0 -8`}
                    fill="#f0a04b"
                    opacity="0.9"
                  />
                )}
              </g>
            );
          })}
          <text x={CX} y={H - 10} textAnchor="middle" fontSize="10" fill="#a9b6c7">
            {t.archetype === 'burn'
              ? `点燃圈内敌人，每秒跳伤害，持续 ${duration > 0 ? duration : 0} 秒`
              : t.archetype === 'spread'
                ? `范围 ${t.range} 像素，向圈外蔓延`
                : `留下一个范围 ${t.range} 像素的区域，持续 ${duration > 0 ? duration : 0} 秒`}
            {t.pulses > 1 ? `，共生效 ${t.pulses} 次` : ''}
          </text>
          <Hero />
        </g>
      );
    }

    /* 积蓄：叠层后引爆 */
    case 'charge': {
      const stacks = Math.max(1, Math.min(8, Math.round(t.maxStacks)));
      return (
        <g>
          {Array.from({ length: stacks }, (_, i) => {
            const x = CX - 50 + (i * 100) / Math.max(1, stacks - 1 || 1);
            return (
              <g key={i}>
                <circle cx={x} cy={CY - 40} r={8} fill="#b89cff" opacity={0.25 + (0.75 * (i + 1)) / stacks} />
                <text x={x} y={CY - 36} textAnchor="middle" fontSize="9" fill="#e6edf5">
                  {i + 1}
                </text>
              </g>
            );
          })}
          <line x1={CX} y1={CY - 28} x2={CX} y2={CY + 6} stroke="#b89cff" strokeWidth="1.5" strokeDasharray="3 3" />
          <circle cx={CX} cy={CY + 26} r={r * 0.55} fill="#b89cff" opacity="0.2" />
          <circle cx={CX} cy={CY + 26} r={r * 0.55} fill="none" stroke="#b89cff" strokeWidth="1.6" />
          <text x={CX} y={H - 10} textAnchor="middle" fontSize="10" fill="#a9b6c7">
            叠满 {stacks} 层后引爆，范围 {t.range} 像素
          </text>
          <Hero x={CX} y={CY + 26} />
        </g>
      );
    }

    /* 齐射 / 协攻：扇形或多个单位 */
    case 'summon':
    case 'control':
    case 'buff':
    case 'sustain':
    case 'convert':
    default: {
      const n = Math.max(1, count || 1);
      return (
        <g>
          {Array.from({ length: n }, (_, i) => {
            const a = -Math.PI / 2 + ((i - (n - 1) / 2) * Math.PI) / 5;
            const x2 = CX + Math.cos(a) * r;
            const y2 = CY + Math.sin(a) * r;
            return (
              <line key={i} x1={CX} y1={CY} x2={x2} y2={y2} stroke="#7fb4d9" strokeWidth="2" opacity="0.8" />
            );
          })}
          {targets > 0 &&
            Array.from({ length: Math.min(targets, 6) }, (_, i) => {
              const a = -Math.PI / 2 + ((i - (Math.min(targets, 6) - 1) / 2) * Math.PI) / 5;
              return <Enemy key={i} x={CX + Math.cos(a) * r} y={CY + Math.sin(a) * r} />;
            })}
          <text x={CX} y={H - 10} textAnchor="middle" fontSize="10" fill="#a9b6c7">
            {n} 个单位，范围 {t.range} 像素
            {targets > 0 ? `，最多命中 ${targets} 个目标` : ''}
          </text>
          <Hero />
        </g>
      );
    }
  }
}

/** 把参数翻译成玩家能读的技能说明。 */
export function describeEffect(t: Technique): string {
  const parts: string[] = [];

  const when = t.triggerEvent === 'onCast' ? '出招时' : TRIGGER_NAME[t.triggerEvent];
  parts.push(`${when}`);

  if (t.triggerChance < 1) {
    parts.push(`有 ${Math.round(t.triggerChance * 100)}% 的概率`);
  }

  const what: Record<Technique['archetype'], string> = {
    echo: '留下一个残影，延迟再次攻击',
    chase: '沿原路返回，再次攻击经过的敌人',
    chain: `在敌人之间传导 ${t.bounces} 次`,
    charge: `积蓄雷印，叠满 ${t.maxStacks} 层后引爆`,
    burn: `点燃敌人，持续 ${t.duration} 秒`,
    spread: '向附近的敌人蔓延',
    zone: `留下一个持续 ${t.duration} 秒的区域`,
    sustain: '恢复自身生命',
    control: '击退或减速敌人',
    buff: `获得持续 ${t.duration} 秒的增益`,
    summon: `召唤 ${t.attackCount} 个协攻单位`,
    convert: '把一种效果转化成另一种',
  };
  parts.push(what[t.archetype]);

  if (t.damageMult > 0) parts.push(`造成 ${Math.round(t.damageMult * 100)}% 伤害`);
  else if (t.baseDamage > 0) parts.push(`造成 ${t.baseDamage} 点伤害`);

  if (t.maxTargets > 0) parts.push(`最多命中 ${t.maxTargets} 个敌人`);
  if (t.range > 0) parts.push(`作用范围 ${t.range} 像素`);

  if (t.loopGuard.cooldown > 0) parts.push(`触发后至少等 ${t.loopGuard.cooldown} 秒才能再次触发`);

  return parts.join('，') + '。';
}

export function MechanismPreview({ technique }: { technique: Technique }) {
  const t = technique;
  const hasRisk = t.loopGuard.cooldown === 0 && t.loopGuard.maxPerCast === 0 && !t.loopGuard.consumesResource;

  return (
    <div className="mech-preview">
      <div className="mech-title">机制示意预览</div>

      <svg viewBox={`0 0 ${W} ${H}`} className="mech-svg" role="img" aria-label={`${t.name} 的机制示意图`}>
        <rect x={0} y={0} width={W} height={H} fill="#0d1117" rx={4} />
        <ArchetypeSketch t={t} />
      </svg>

      <p className="mech-disclaimer">
        这是<strong>机制示意</strong>，说明这个机制在做什么，不是游戏里的实际战斗画面，也不代表实际伤害数字。
      </p>

      <div className="mech-section">
        <div className="mech-label">玩家会看到的说明</div>
        <div className="mech-text">{describeEffect(t)}</div>
      </div>

      <div className="mech-facts">
        <div>
          <span className="k">机制类型</span>
          <span className="v">{ARCHETYPE_NAME[t.archetype]}</span>
        </div>
        <div>
          <span className="k">作用动作</span>
          <span className="v">{t.slots.length > 0 ? t.slots.map((s) => SLOT_NAME[s]).join('、') : '未指定'}</span>
        </div>
        <div>
          <span className="k">攻击目标数</span>
          <span className="v">{t.maxTargets > 0 ? t.maxTargets : '不限'}</span>
        </div>
        <div>
          <span className="k">伤害</span>
          <span className="v">
            {t.damageMult > 0 ? `${Math.round(t.damageMult * 100)}%` : t.baseDamage > 0 ? `${t.baseDamage} 点` : '无'}
          </span>
        </div>
      </div>

      {hasRisk && (
        <div className="mech-risk">
          <strong>风险：</strong>
          这张剑诀没有内置冷却，也没有单次出招的触发上限。如果它能触发别的剑诀，而别的剑诀又能触发它，可能造成无限触发。
        </div>
      )}
    </div>
  );
}
