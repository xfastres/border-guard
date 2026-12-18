extends "res://domain/inventory.gd"

const HeroStats = preload("res://domain/hero_stats.gd")
var practice := false
var final_prep_left := -1.0
var waiting_final_rewards := false
var queue := []
var offers := []
var draft_history := []
var branch_drafts := {}
var shelf_prices := []
var shelf_wave := 0
var shelf_state := 0
var shelf_serial := 0
var w20_rerolls := 0
var offer_serial := 0
var battle_collected := false
var last_summary := ""

func new_game(seed_input: int):
	_read_meta()
	var clean = get_script().new()
	for prop in get_property_list():
		if (prop.usage & PROPERTY_USAGE_SCRIPT_VARIABLE) and prop.name not in ["meta","save_path","save_error","protected_save"]:
			set(prop.name,clean.get(prop.name))
	seed_value = seed_input
	run_id = "native_" + Crypto.new().generate_random_bytes(16).hex_encode()
	rng_state = seed_input & 0xffffffff
	_sync_pool()
	var prog = B.progression
	gold = prog.initialGold
	materials = prog.initialMaterials
	tokens = prog.initialTransferTokens
	base_hp = prog.initialHp
	hp = base_hp
	w20_aux = pick(B.w20Breakthrough.bossAuxPool).key
	w30_aux = pick(B.w30Boss.auxPool).key
	w22_theme = pick(B.wave.w22To24Themes.keys())
	reroll_cost = B.economy.rerollStart
	_roll_shop()
	choice = "starter"
	offers = prog.starterSkills.duplicate()
	offer_serial = 1

func stats() -> Dictionary:
	return HeroStats.calculate(self)

func xp_next() -> int:
	var p = B.progression
	return roundi(p.xpBase+mini(level,p.xpKnee)*p.xpEarlyPerLevel+maxi(0,level-p.xpKnee)*p.xpLatePerLevel)

func _heal(amount: float):
	hp = minf(stats().max_hp,hp+amount)

func _gain_xp(amount: int):
	xp += amount
	var p = B.progression
	while xp >= xp_next():
		xp -= xp_next()
		level += 1
		var even = level % 2 == 0
		base_hp += p.hpEvenLevelGain if even else p.hpOddLevelGain
		_heal(p.hpEvenLevelHeal if even else p.hpOddLevelHeal)
		if even: queue.append("skill")

func _pill(id: String):
	match id:
		"xp","rare_xp","epic_xp":
			_gain_xp(roundi(xp_next()*{"xp":.35,"rare_xp":.55,"epic_xp":.85}[id]))
			if id == "epic_xp": _heal(50)
		"heal","rare_heal","epic_vital":
			if id == "epic_vital": base_hp += 35
			_heal({"heal":65,"rare_heal":105,"epic_vital":130}[id])
			shield = minf({"heal":90,"rare_heal":110,"epic_vital":120}[id],shield+{"heal":25,"rare_heal":45,"epic_vital":60}[id])
		"temper","rare_temper","epic_temper","legend_temper":
			materials += {"temper":2,"rare_temper":4,"epic_temper":6,"legend_temper":9}[id]
			if id == "legend_temper": base_hp += 25
			_heal({"temper":25,"rare_temper":40,"epic_temper":55,"legend_temper":80}[id])
		"legend_ascend":
			base_hp += 45
			_gain_xp(xp_next())
			_heal(stats().max_hp)

func start_wave() -> bool:
	if phase != "prep" or not choice.is_empty() or not queue.is_empty() or skills.is_empty(): return false
	if wave == 20 and not preselect: preselect = route().get("direction","fire_chain_surge")
	phase = "battle"
	battle_collected = false
	final_prep_left = -1
	return true

func collect_battle(report: Dictionary):
	if phase != "battle" or battle_collected: return
	battle_collected = true
	_credit(report)

func collect_live(report: Dictionary) -> bool:
	if phase != "battle" or battle_collected or report.is_empty(): return false
	_credit(report)
	_next()
	return not choice.is_empty()

