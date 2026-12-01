import { downloadSaveBackup } from '../shared/save-backup.js';
import { withIcons } from '../shared/icons.js';
import { BUILD_ROUTES } from '../../data/build-data.js';
import { MAIN_WAVES } from '../../data/core-data.js';

export function createIntroEndModals(runtimeCtx, deps) {
  const { getEl, audio } = deps;
  const { rollShop } = deps.economy;
  const { getActiveGearAffixSynergies } = deps.equipment;
  const { formatDurationMMSS } = deps.formatters;
  const { getRecentThreatSummary } = deps.hero;
  const {
    getMetaConfig, getMetaSave, getActiveMetaLoadout, getMetaMainSpec, getMetaAuxSpec, getMetaLoadoutBudget,
    lockMetaLoadoutForRun, settleRunMetaRewards, retryPendingMetaSave, exportMetaSave,
  } = deps.meta;
  const { getRealmStageLabel } = deps.progression;
  const { getTelemetryReport, startNewRun } = deps.run;

  function showIntroModal(){
    runtimeCtx.game.activeModal = { type:'intro' };
    const save = getMetaSave();
    const mainSpec = getMetaMainSpec(save.loadout.main);
    const auxSpecs = (save.loadout.aux || []).map(id => getMetaAuxSpec(id)).filter(Boolean);
    const budget = getMetaLoadoutBudget(save.loadout);
    const box = getEl('modalBox');
    box.innerHTML = withIcons(`
    <div class="b1-intro-hero">
      <div class="b1-intro-kicker">BORDER GUARD · V0.60 秘境试玩</div>
      <h2>边境守卫</h2>
      <p class="lead" style="margin:0 auto;max-width:540px">于玄墨秘境中迎战三十重敌潮。择灵印、聚词条、破境界，以法阵神通斩破深渊主宰。</p>
    </div>
    <div class="b1-intro-pillars">
      <div class="b1-pillar">
        <h4>破境悟道</h4>
        <p>炼气至化神，W10 / W20 双重境界突破，解锁主力神通质变形态与法阵轮廓。</p>
      </div>
      <div class="b1-pillar">
        <h4>词条共鸣</h4>
        <p>灵印与构装自由组合，凑出火标连爆、寒盾反制、雷弧弹射等连锁流派。</p>
      </div>
      <div class="b1-pillar">
        <h4>三十波决战</h4>
        <p>六大首领压境，备战择宝与高压走位交替推进，终局决战深渊主宰。</p>
      </div>
    </div>
    <div class="meta-lock-banner" style="margin-bottom:12px">
      <div>💠 当前传承：<strong>${mainSpec ? `${mainSpec.icon}${mainSpec.name}` : '未选'}</strong> · 辅助（${budget.auxPoints}/4 点）：<strong>${auxSpecs.map(a => `${a.icon}${a.name}`).join(' / ') || '无'}</strong></div>
      <div style="display:flex;gap:8px;align-items:center">
        <span class="meta-pts-pill">💠 ${save.legacyShards} 碎片</span>
        <button class="btn" id="introMetaBtn" type="button" style="padding:5px 11px;font-size:12px">⚙️ 更换传承</button>
      </div>
    </div>
    <details class="practice-setup">
      <summary>阶段练习（直接跳至指定波次体验）</summary>
      <div class="practice-controls">
        <label>波次 <select id="practiceWave">
          ${[1, 7, 10, 15, 20, 25, 29, 30].map(wave => `<option value="${wave}">W${wave}</option>`).join('')}
        </select></label>
        <label>构筑 <select id="practiceBuild">
          ${Object.entries(BUILD_ROUTES).map(([key, route]) => `<option value="${key}">${route.name}</option>`).join('')}
        </select></label>
        <label>配装 <select id="practiceTier"><option value="standard">标准</option><option value="weak">基础</option><option value="strong">优秀</option></select></label>
        <button type="button" class="btn" id="practiceGo">加载练习</button>
      </div>
      <p>加载该波备战。练习结算不计入正式传承。</p>
    </details>
    <div class="modal-footer">
      <button class="btn" id="introMetaBtnFoot" type="button" style="padding:9px 14px;font-size:13px">⚙️ 配置局外传承</button>
      <button class="btn gold" id="introGo" type="button" style="padding:10px 26px;font-size:15px">⚔️ 踏入秘境</button>
    </div>
  `);
    const openMetaFromIntro = () => deps.metaModal.openMetaLegacyModal({ context: 'pre_run', returnTo: 'intro' });
    box.querySelector('#introMetaBtn')?.addEventListener('click', openMetaFromIntro);
    box.querySelector('#introMetaBtnFoot')?.addEventListener('click', openMetaFromIntro);
    box.querySelector('#practiceGo')?.addEventListener('click', () => {
      audio.unlock();
      deps.startPractice?.({
        wave: Number(box.querySelector('#practiceWave').value),
        build: box.querySelector('#practiceBuild').value,
        tier: box.querySelector('#practiceTier').value,
      });
    });
    box.querySelector('#introGo')?.addEventListener('click', () => {
      audio.unlock();
      if (!runtimeCtx.game.metaRunLocked) {
        lockMetaLoadoutForRun();
        rollShop(true);
      }
      deps.modalManager.closeModal();
    });
    getEl('modalBackdrop').hidden = false;
  }

  function showEndModal(victory){
    runtimeCtx.game.activeModal = { type:'end', victory: !!victory };
    const rep = getTelemetryReport();
    const settle = runtimeCtx.game.metaSettlement || settleRunMetaRewards(!!victory);
    const rm = runtimeCtx.game.runMetrics || {};
    const recentRows = rep.waves.slice(-8).map(w =>
      `<tr><td>W${w.wave} (${w.phaseTag})</td><td>${w.duration}s</td><td style="color:${w.minHpPct<35?'#ff7b6b':'#7ce896'}">${w.minHpPct}%</td><td>${w.hitsTaken}</td><td>${w.dps}</td><td>${w.shrineCleared?'✅':w.shrineTried?'❌':'—'}</td></tr>`
    ).join('');
    const w10Info = runtimeCtx.game.hero.breakthroughs.w10
      ? `${runtimeCtx.game.hero.breakthroughs.w10.skillName} · ${runtimeCtx.game.hero.breakthroughs.w10.branchName}`
      : '未完成';
    const w20 = runtimeCtx.game.hero.breakthroughs.w20;
    const w20Info = w20
      ? (w20.placeholder
        ? '已达成 W20 突破节点'
        : `${w20.directionIcon || '⚡'}${w20.directionName || '已突破'}${w20.enhancementName ? ` × ${w20.enhancementName}` : '（基础效果生效）'}`)
      : '未达成';
    const activeGearSyn = getActiveGearAffixSynergies();
    const synNames = activeGearSyn.active.length
      ? activeGearSyn.active.map(s => `${s.icon}${s.name}(${s.tier === 3 ? '三联动' : '双联动'})`).join('、')
      : '无词条联动';
    const w30B = runtimeCtx.game.w30Battle;
    const w30Line = w30B
      ? `<br>W30 深渊主宰：用时 <b>${Number(w30B.elapsedSeconds || 0).toFixed(1)}s</b> · 辅助 <b>${w30B.auxName || '—'}</b> · 招牌锁血 <b>${w30B.signatureTriggered ? '已完整经历' : '未触发'}</b>`
      : '';

    const lo = getActiveMetaLoadout();
    const mainSpec = getMetaMainSpec(lo.main);
    const auxSpecs = (lo.aux || []).map(id => getMetaAuxSpec(id)).filter(Boolean);
    const budget = getMetaLoadoutBudget(lo);
    const lowestHp = Math.min(rep.summary.lowestHpPct ?? 100, runtimeCtx.game.combatLog?.lowestHpPct ?? 100);
    const threat = getRecentThreatSummary(5.0);
    const fatal = runtimeCtx.game.combatLog?.fatalSource || null;
    const fatalHtml = fatal
      ? `<b>致命一击：</b>${fatal.attackerName} · <b>${fatal.skillName}</b>${fatal.isBossCore ? '【首领核心】' : fatal.isBossAux ? '【首领随机辅助】' : ''}（扣血 <b>-${fatal.hpLost}</b>${fatal.shieldAbsorbed > 0 ? `，盾抵 ${fatal.shieldAbsorbed}` : ''}，W${fatal.wave} ${fatal.waveClock}s）`
      : (victory ? '<b>存活通关：</b>未触发致命伤。' : '<b>致命记录：</b>无有效受击记录（非受击结束）。');
    const recentThreatHtml = threat.topThreats.length
      ? threat.topThreats.slice(0, 3).map(t => `${t.attackerName}·${t.skillName}(${t.hits}次/-${t.totalHpLost}血)`).join('；')
      : '近 5 秒无受击记录';

    const shardDetailText = settle?.practice ? '阶段练习 · 无传承结算' : settle?.eligible
      ? `波段推进 +${(settle.band1Shards || 0) + (settle.band2Shards || 0) + (settle.band3Shards || 0)}（W3-10:${settle.band1Shards} / W11-20:${settle.band2Shards} / W21-29:${settle.band3Shards}）· 首领 +${settle.bossBonus} · 突破 +${(settle.w10Bonus || 0) + (settle.w20Bonus || 0)}${settle.w30VictoryBonus ? ` · W30通关大奖 +${settle.w30VictoryBonus}` : ''}`
      : '未通过 W3 且未击败首领：防速死刷取规则生效，本局传承碎片收益为 0（有效推进后即可获得长期成长）';
    const newMsList = (settle?.newlyClaimedMilestones || []).map(m => `${m.name}(+💠${m.shardReward})`).join('、') || '无新增';
    const saveFailed = !!(settle && (settle.saveStatus === 'failed' || settle.persisted === false));
    const dupGuardText = settle?.practice ? '阶段练习记录仅在当前画面显示。' : settle?.duplicateBlocked
      ? '🛡️ 本局奖励已领取'
      : saveFailed
        ? `⚠️ 奖励等待保存`
        : `✅ 奖励已存入传承`;
    const saveWarningHtml = saveFailed ? `
        <div style="margin-top:8px;padding:8px 10px;border-radius:8px;background:rgba(255,95,86,0.16);border:1px solid rgba(255,123,107,0.55);color:#ffd2cc;font-size:12px">
          ⚠️ <b>本地存档写入失败，本局奖励尚未持久化！</b> 请重试保存，或导出本地备份。
          <div style="display:flex;gap:8px;flex-wrap:wrap;margin-top:6px">
            <button class="btn gold" id="endRetrySaveBtn" type="button" style="padding:5px 10px;font-size:12px">🔄 重试保存</button>
            <button class="btn" id="endExportBackupBtn" type="button" style="padding:5px 10px;font-size:12px">💾 导出备份 JSON</button>
          </div>
        </div>` : '';

    const box = getEl('modalBox');
    box.innerHTML = withIcons(`
    <div class="b1-intro-hero" style="padding-bottom:10px">
      <div class="b1-intro-kicker">${victory ? '三十波试炼大成' : `试炼终结 · 第 ${runtimeCtx.game.wave} / ${MAIN_WAVES} 波`}</div>
      <h2 style="font-size:28px !important;letter-spacing:3px !important">${victory ? '🏆 斩破深渊 · 边境永固' : `💀 道消身陨 · 止步第 ${runtimeCtx.game.wave} 波`}</h2>
      <p class="lead" style="margin:0">${victory ? `已斩杀第 ${MAIN_WAVES} 波深渊主宰，有效历时 ${formatDurationMMSS(rm.totalEffectiveSec)}` : `${getRealmStageLabel()} · 有效历时 ${formatDurationMMSS(rm.totalEffectiveSec)} · ${dupGuardText}`}</p>
    </div>
    <div class="b1-settle-kpis">
      <div class="b1-kpi"><small>最终境界</small><strong class="gold">${getRealmStageLabel()}</strong></div>
      <div class="b1-kpi"><small>总输出</small><strong>${Math.round(runtimeCtx.game.stats.dmgTotal).toLocaleString()}</strong></div>
      <div class="b1-kpi"><small>斩杀敌潮</small><strong>${runtimeCtx.game.stats.kills}</strong></div>
      <div class="b1-kpi"><small>传承碎片</small><strong class="gold">💠 +${settle?.totalShardsGranted ?? 0}</strong></div>
    </div>
    <div class="b1-settle-build">
      <div><b>本局构筑：</b>${mainSpec ? `${mainSpec.icon}${mainSpec.name}` : '无'} · 装备联动：<b>${synNames}</b> · W10：<b>${w10Info}</b> · W20：<b>${w20Info}</b></div>
      <div style="margin-top:4px;font-size:12px;color:#d6e4df">${fatalHtml}</div>
    </div>
    ${saveWarningHtml}
    <details class="settle-detail" style="background:rgba(0,0,0,0.26);border:1px solid rgba(208,222,218,0.14);padding:9px 12px;margin-bottom:10px;overflow-x:auto">
      <summary>展开详细战绩、资源收支与传承明细（余额 💠 ${getMetaSave().legacyShards}）</summary>
      <div style="margin-top:8px;font-size:12px;line-height:1.6;color:#bfd2cd">
        <div>击杀：首领 <b>${runtimeCtx.game.stats.bossKills || 0}</b> / 精英 <b>${runtimeCtx.game.stats.elites}</b> · 最低血线：<b>${lowestHp}%</b> · 受击 <b>${runtimeCtx.game.combatLog?.totalHitsTaken || 0}</b> 次（失血 ${runtimeCtx.game.combatLog?.totalHpLost || 0} / 盾抵 ${runtimeCtx.game.combatLog?.totalShieldAbsorbed || 0}）${w30Line}</div>
        <div>近 5 秒威胁：${recentThreatHtml}</div>
        <div>资源收支：金币 +${rm.goldEarned||0}/-${rm.goldSpent||0}(余${runtimeCtx.game.gold}) · 锻材 +${rm.materialsEarned||0}/-${rm.materialsSpent||0}(余${runtimeCtx.game.materials||0}) · 转印符 +${rm.transferTokensEarned||0}/-${rm.transferTokensSpent||0}(余${runtimeCtx.game.transferTokens||0}) · 天命宝匣 ${runtimeCtx.game.stats.destinyRolls||0}次</div>
        <div>传承收益：${shardDetailText} · 里程碑：<b>${newMsList}${settle?.challengeMarks?.length ? ` · 试炼徽记：${settle.challengeMarks.join("、")}` : ""}</b>（${getMetaSave().claimedMilestones.length}/${getMetaConfig().milestones.length}）</div>
        ${recentRows ? `
        <table class="tel-table" style="margin-top:8px">
          <tr><th>波次·阶段</th><th>耗时</th><th>最低血</th><th>受击</th><th>DPS</th><th>妖碑</th></tr>
          ${recentRows}
        </table>` : ''}
      </div>
    </details>
    <div class="modal-footer">
      ${settle?.practice ? '' : `<button class="btn" id="endMetaBtn" type="button" style="padding:9px 15px;font-size:13px">⚙️ 局外传承配置（💠${getMetaSave().legacyShards}）</button>`}
      <button class="btn gold" id="restartGo" type="button" style="padding:9px 22px;font-size:14px">${settle?.practice ? '返回开始页' : '🔁 再入秘境'}</button>
    </div>
  `);
    box.querySelector('#endRetrySaveBtn')?.addEventListener('click', () => retryPendingMetaSave());
    box.querySelector('#endExportBackupBtn')?.addEventListener('click', () => downloadSaveBackup(exportMetaSave()));
    box.querySelector('#endMetaBtn')?.addEventListener('click', () => deps.metaModal.openMetaLegacyModal({ context: 'settlement', returnTo: 'end' }));
    box.querySelector('#restartGo')?.addEventListener('click', () => {
      if (!settle?.practice) return startNewRun();
      startNewRun(undefined, false, { preRunSetup: true });
      showIntroModal();
      runtimeCtx.game.pendingModals.push({ type: 'starter' });
    });
    getEl('modalBackdrop').hidden = false;
  }

  return { showIntroModal, showEndModal };
}
