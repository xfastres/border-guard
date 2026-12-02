extends RefCounted

const D = preload("res://domain/catalog.gd")
const B = D.BALANCE

static func _add(mods: Dictionary, key: String, value: float):
	match key:
		"slowOnHit": mods[key] = minf(.65,maxf(mods.get(key,0),value))
		"fireMarkChance": mods[key] = minf(.98,maxf(mods.get(key,0),value))
		"chainProc": mods[key] = minf(.8,mods.get(key,0)+value)
		"dmgReduce": mods[key] = minf(.35,mods.get(key,0)+value)
		"bonusGoldChance": mods[key] = minf(.85,mods.get(key,0)+value)
		_: mods[key] = mods.get(key,0) + value

static func calculate(c) -> Dictionary:
	var gm := {}
	var affixes := {}
	var sets := {}
	var syn := {"fire":0,"frost":0,"thunder":0,"wind":0,"holy":0}
	if not c.seal.is_empty():
		syn[c.seal.elem] += 4 if c.seal.star >= 5 else (2 if c.seal.star >= 3 else 1)
	var sub := {}
	for s in c.sub_seals:
		syn[s.elem] += 2 if s.star >= 3 else 1
		sub[s.elem] = s.star
	for g in c.gear:
		var spec = D.GEARS[g.key]
		syn[spec.elem] += 1
		if spec.get("set"): sets[spec.set] = sets.get(spec.set,0) + 1
	var p = c.perks
	var enhance = B.equipment.materialEnhance
	var tempers := 0
	for g in c.gear:
		var spec = D.GEARS[g.key]
		var base = B.equipment.sourceStages[g.sourceStage-1].baseStatMult * (1 + g.enhanceLv * enhance.baseStatStepPerLv)
		if p.get("dao_fortune",0) >= 2: base *= 1.25
		if sets.get("greed",0) >= 3: base *= 1.15
		for key in spec.mod:
			var val = spec.mod[key]
			_add(gm,key,val if key=="extraShot" or val < 0 else val*base)
		for a in g.affixes:
			if not a: continue
			affixes[a.id] = affixes.get(a.id,0) + 1
			var mods = D.GEAR_AFFIXES[a.id].mods[clampi(a.tier-1,0,6)]
			for k in mods:
				var v = mods[k]
				if k not in ["flatHp","frostShieldCapBonus","burnKillHeal","slowOnHit","fireMarkChance","chainProc","dmgReduce","bonusGoldChance"]:
					v *= 1 + g.enhanceLv * enhance.affixTierStepPerLv * .5
				_add(gm,k,v)
		if g.enhanceLv >= 2 and c.destiny.has("destiny_golden_temper"): tempers += 1
	gm.extraShot = mini(B.combat.extraShotCap,roundi(gm.get("extraShot",0)))
	for key in ["bonusGold","flatHp","frostShieldCapBonus","burnKillHeal"]:
		gm[key] = roundi(gm.get(key,0))
	var synergies := []
	var complete_chains := []
	var pairs := {}
	for synergy in D.GEAR_SYNERGIES:
		if not synergy.req.all(func(k): return k in affixes): continue
		if synergy.tier == 3:
			complete_chains.append(synergy.chain)
			synergies.append(synergy.id)
		else:
			var group = synergy.get("conflictGroup",synergy.id)
			if group not in pairs or pairs[group].priority < synergy.priority: pairs[group] = synergy
	for pair in pairs.values():
		if pair.chain not in complete_chains: synergies.append(pair.id)
	var combos := {}
	for spec in D.COMBOS.values():
		var sum := 0
		for k in spec.req: sum += int(c.skills.get(k,0))
		if c.realm().comboTier >= spec.realm and sum >= 3 and spec.req.all(func(k): return c.skills.get(k,0) >= 1):
			combos[spec.key] = true
	var duals := []
	for r in D.DUAL_RESONANCES:
		var second = r.req[1]
		if syn[r.req[0]] >= 2 and (syn.get(second,0) >= 2 or (second == "_any" and ["fire","frost","thunder","wind"].any(func(k): return syn[k]>=2))):
			duals.append(r.key)
	var hp_max = maxi(60,roundi((c.base_hp + roundi(gm.get("flatHp",0)) + (90 if c.destiny.has("destiny_aegis_bulwark") else 0))*maxf(.4,1+gm.get("hpPct",0))))
	var blood = p.get("blood_oath",0)
	var lost = floori(clampf(1-c.hp/hp_max,0,1)*10)
	var gold_level = p.get("gold_power",0)
	var oc = p.get("artifact_overclock",0)
	var berk = c.skills.get("berserk",0)
	var greed_cap = .45 if sets.get("greed",0)>=3 else .28
	var greed_stacks = floori(c.gold/40.0) if sets.get("greed",0)>=2 else 0
	var holy_aura = D.ARTIFACTS.holy.stars[c.seal.star-1].get("auraAspd",0) if c.seal.get("kind")=="holy" else 0
	var speed = maxf(.5,1+gm.get("aspd",0)+berk*.18+holy_aura+(.25 if syn.wind>=2 else 0)+(.35 if blood>=2 and c.hp<=hp_max*.5 else 0)+minf(greed_cap,greed_stacks*.04)+tempers*.05)
	speed = minf(speed,B.combat.attackSpeedSoftCap)+maxf(0,speed-B.combat.attackSpeedSoftCap)*B.combat.attackSpeedOverflowScale
	var gdmg = gm.get("dmgPct",0)
	var damage = 1 + minf(gdmg,B.combat.gearDamageSoftCap)+maxf(0,gdmg-B.combat.gearDamageSoftCap)*B.combat.gearDamageOverflowScale
	damage += (c.level-1)*B.progression.heroDmgPerLevel+c.realm().dmgBonus+tempers*.07
	if c.shield > 0: damage += gm.get("shieldedDmgPct",0)
	if blood: damage += lost*(.18 if blood>=2 else .12)
	if gold_level: damage += minf(.63 if gold_level>=2 else .42,floori(c.gold/50.0)*(.09 if gold_level>=2 else .06))
	if oc: damage += c.seal.get("star",0)*.08
	var mastery = p.get("mono_mastery",0)
	var mono = (mastery==1 and c.skills.size()<=2) or (mastery>=2 and c.skills.size()<=3)
	var crown = c.destiny.has("destiny_resonance_crown")
	var skill_damage = damage*(1.16 if crown else 1)
	if mono: skill_damage *= 1.55 if mastery>=2 else 1.30
	var crit_perk = p.get("crit_surge",0)
	var crit = B.progression.heroBaseCrit+gm.get("crit",0)+berk*.08+(.15 if syn.holy>=2 else 0)
	if sub.has("holy"): crit += D.SUB_SEAL_RESONANCE.holy.crit[sub.holy-1]
	crit += [.0,.15,.25][crit_perk]+[0,0,.12,.20][mini(sets.get("sword",0),3)]
	var crit_dmg = (2.2 if syn.holy>=4 else B.progression.heroBaseCritMultiplier)+gm.get("critDmg",0)
	if c.seal.get("kind")=="holy" and c.seal.get("route")=="mastery": crit_dmg += .2
	if "holy_omni" in duals: crit_dmg += .25
	if p.get("sword_rain",0)>=2: crit_dmg += .6
	if crown: crit_dmg += .25
	if crit_perk: crit_dmg += maxf(0,crit-1)*(3 if crit_perk==2 else 2)*B.combat.critOverflowScale
	var move = 1+gm.get("movePct",0)+minf(greed_cap,greed_stacks*.03)+[0,.2,.3][p.get("wind_gale",0)]
	if c.shield>0: move+=gm.get("shieldedMovePct",0)
	if "wind_frost" in duals: move+=.15
	var range_mult = maxf(.65,1+gm.get("rangePct",0))
	var effective_seal := {}
	if not c.seal.is_empty():
		var kind = c.seal.kind
		var base = D.ARTIFACTS[kind].stars[c.seal.star-1]
		var route = c.seal.get("route","") if c.seal.star>=3 else ""
		var fire_bonus = D.SUB_SEAL_RESONANCE.fire.dmgBonus[sub.fire-1] if sub.has("fire") else 0
		var wind_cd = D.SUB_SEAL_RESONANCE.wind.cdRed[sub.wind-1] if sub.has("wind") else 0
		var frost_slow = D.SUB_SEAL_RESONANCE.frost.slow[sub.frost-1] if sub.has("frost") else 0
		var fire_burn = D.SUB_SEAL_RESONANCE.fire.burn[sub.fire-1] if sub.has("fire") else 0
		var cd_route = .92 if route=="standard" else (.90 if kind=="wind" and route=="mastery" else 1.0)
		var dmg = base.dmg*damage*(1.35 if kind=="fire" and syn.fire>=2 else 1.0)*(1+fire_bonus)*(1+c.seal_essence)*(1.18 if route=="standard" else 1.0)
		var ext = gm.extraShot+int(oc>=2)
		var splash = (base.get("splash",0)+gm.get("splashBonus",0))*(1.3 if oc>=2 else 1.0)*(1.28 if "wind_fire" in duals else 1.0)*(1.25 if route=="mastery" and kind=="fire" else 1.0)
		effective_seal = {"dmg":maxi(5,roundi(dmg)), "cd":maxf(.16,base.cd*(1-wind_cd)*cd_route*(.86 if crown else 1.0)*(.75 if oc>=1 else 1.0)/speed),
			"range":snappedf(base.range*range_mult*(1.3 if oc>=2 else 1.0),.01), "shots":base.get("shots",1)+ext+int(route=="mastery" and kind=="wind"),
			"chains":base.get("chains",0)+ext+(2 if syn.thunder>=2 else 0)+(2 if route=="mastery" and kind=="thunder" else 0),
			"splash":splash,"pierce":base.get("pierce",0)+(2 if route=="mastery" and kind=="wind" else 0),"beams":base.get("beams",2)+ext+int(route=="mastery" and kind=="holy"),
			"slow":maxf(base.get("slow",0),maxf(gm.get("slowOnHit",0),frost_slow)), "slowDur":base.get("slowDur",2.2 if gm.get("slowOnHit",0) or frost_slow else 0),
			"burn":maxf(base.get("burn",0),fire_burn),"route":route}
	return {"hp":minf(c.hp,hp_max),"max_hp":hp_max,"shield":c.shield,"level":c.level,"seed":c.seed_value,
		"dmg_mult":damage,"skill_dmg_mult":skill_damage,"aspd":speed,"crit":minf(1,crit),"crit_dmg":minf(B.combat.critDamageCap,crit_dmg),
		"move_speed":(B.progression.heroBaseMove+berk*B.progression.heroMovePerBerserkLv)*move,"range_mult":range_mult,"skill_range_mult":range_mult*((1.15 if mastery>=2 else 1.08) if mono else 1.0),
		"skill_cd_mult":c.realm().cdMult*(.8 if mono and mastery>=2 else 1),"lifesteal":gm.get("lifesteal",0)+berk*2+(lost*2 if blood else 0),
		"damage_reduce":gm.get("dmgReduce",0),"regen":B.combat.holyRegen if syn.holy>=2 else 0,"magnet":2.9+berk*.85+gm.get("rangePct",0)*2+(.8 if c.loadout.main=="main_wind" else 0),
		"skills":c.skills.duplicate(),"perks":p.duplicate(),"seal":c.seal.duplicate(),"sub_seals":c.sub_seals.duplicate(true),"seal_essence":c.seal_essence,
		"combos":combos,"synergies":synergies,"dual_resonances":duals,"elements":syn,"sets":sets,"gm":gm,
		"gear":c.gear.duplicate(true),"affixes":affixes,"seal_stats":effective_seal,"w10_branch":c.w10_branch,"w10_skill":c.w10_skill,"w20_direction":c.w20_direction,
		"w20_enhancement":c.w20_enhancement,"destiny":c.destiny.duplicate(),"w20_aux":c.w20_aux,"w30_aux":c.w30_aux,
		"w22_theme":c.w22_theme,"meta_main":c.loadout.main,"meta_aux":c.loadout.aux.duplicate()}