func _credit(report: Dictionary):
	hp = clampf(report.get("hp",hp),0,stats().max_hp)
	shield = maxf(0,report.get("shield",shield))
	gold += maxi(0,report.get("kill_gold",0))
	materials += maxi(0,report.get("kill_materials",0))
	_gain_xp(maxi(0,report.get("kill_xp",0)))
	var shrine = report.get("shrine_cleared",false)
	if shrine: shrines += 1
	if report.has("chest_types"):
		for kind in report.chest_types:
			if kind in ["boss_chest","shrine_chest","chest"]: queue.append(kind)
	else:
		for i in maxi(0,report.get("chest_count",0)):
			queue.append("boss_chest" if i==0 and wave%5==0 else ("shrine_chest" if shrine and i==int(wave%5==0) else "chest"))
	if report.get("perk_quality") in ["ren","di","tian"]: queue.append("perk_"+report.perk_quality)

func finish_wave(won: bool, kills: int):
	if phase != "battle": return
	total_kills += maxi(0,kills)
	if won and wave%5==0: boss_kills += 1
	if won:
		var e = B.economy
		var bonus = roundi(e.waveClearBase+wave*e.waveClearPerWave+(e.clearGreedBonus if stats().sets.get("greed",0)>=2 else 0))
		var interest = mini(e.interestCap,floori(gold*e.interestRate)) if perks.get("gold_power",0)>=1 else 0
		gold += bonus + interest
		_heal(B.progression.waveClearHeal)
		for band in B.endgameRefinement.waveClearMaterialsByBand:
			if wave >= band.from and wave <= band.to: materials += band.materials
		last_summary = "第%d波已清剿 · 赏金 +%d · 生命 +%d" % [wave,bonus+interest,B.progression.waveClearHeal]
	if not won or wave == 30:
		phase = "won" if won else "lost"
		choice = ""
		queue.clear()
		if not practice: _settle(won)
		return
	var cleared = wave
	wave += 1
	phase = "prep"
	reroll_cost = B.economy.rerollStart
	free_used = false
	if B.equipment.shopPricing.sameElemResetByStage and wave in [11,21]: elem_buys.clear()
	match cleared:
		10: queue.append("w10")
		15: tokens += 1
		20:
			w20_direction = preselect if preselect else route().get("direction","fire_chain_surge")
			base_hp += 60
			_heal(100)
			queue.append("w20")
		29: waiting_final_rewards = true
	_roll_shop()
	_next()

func _chest_rarity(kind: String, first: bool) -> String:
	if first and kind=="boss_chest": return "epic" if wave<=6 else "legend"
	if first and kind=="shrine_chest": return "rare" if wave<=6 else ("epic" if wave<=15 else "legend")
	var r = rnd()
	if kind == "boss_chest":
		if wave<=6: return "epic" if r<.30 else "rare"
		return "legend" if r<(.25 if wave<=15 else .45) else "epic"
	if kind == "shrine_chest":
		if wave<=6: return "rare" if r<.65 else "common"
		if wave<=11: return "epic" if r<.35 else "rare"
		if wave<=18: return "legend" if r<.20 else ("epic" if r<.75 else "rare")
		return "legend" if r<.35 else "epic"
	if wave<=5: return "rare" if r<.25 else "common"
	if wave<=10: return "epic" if r<.10 else ("rare" if r<.55 else "common")
	if wave<=18: return "epic" if r<.28 else ("rare" if r<.80 else "common")
	return "legend" if r<.15 else ("epic" if r<.65 else "rare")

func _chest_contents(kind: String) -> Array:
	var keys := []
	var fallback = ["rare","common"] if wave<=5 else (["epic","rare","common"] if wave<=10 else ["epic","rare","legend","common"])
	for i in 3:
		var rarity = _chest_rarity(kind,i==0)
		for desired in [rarity]+fallback:
			var pool = gear_pool.filter(func(k): return D.GEARS[k].rarity==desired and k not in keys)
			if not pool.is_empty():
				keys.append(_pick_element(pool,D.GEARS))
				break
	var high = .32 if kind=="boss_chest" else (.24 if kind=="shrine_chest" else .14)
	if wave>=21: high+=B.endgameRefinement.chestHighRarityAffixBonusW21Plus
	return keys.map(func(k): return _gear_instance(k,D.GEARS[k].rarity,high))

func _next():
	if choice or phase not in ["prep","battle"]: return
	while not queue.is_empty():
		choice = queue.pop_front()
		offer_serial += 1
		offers = []
		match choice:
			"skill":
				var pool = realm().skills.duplicate()
				for id in skills:
					if id not in pool: pool.append(id)
				pool = pool.filter(func(k): return skills.get(k,0) < 5)
				if starter in pool:
					rnd()
					offers.append(starter)
					pool.erase(starter)
				offers += sample(pool,B.progression.skillDraftSize-offers.size())
			"chest","shrine_chest","boss_chest":
				offers = _chest_contents(choice)
			"w10": offers = skills.keys()
			"w20": _draw_w20()
			"perk_ren","perk_di","perk_tian": offers = _perk_draft(choice.trim_prefix("perk_"))
		if not offers.is_empty(): return
		choice = ""
	if waiting_final_rewards and phase=="prep":
		waiting_final_rewards = false
		final_prep_left = B.progression.w29FinalPrepSeconds

func _draw_w20() -> bool:
	var pool := []
	for k in D.W20_ENHANCEMENTS:
		if w20_direction in D.W20_ENHANCEMENTS[k].directions: pool.append(k)
	var count = B.w20Breakthrough.groupSize
	if pool.size() < count*2+B.w20Breakthrough.minPoolBuffer: return false
	for group in draft_history.slice(maxi(0,draft_history.size()-2)):
		for k in group: pool.erase(k)
	if pool.size() < count: return false
	offers = sample(pool,count)
	draft_history.append(offers.duplicate())
	return true

func tick_final_prep(real_delta: float) -> bool:
	if phase != "prep" or final_prep_left < 0: return false
	final_prep_left = maxf(0,final_prep_left-maxf(0,real_delta))
	if final_prep_left > 0: return false
	return _launch_final()

func _launch_final() -> bool:
	if choice == "destiny": _claim_destiny(pick(offers),true)
	if choice in ["destiny","transfer","transfer_confirm","inventory","purchase"]: choice = ""
	transfer_draft.clear()
	phase = "battle"
	battle_collected = false
	final_prep_left = -1
	_next()
	return true

func _destiny_offer(cat: String, bet: int, rarity: String) -> Dictionary:
	var cfg = B.destinyGamble
	match cat:
		"gear":
			return _make_gear(rarity,{"common":.16,"rare":.16,"epic":.28,"legend":.42}[rarity])
		"pill":
			var p = pick(D.DESTINY_PILLS[rarity]).duplicate()
			p.type = "pill"
			return p
		"seal":
			var maxed = not seal.is_empty() and seal.star>=_seal_cap() and sub_seals.size()>=_sub_cap() and sub_seals.all(func(s): return s.star>=3)
			if not maxed:
				var kind = pick(D.ARTIFACTS.keys())
				var m = _matching({"kind":kind})
				if not m.is_empty() and m.star >= (_seal_cap() if m==seal else 3):
					var eligible := []
					for k in D.ARTIFACTS:
						m = _matching({"kind":k})
						if (m.is_empty() and (seal.is_empty() or sub_seals.size()<_sub_cap())) or (not m.is_empty() and m.star<(_seal_cap() if m==seal else 3)):
							eligible.append(k)
					kind = "" if eligible.is_empty() else pick(eligible)
				if kind: return _seal_item(kind,{"common":1,"rare":2,"epic":3,"legend":3}[rarity])
			var bonus = cfg.sealEssenceBonusByRarity[rarity]
			return {"type":"essence","name":"灵印淬魂晶","bonus":bonus,"desc":"主印伤害 +%d%%" % roundi(bonus*100)}
	var t = cfg.preciousThresholds
	var token_reward = bet>=t.transferToken and rnd()<cfg.specialSubPoolWeights.transferToken
	if bet>=t.destinyExclusive and not token_reward:
		var eligible := []
		var pool := []
		var blocked = destiny.keys().map(func(id): return D.DESTINY_ENHANCEMENTS[id].get("conflictGroup"))
		for id in D.DESTINY_ENHANCEMENTS:
			var spec = D.DESTINY_ENHANCEMENTS[id]
			if spec.rarity=="legend" and bet<t.legend: continue
			pool.append(id)
			if id in destiny or (spec.get("conflictGroup") and spec.conflictGroup in blocked): continue
			eligible.append(id)
		var drawn = pick(pool)
		if not eligible.is_empty():
			var spec = D.DESTINY_ENHANCEMENTS[drawn if drawn in eligible else pick(eligible)].duplicate()
			spec.type = "exclusive"
			return spec
		token_reward = true
	if token_reward:
		var count := 1
		for threshold in cfg.transferTokenYieldByBet:
			if bet >= threshold.minBet: count = threshold.count
		return {"type":"token","name":"转印符 ×%d" % count,"count":count,"desc":"用于装备词条转印"}
	var boon = D.DESTINY_SPECIAL_BOONS[pick(D.DESTINY_SPECIAL_BOONS.keys())].duplicate(true)
	boon.type = "boon"
	boon.rarity = rarity
	var details := []
	if boon.has("materialsByRarity"): details.append("锻材 +%d" % boon.materialsByRarity[rarity])
	if boon.has("shieldByRarity"): details.append("护盾 +%d" % boon.shieldByRarity[rarity])
	if boon.has("hpByRarity"): details.append("生命上限 +%d" % boon.hpByRarity[rarity])
	boon.desc = " · ".join(details)
	return boon

func _bet(amount: int):
	var cfg = B.destinyGamble
	gold -= amount
	gambles += 1
	if rnd()<cfg.emptyTribulationChance:
		var refund = floori(amount*.25) if _aux("aux_destiny_foresight") else 0
		gold += refund
		message = "天命空劫 · 押注%d金，返还%d金" % [amount,refund]
		return
	var t = cfg.preciousThresholds
	var band = "supreme" if amount>=t.legend else ("high" if amount>=t.epic else ("mid" if amount>=t.rare else "low"))
	choice = "destiny"
	offer_serial += 1
	offers = []
	var categories = cfg.categoryWeights.duplicate()
	var rolled := []
	for i in 3:
		var cat = weighted(categories)
		rolled.append(cat)
		if not cfg.allowDuplicateCategories: categories.erase(cat)
	for cat in rolled:
		offers.append(_destiny_offer(cat,amount,weighted(cfg.qualityChanceByBetBand[band])))

func _claim_destiny(item: Dictionary, store_only := false):
	match item.type:
		"gear": _store(item)
		"seal": _grant_seal(item,false,store_only)
		"pill": _pill(item.key)
		"token": tokens += item.count
		"essence": seal_essence = minf(B.destinyGamble.sealEssenceCap,seal_essence+item.bonus)
		"exclusive":
			destiny[item.key] = 1
			if item.key=="destiny_golden_temper": materials += 4
		"boon":
			if item.has("materialsByRarity"): materials += item.materialsByRarity[item.rarity]
			if item.has("hpByRarity"):
				base_hp += item.hpByRarity[item.rarity]
				_heal(70 if item.rarity=="rare" else 40)
			if item.has("shieldByRarity"):
				shield = minf(120,shield+item.shieldByRarity[item.rarity])
				_heal(35)
	message = "天命所得 · "+item.name

func _pick(i: int):
	var current = choice
	var item = offers[i]
	choice = ""
	match current:
		"starter","skill":
			if current == "starter": starter = item
			skills[item] = skills.get(item,0)+1
		"chest","boss_chest","shrine_chest": _store(item)
		"w10":
			w10_skill = item
			choice = "branch"
			offer_serial += 1
			if item not in branch_drafts: branch_drafts[item] = sample(D.W10_SKILL_BRANCHES[item],3)
			offers = branch_drafts[item]
		"branch":
			w10_branch = item.key
			base_hp += 40
			_heal(80)
		"w20": w20_enhancement = item
		"destiny": _claim_destiny(item)
		"perk_ren","perk_di","perk_tian":
			perks[item] = perks.get(item,0)+1
			if item=="blood_oath": base_hp += 80
			if item=="dao_fortune":
				if perks[item]==1: gold += 35
				_store(_make_gear("rare" if perks[item]==1 else "epic",.18))
	if not choice: _next()

func _offer_actions() -> Array:
	var result := []
	for i in offers.size():
		var item = offers[i]
		var label: String
		var detail: String
		match choice:
			"starter","skill","w10":
				var spec = D.HERO_SKILLS[item]
				var lv = clampi(skills.get(item,0)+(0 if choice=="w10" else 1),1,5)
				label = "%s · Lv.%d" % [spec.name,lv]
				detail = spec.descriptions[lv-1]
				if choice == "starter": detail += " · "+D.BUILD_ROUTES[D.SKILL_BUILD_KEYS[item]].name
			"w20":
				label = D.W20_ENHANCEMENTS[item].name
				detail = D.W20_ENHANCEMENTS[item].desc
			"branch":
				label = item.name
				detail = item.desc
			"perk_ren","perk_di","perk_tian":
				label = D.PERKS[item].name
				detail = D.PERKS[item].d2 if perks.has(item) else D.PERKS[item].d1
			_:
				label = gear_label(item)
				detail = item_text(item) if item.type in ["gear","seal"] else item.get("desc","")
		result.append(row("pick/%d/%d" % [offer_serial,i],label,detail,true,"destiny" if choice=="destiny" else "build"))
	if choice=="w20":
		var cost = B.w20Breakthrough.rerollBaseCost+w20_rerolls*B.w20Breakthrough.rerollStep
		result.append(row("redraw","重抽强化 · %d锻材" % cost,"排除最近两组候选",materials>=cost))
	if choice=="starter" and not practice: result += _meta_actions()
	if choice=="branch": result.append(row("back_w10","返回选择神通","保留已揭晓的分支"))
	if choice=="destiny" and final_prep_left>=0: result.append(row("launch_random","随机领取并进入终战","将未领取的灵印安全放入背包或暂存箱",true,"destiny"))
	return result

func actions() -> Array:
	if phase=="battle": return _offer_actions() if choice else []
	if phase!="prep": return []
	match choice:
		"inventory": return _inspect_actions()
		"transfer": return _transfer_actions()
		"transfer_confirm":
			var target = transfer_draft.item
			var source = transfer_item.affixes[transfer_slot]
			var old = target.affixes[transfer_draft.slot]
			var note = "%s → %s · %s · %d金 / %d符" % [transfer_item.name,target.name,D.GEAR_AFFIXES[source.id].name,transfer_draft.gold,transfer_draft.tokens]
			if old: note += "，覆盖" + D.GEAR_AFFIXES[old.id].name
			return [row("commit_transfer","确认转印",note,gold>=transfer_draft.gold and tokens>=transfer_draft.tokens,"gear"),row("cancel","取消转印","保留原词条与资源",true,"gear")]
		"purchase":
			var item = shop[buy_index]
			return [row("pay","确认购入 · %d金" % item.cost,gear_label(item.item),_can_buy(item),"shop"),row("cancel","取消购买","保留金币",true,"shop")]
		"": pass
		_: return _offer_actions()
	var result = _shop_actions() + _gear_actions()
	if shelf_wave != wave: _restock_shelf()
	for bet in shelf_prices:
		var t = B.destinyGamble.preciousThresholds
		var label = "鎏金天匣" if bet>=t.legend else ("紫玉宝匣" if bet>=t.epic else ("青玉宝匣" if bet>=t.rare else "行旅木匣"))
		result.append(row("box/%d/%d" % [shelf_serial,bet],"%s · %d金" % [label,bet],"空劫概率%d%% · 成功后从三件奖励择一" % roundi(100*B.destinyGamble.emptyTribulationChance),gold>=bet,"destiny"))
	result.append(row("restock","更换宝匣","免费更换三件宝匣，不消耗开匣机会",true,"destiny"))
	if wave >= B.w20Breakthrough.preselectOpenWave and wave <= 20:
		for id in D.W20_DIRECTIONS:
			var spec = D.W20_DIRECTIONS[id]
			result.append(row("direction/"+id,("已预选 · " if preselect==id else "二破预选 · ")+spec.name,spec.baseDesc,preselect!=id))
	return result

func act(id: String) -> bool:
	if id.begins_with("bet/"):
		var value = id.trim_prefix("bet/")
		return place_bet(int(value)) if value.is_valid_int() else false
	if phase not in ["prep","battle"]: return false
	if not actions().any(func(a): return a.id==id and a.enabled): return false
	var parts = id.split("/")
	match parts[0]:
		"pick": _pick(int(parts[2]))
		"meta": _meta_act(int(parts[1]),parts[2])
		"cancel":
			transfer_draft.clear()
			choice = ""
		"direction": preselect = parts[1]
		"redraw":
			var cost = B.w20Breakthrough.rerollBaseCost+w20_rerolls*B.w20Breakthrough.rerollStep
			if not _draw_w20(): return false
			materials -= cost
			w20_rerolls += 1
			offer_serial += 1
		"box": return place_bet(int(parts[2]))
		"restock": _restock_shelf()
		"back_w10":
			choice = "w10"
			offer_serial += 1
			offers = skills.keys()
		"launch_random": return _launch_final()
		_:
			if not _inventory_act(parts): return false
	hp = minf(hp,stats().max_hp)
	_next()
	return true

func status_text() -> String:
	var s = stats()
	var title = {"starter":"选择起手神通","skill":"升级 · 领悟神通","w10":"一破 · 选择已学神通","branch":"一破 · 选择形态","w20":"二破 · 选择强化","destiny":"天命 · 领取一件奖励","purchase":"确认购买","inventory":"装备管理","transfer":"转印目标","chest":"构装备选","shrine_chest":"妖碑宝箱","boss_chest":"首领宝箱"}.get(choice,"")
	var text = "%s Lv.%d · %d/%d 生命 · %d金 · %d锻材 · %d转印符" % [realm().name,level,ceili(hp),s.max_hp,gold,materials,tokens]
	if starter: text += "\n%s · %s · 装备 %d/4" % [D.HERO_SKILLS[starter].name,seal.name+" %d★" % seal.star if seal else "主印未铭刻",gear.size()]
	if title: text += "\n"+title
	elif message: text += "\n"+message
	if phase in ["won","lost"]: text += "\n本局击破 %d · 传承碎片 +%d" % [total_kills,granted_shards]
	if save_error: text += "\n"+save_error
	return text

func build_text() -> String:
	var lines := []
	var s = stats()
	lines.append("%s · 修为 %d/%d · 传承碎片 %d" % [realm().name,xp,xp_next(),meta.legacyShards])
	lines.append("神通伤害 ×%.2f · 攻速 ×%.2f · 暴击 %.0f%% · 暴伤 ×%.2f · 移速 %.2f" % [s.skill_dmg_mult,s.aspd,s.crit*100,s.crit_dmg,s.move_speed])
	if not seal.is_empty():
		var ss = s.seal_stats
		lines.append("主印 · %s · 伤害 %d · 冷却 %.2f 秒 · 范围 %.1f" % [gear_label(seal),ss.dmg,ss.cd,ss.range])
	for id in skills: lines.append("%s Lv.%d · %s" % [D.HERO_SKILLS[id].name,skills[id],D.HERO_SKILLS[id].descriptions[skills[id]-1]])
	if w10_branch:
		for branch in D.W10_SKILL_BRANCHES[w10_skill]:
			if branch.key == w10_branch: lines.append(branch.name+" · "+branch.desc)
	if w20_direction: lines.append(D.W20_DIRECTIONS[w20_direction].name+" · "+D.W20_DIRECTIONS[w20_direction].baseDesc)
	if w20_enhancement: lines.append(D.W20_ENHANCEMENTS[w20_enhancement].name+" · "+D.W20_ENHANCEMENTS[w20_enhancement].desc)
	for g in gear:
		lines.append(gear_label(g)+" · "+item_text(g))
		for affix in g.affixes:
			if affix:
				var spec = D.GEAR_AFFIXES[affix.id]
				lines.append("　%s · %s" % [spec.name,spec.descriptions[affix.tier-1]])
	for sub in sub_seals: lines.append("辅印 · "+gear_label(sub))
	for id in s.combos: lines.append(D.COMBOS[id].name+" · "+D.COMBOS[id].desc)
	for spec in D.GEAR_SYNERGIES:
		if spec.id in s.synergies: lines.append(spec.name+" · "+spec.desc)
	for id in s.sets:
		if s.sets[id]>=2:
			var spec = D.GEAR_SETS[id]
			lines.append(spec.name+" · "+(spec.d3 if s.sets[id]>=3 else spec.d2))
	for spec in D.DUAL_RESONANCES:
		if spec.key in s.dual_resonances: lines.append(spec.name+" · "+spec.desc)
	for id in perks:
		var spec = D.PERKS[id]
		lines.append(spec.name+" · "+(spec.d2 if perks[id]>=2 else spec.d1))
	for id in destiny: lines.append(D.DESTINY_ENHANCEMENTS[id].name+" · "+D.DESTINY_ENHANCEMENTS[id].desc)
	if wave>=19 and wave<=20:
		lines.append("W20 · "+B.w20Breakthrough.bossCore.name+" · "+_boss_intel(B.w20Breakthrough.bossAuxPool,w20_aux))
	if wave>=29:
		lines.append("W30 · "+B.w30Boss.core.name+" · "+_boss_intel(B.w30Boss.auxPool,w30_aux))
	return "\n".join(lines)

func _boss_intel(pool: Array, key: String) -> String:
	for spec in pool:
		if spec.key == key: return spec.name+" · "+spec.desc
	return ""

func _take_perk(pool: Array, drawn: Array) -> bool:
	var eligible = pool.filter(func(k): return k not in drawn)
	if eligible.is_empty(): return false
	drawn.append(pick(eligible))
	return true

func _perk_draft(quality: String) -> Array:
	var available = D.PERKS.keys().filter(func(k): return perks.get(k,0) < 2)
	var owned = available.filter(func(k): return perks.get(k,0)==1)
	var common = available.filter(func(k): return D.PERKS[k].rarity=="common")
	var rare = available.filter(func(k): return D.PERKS[k].rarity=="rare")
	var epic = available.filter(func(k): return D.PERKS[k].rarity=="epic")
	var drawn := []
	if quality=="tian":
		_take_perk(epic,drawn)
		_take_perk(epic,drawn)
		if not owned.is_empty() and rnd()<.8: _take_perk(owned,drawn)
		while drawn.size()<6:
			var r = rnd()
			if r<.38 and _take_perk(epic,drawn): continue
			if r<.8 and _take_perk(rare,drawn): continue
			if not _take_perk(available,drawn): break
	elif quality=="di":
		_take_perk(rare,drawn)
		_take_perk(rare,drawn)
		if rnd()<.15: _take_perk(epic,drawn)
		if not owned.is_empty() and rnd()<.65: _take_perk(owned,drawn)
		while drawn.size()<4:
			if rnd()<.55 and _take_perk(rare,drawn): continue
			if not _take_perk(common,drawn) and not _take_perk(available,drawn): break
	else:
		if not owned.is_empty() and rnd()<.45: _take_perk(owned.filter(func(k): return k not in epic),drawn)
		while drawn.size()<3:
			if rnd()<.20 and _take_perk(rare,drawn): continue
			if not _take_perk(common,drawn) and not _take_perk(rare,drawn) and not _take_perk(available,drawn): break
	return drawn

func place_bet(amount: int) -> bool:
	if phase!="prep" or choice or amount<B.destinyGamble.minBet or amount>gold: return false
	_bet(amount)
	return true

func _restock_shelf():
	# Browsing uses its own seeded stream. It never changes the next loot or combat roll.
	if shelf_wave != wave:
		shelf_state = (seed_value ^ (wave*7331)) & 0xffffffff
		shelf_wave = wave
		shelf_prices.clear()
	var game_state = rng_state
	rng_state = shelf_state
	var minimum = B.destinyGamble.minBet
	var pool = B.destinyGamble.betQuickPresets.filter(func(price): return price>minimum)
	var first = pick(pool.filter(func(price): return price not in shelf_prices))
	var second = pick(pool.filter(func(price): return price!=first))
	shelf_prices = [minimum,first,second]
	shelf_prices.sort()
	shelf_serial += 1
	shelf_state = rng_state
	rng_state = game_state
