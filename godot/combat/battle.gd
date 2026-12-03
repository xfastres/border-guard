extends RefCounted

const Data = preload("combat_data.gd")
const WavePlan = preload("wave_plan.gd")
const Foes = preload("enemy_ai.gd")
const Hero = preload("hero_attacks.gd")
const Elements = preload("elemental_hooks.gd")
const UNIT = 32.0
const SIZE = Vector2(960, 600)
const SLICE_SWEEP_HALF_ANGLE := PI * 0.30
const BOSS_COLOR = Color("#ff606e")
const HERO_COLOR = Color("#a1ffe1")

var plan = WavePlan.new()
var attacks = Hero.new()
var elemental = Elements.new()
var wave: int
var wave_duration: float
var stats: Dictionary
var enemies: Array = []
var effects: Array = []
var hero_pos := SIZE / 2
var facing := Vector2.RIGHT
var hp: float
var max_hp: float
var shield: float
var shield_timer: float
var dash_cd: float
var ult_cd: float
var ult_timer: float
var invuln: float
var armor_break: float
var result := ""
var elapsed := 0.0
var kills := 0
var kill_gold := 0
var kill_xp := 0
var kill_materials := 0
var chest_count := 0
var chest_types: Array = []
var shrine_cleared := false
var signature_phase := ""
var safe_pos := Vector2.ZERO
var fatal_source := ""
var damage_dealt := 0.0
var damage_taken := 0.0
var _normal_gold := 0
var _elite_chest := false
var _spawn_cursor := 0
var _next_id := 1
var _direction := Vector2.ZERO
var _goal := Vector2.INF
var _harvest := -1.0
var _revived := false
var _leech_window := 0
var _leech_used := 0.0
var _speed_band := 1.0
var _damage_band := 1.0
var _claimed_gold := 0
var _claimed_xp := 0
var _claimed_materials := 0
var _claimed_chests := 0
var _missiles := 0
var _thorns_at := 0.0
var _deflect_ready := true
var _greed_gold := 0
var _holy_regen_at := 1.0
var _bulwark_at := 8.0
var _gale_until := 0.0
var tactical_until := -1.0
var visual_slice := false

func begin(w: int, attributes: Dictionary, seed_value: int) -> void:
	tactical_until=-1
	wave = clampi(w, 1, 30)
	stats = attributes.duplicate(true)
	max_hp = maxf(1, stats.get("max_hp", Data.Catalog.BALANCE.progression.initialHp))
	hp = clampf(stats.get("hp", max_hp), 0, max_hp)
	shield = stats.get("shield", 0)
	shield_timer = stats.get("shield_timer", 3.5 if shield > 0 else 0)
	hero_pos = stats.get("hero_pos", SIZE / 2)
	hero_pos = bound(hero_pos, 1.2)
	facing = Vector2.RIGHT
	invuln = 0
	armor_break = 0
	dash_cd = stats.get("dash_cd", 0)
	ult_cd = stats.get("ult_cd", 0)
	ult_timer = stats.get("ult_timer", 0)
	elapsed = 0
	result = ""
	kills = 0
	kill_gold = 0
	kill_xp = 0
	kill_materials = 0
	chest_count = 0
	chest_types.clear()
	_claimed_gold = 0
	_claimed_xp = 0
	_claimed_materials = 0
	_claimed_chests = 0
	_missiles = 0
	_thorns_at=0
	_deflect_ready=true
	_greed_gold=0
	_holy_regen_at=1
	_bulwark_at=8
	_gale_until=0
	_normal_gold = 0
	_elite_chest = false
	_spawn_cursor = 0
	_next_id = 1
	_harvest = -1
	_direction = Vector2.ZERO
	_goal = Vector2.INF
	_revived = false
	_leech_window = 0
	_leech_used = 0
	damage_taken = 0
	damage_dealt = 0
	fatal_source = ""
	signature_phase = "opening" if wave == 30 else ""
	shrine_cleared = false
	enemies.clear()
	effects.clear()
	attacks.reset()
	elemental=Elements.new()
	plan.build(wave, seed_value, str(stats.get("w22_theme", "mobile_rush")))
	wave_duration = plan.duration
	for band in Data.WAVE.enemySpeedBands:
		if wave >= band.from:
			_speed_band = band.mult
	_damage_band = (1 + (wave - 1) * Data.WAVE.enemyDamageGrowthPerWave) * Data.WAVE.pressure[wave-1]
	if wave >= Data.WAVE.enemyDamageLateStart:
		_damage_band *= pow(Data.WAVE.enemyDamageLateGrowth, wave - Data.WAVE.enemyDamageLateStart + 1)
	if wave in [3, 7, 12, 17, 23, 27]:
		var angle: float = plan.roll() * TAU
		var distance: float = 10 + plan.roll() * 3.5
		var shrine := fx("shrine", bound(hero_pos + Vector2.from_angle(angle) * distance * UNIT, 3.2), 1.45, Color("#fb5b73"), INF)
		shrine.charge = 0.0

func report() -> Dictionary:
	return {"wave":wave, "kills":kills, "kill_gold":kill_gold-_claimed_gold, "kill_xp":kill_xp-_claimed_xp, "kill_materials":kill_materials-_claimed_materials,
		"chest_count":chest_count-_claimed_chests, "chest_types":chest_types.slice(_claimed_chests), "shrine_cleared":shrine_cleared, "hp":hp, "shield":shield,
		"dash_cd":dash_cd, "ult_cd":ult_cd, "elapsed":elapsed, "damage_dealt":damage_dealt,
		"damage_taken":damage_taken, "fatal_source":fatal_source, "result":result}

func take_live_rewards() -> Dictionary:
	if kill_gold==_claimed_gold and kill_xp==_claimed_xp and kill_materials==_claimed_materials and chest_count==_claimed_chests:
		return {}
	var delta := {"kill_gold":kill_gold-_claimed_gold, "kill_xp":kill_xp-_claimed_xp, "kill_materials":kill_materials-_claimed_materials,
		"chest_count":chest_count-_claimed_chests,"chest_types":chest_types.slice(_claimed_chests),"hp":hp,"shield":shield}
	_claimed_gold=kill_gold
	_claimed_xp=kill_xp
	_claimed_materials=kill_materials
	_claimed_chests=chest_count
	return delta

func apply_stats(attributes: Dictionary) -> void:
	stats=attributes.duplicate(true)
	max_hp=maxf(1,stats.get("max_hp",max_hp))
	hp=clampf(stats.get("hp",hp),0,max_hp)
	shield=maxf(0,stats.get("shield",shield))

func bound(point: Vector2, margin: float = 0.8) -> Vector2:
	return point.clamp(Vector2.ONE * margin * UNIT, SIZE - Vector2.ONE * margin * UNIT)

func move(direction: Vector2) -> void:
	_direction = direction.limit_length()
	if not _direction.is_zero_approx():
		_goal = Vector2.INF
		facing = _direction.normalized()

func set_goal(point: Vector2) -> void:
	_goal = bound(point, 1.2)

func set_movement(direction: Vector2) -> void:
	move(direction)

func move_to(point: Vector2) -> void:
	set_goal(point)

func perk(key: String) -> int:
	return int(stats.get("perks", {}).get(key, 0))

func grant_shield(value: float, seconds: float = 4.0, additive: bool = false) -> void:
	shield = shield + value if additive else maxf(shield, value)
	shield_timer = maxf(shield_timer, seconds)

func dash() -> bool:
	if dash_cd > 0 or result != "" or _harvest >= 0:
		return false
	var from := hero_pos
	var dir := facing if _goal == Vector2.INF else hero_pos.direction_to(_goal)
	if dir.is_zero_approx():
		dir = Vector2.RIGHT
	hero_pos = bound(hero_pos + dir * 3.8 * UNIT, 1.2)
	facing = dir
	var aux: Array=stats.get("meta_aux",[])
	var cadence:bool="aux_dash_cadence" in aux
	var had_frost:bool=elemental.frost_active and shield>0
	invuln = 0.6+(0.06 if cadence else 0.0)
	grant_shield(35, 3.5)
	dash_cd = (4.2-(0.35 if cadence else 0.0))*[1.0, 0.75, 0.55][clampi(perk("wind_gale"),0,2)]/(1+maxf(0,stats.get("gm",{}).get("aspd",0))*0.6)
	if perk("wind_gale")>0 or stats.get("meta_main","")=="main_wind":
		_gale_until=elapsed+(2.0 if perk("wind_gale")>0 else 1.4)
	if stats.get("w20_direction","") == "breaker_momentum":
		dash_cd *= 0.8
	if stats.get("w20_enhancement","") == "w20_shared_tactical_surge":
		dash_cd *= 0.75
		tactical_until = elapsed + 2.5
	if "destiny_phantom_stride" in stats.get("destiny",{}):
		dash_cd *= 0.82
	for i in 3:
		var center := from.lerp(hero_pos, i * 0.5)
		fx("ring", center, 1.45, Color("#ff8f52"), 0.3)
		for e in enemies:
			if e.hp > 0 and center.distance_squared_to(e.pos) <= pow(1.55*UNIT,2):
				if stats.get("w20_enhancement","")=="w20_fire_dash_detonator":
					elemental.mark(self,e,2,5)
				if "destiny_phantom_stride" in stats.get("destiny",{}):
					elemental.mark(self,e)
					e.slow=maxf(e.slow,.4)
					e.slow_time=maxf(e.slow_time,2.8)
				attack(e, 32 * stats.get("dmg_mult",1), "dash")
	if stats.get("w20_enhancement","")=="w20_fire_dash_detonator":
		for e in nearby(hero_pos,3.2):
			if e.get("mark",0)>0:
				elemental.detonate(self,e,"fire_detonate_trio" in stats.get("synergies",[]),true,1.15,2)
	line(from, hero_pos, Color("#ffb567"))
	if had_frost and (elemental._frost_tier(self)==3 or stats.get("w20_direction","")=="frost_bastion_counter") and elapsed>=elemental.pulse_cd:
		elemental.pulse_cd=elapsed+Data.Catalog.BALANCE.equipment.synergyCombat.frostTrioActivePulseCd
		elemental.pulse(self,3.25,46)
		if stats.get("w20_enhancement","")=="w20_frost_dash_ring":
			elemental.frost_shield(self,24,5)
			attacks._field(self,hero_pos,2.25,2.8,32*stats.get("skill_dmg_mult",1),"nova")
	attacks.after_dash(self, dir)
	return true

func overdrive() -> bool:
	if ult_cd > 0 or result != "" or _harvest >= 0:
		return false
	ult_timer = 8 if perk("ult_engine") >= 2 else 5
	ult_cd = 18
	fx("ring", hero_pos, 4.5, Color("#ffe478"), 0.6)
	if "destiny_overdrive_nova" in stats.get("destiny",{}):
		ult_cd *= 0.78
		grant_shield(45, 6)
		for e in nearby(hero_pos, 4.6):
			attack(e, 78 * stats.get("skill_dmg_mult",1), "nova")
	attacks.after_overdrive(self)
	return true

func spawn(kind: String, side: String, scale: float, point: Vector2 = Vector2.INF) -> Dictionary:
	if enemies.size() >= 145:
		return {}
	var spec: Dictionary = Data.FOES[kind]
	if point == Vector2.INF:
		var j: float = plan.roll() * 2 - 1
		var reach := Vector2(11.5, 8.5) * UNIT
		var offset := Vector2(-reach.x, j*reach.y)
		match side:
			"east": offset.x = reach.x
			"south": offset = Vector2(j*reach.x, reach.y)
			"north": offset = Vector2(j*reach.x, -reach.y)
		point = hero_pos + offset
		if point.x < 0.8*UNIT or point.x > SIZE.x-0.8*UNIT:
			point.x = hero_pos.x - offset.x
		if point.y < 0.8*UNIT or point.y > SIZE.y-0.8*UNIT:
			point.y = hero_pos.y - offset.y
	var health := roundf(spec.hp * scale)
	var e := {"id":_next_id, "kind":kind, "pos":bound(point), "hp":health, "max_hp":health, "name":spec.name,
		"speed":snappedf(spec.spd * _speed_band,0.01)*UNIT, "dmg":roundi(spec.dmg*_damage_band), "radius":spec.r*UNIT, "shield":0.0,
		"cd":0.4, "mode":"chase", "mode_time":0.0, "dir":Vector2.ZERO, "affixes":[], "boss":spec.get("boss",false),
		"elite":spec.get("elite",false), "slow":0.0, "slow_time":0.0, "freeze":0.0, "burn":0.0, "burn_time":0.0,
		"vuln":0.0, "frenzy":0.0, "frenzied":false, "flash":0.0, "dead":false, "last_blade":-9.0,
		"special":Data.FINAL_BOSS.coreCooldownOpening if wave == 30 else (Data.COMBAT.w20FirstCoreDelay if kind=="boss4" else 5.0),
		"aux":Data.FINAL_BOSS.auxCooldownMid if kind=="boss6" else 3.6, "pulse":2.8 if kind=="pillar" else 2.2,
		"lock":false, "signature":false, "final":false, "signature_timer":0.0}
	if e.elite:
		var pool := Data.ELITE_AFFIXES.duplicate()
		for i in (3 if wave>=22 else (2 if wave>=12 else 1)):
			e.affixes.append(pool.pop_at(floori(plan.roll()*pool.size())))
	e.ai_cd = 2.0 + plan.roll()*1.4
	e.affix_cd = 2.4 + plan.roll()*1.2
	_next_id += 1
	enemies.append(e)
	return e

func nearby(point: Vector2, radius: float) -> Array:
	var found: Array = []
	var reach := radius*UNIT
	for e in enemies:
		if e.hp > 0 and point.distance_squared_to(e.pos) <= (reach + e.radius)*(reach + e.radius):
			found.append(e)
	return found

func target(point: Vector2, radius: float, priority: bool = false, exclude: Dictionary = {}) -> Dictionary:
	var best := {}
	var best_score := INF
	var max_dist := radius*UNIT
	for e in enemies:
		if e.hp <= 0 or exclude.has(e.id):
			continue
		var d := point.distance_squared_to(e.pos)
		if d > (max_dist + e.radius)*(max_dist + e.radius):
			continue
		if priority:
			d -= 1e8 if e.boss else (5e7 if e.elite else (3e7 if e.kind == "shaman" else 0))
		if d < best_score:
			best_score = d
			best = e
	return best

func fx(kind: String, point: Vector2, radius: float, color: Color, life: float) -> Dictionary:
	var effect := {"kind":kind,"pos":point,"radius":radius*UNIT,"color":color,"life":life,"max_life":life}
	effects.append(effect)
	return effect

func line(start: Vector2, to: Vector2, color: Color, visual: String = "") -> void:
	var beam := fx("line", start, 0.08, color, 0.13)
	beam.to = to
	if not visual.is_empty():
		beam.visual = visual

func hazard(kind: String, point: Vector2, radius: float, life: float, dmg: float, source: String, residue: String = "", sweep_direction := Vector2.ZERO) -> void:
	var h := fx(kind, point, radius, BOSS_COLOR if source.begins_with("boss") else Color("#f0a459"), life)
	h.damage = dmg
	h.source = source
	h.residue = residue
	if not sweep_direction.is_zero_approx():
		h.sweep_direction = sweep_direction.normalized()
		h.sweep_half_angle = SLICE_SWEEP_HALF_ANGLE

func warning_hits(hazard_data: Dictionary, point: Vector2) -> bool:
	var offset := point - Vector2(hazard_data.pos)
	if offset.length() > float(hazard_data.radius):
		return false
	if not hazard_data.has("sweep_direction") or offset.is_zero_approx():
		return true
	return offset.normalized().dot(hazard_data.sweep_direction) >= cos(hazard_data.sweep_half_angle)

func missile(start: Vector2, angle: float, distance: float, seconds: float, damage: float, source: String, friendly: bool = false, pierce: int = 1, radius: float = 0.25, color: Color = BOSS_COLOR) -> void:
	if _missiles >= 220:
		for old in effects:
			if old.kind=="shot" and not old.get("retired",false):
				old.retired=true
				old.life=0
				_missiles-=1
				break
	_missiles+=1
	var p := fx("shot", start, radius, color, seconds)
	p.velocity = Vector2.from_angle(angle) * distance * UNIT / seconds
	p.damage = damage
	p.source = source
	p.friendly = friendly
	p.pierce = pierce + 1
	p.visited = {}

func apply_status(e: Dictionary, key: String) -> void:
	if key in ["fire","dash","fire_echo"] or (key=="firewave" and str(stats.get("w10_branch","")).begins_with("fw_")):
		e.burn_time = maxf(e.burn_time, 3.0)
		e.burn = maxf(e.burn, 12)
	if key in ["nova","frost","frost_echo"] and e.mode == "chase":
		e.slow = maxf(e.slow,0.45)
		e.slow_time = maxf(e.slow_time,2.6+(0.6 if stats.get("meta_main","")=="main_frost" else 0.0))
	if key == "stomp" and not e.boss and e.mode == "chase":
		e.freeze = maxf(e.freeze,0.75)

func attack(e: Dictionary, raw: float, key: String, trigger: bool = true) -> float:
	if e.hp <= 0 or result != "":
		return 0.0
	var dmg := raw
	var marked_before:bool=e.get("mark",0)>0
	if e.vuln > 0:
		dmg *= 1.2
	var gm:Dictionary=stats.get("gm",{})
	var elements:Dictionary=stats.get("elements",{})
	var sets:Dictionary=stats.get("sets",{})
	var chilled:bool=e.slow_time>0 or e.freeze>0
	var fire:bool=key in ["firewave","fire","dash"]
	if chilled:
		dmg *= (1.25 if elements.get("frost",0)>=2 else 1.0)*(1+float(gm.get("chilledDmgPct",0)))
		dmg *= 1.35 if sets.get("frost",0)>=3 else (1.20 if sets.get("frost",0)>=2 else 1.0)
	if fire:
		dmg *= (1+float(gm.get("fireDmgPct",0)))*(1.40 if sets.get("flame",0)>=3 else (1.25 if sets.get("flame",0)>=2 else 1.0))
	if e.burn_time>0 or e.get("mark",0)>0:
		dmg *= 1+float(gm.get("markedDmgPct",0))
	if "destiny_fate_breaker" in stats.get("destiny",{}) and (e.elite or e.boss or e.vuln>0):
		dmg*=1.22
	if key=="thunder" and e.burn_time>0 and perk("dual_cataclysm")>0:
		dmg=dmg*(2.0 if perk("dual_cataclysm")>=2 else 1.6)+roundf(e.burn*e.burn_time*0.6)
	var cap:float=raw*Data.COMBAT.statusMultiplierSoftCap
	if dmg>cap:
		dmg=cap+(dmg-cap)*Data.COMBAT.statusOverflowScale
	var crit: float = stats.get("crit", Data.Catalog.BALANCE.progression.heroBaseCrit) + (0.35 if ult_timer>0 else 0.0)
	if perk("wind_gale")>0 and elapsed<_gale_until:
		crit+=1
	if "destiny_phantom_stride" in stats.get("destiny",{}) and attacks.dash_at>=elapsed-2.2:
		crit+=0.20
	var critical:bool=plan.roll() < crit
	if critical:
		dmg *= stats.get("crit_dmg",Data.Catalog.BALANCE.progression.heroBaseCritMultiplier)
		if perk("crit_surge") >= 2:
			dash_cd = maxf(0,dash_cd-0.15)
			ult_cd = maxf(0,ult_cd-0.15)
	apply_status(e,key)
	if trigger and gm.get("slowOnHit",0)>0 and e.mode=="chase":
		e.slow=maxf(e.slow,gm.slowOnHit)
		e.slow_time=maxf(e.slow_time,2.2)
	if key=="swordlance" and (e.boss or e.elite) and stats.get("w10_branch","")=="sl_sever_guard":
		e.vuln=maxf(e.vuln,3)
	var dealt := raw_damage(e,maxf(1,roundf(dmg)))
	elemental.on_hit(self,e,key,trigger,marked_before)
	if dealt > 0 and trigger:
		var leech: float = stats.get("lifesteal", 0)
		if leech > 0:
			leech_heal(leech*0.50)
	if trigger:
		var proc:float=gm.get("chainProc",0)
		if critical and perk("thunder_arc")>0:
			proc=maxf(proc,0.55 if perk("thunder_arc")>=2 else 0.30)
		if proc>0 and plan.roll()<proc:
			attacks._chain(self,e,roundf(dmg*0.55),5 if perk("thunder_arc")>=2 else 3,false)
		attacks.on_hit(self,e,key,dealt)
	return dealt

func leech_heal(amount: float) -> void:
	var sets:Dictionary=stats.get("sets",{})
	var life_mult:float=1.80 if sets.get("blood",0)>=3 else (1.45 if sets.get("blood",0)>=2 else 1.0)
	var moving:bool=not _direction.is_zero_approx() or _goal!=Vector2.INF or invuln>0
	var cap:=maxf(8,roundf(max_hp*Data.COMBAT.leechHpFractionPerSecond*life_mult*(1 if moving else 0.5)))
	var heal:=minf(minf(max_hp-hp,amount),maxf(0,cap-_leech_used))
	hp+=heal
	_leech_used+=heal

func raw_damage(e: Dictionary, amount: float) -> float:
	if e.hp <= 0 or e.lock or result != "":
		return 0
	var absorbed := minf(amount,e.shield)
	e.shield -= absorbed
	var old_hp: float = e.hp
	e.hp = maxf(0,e.hp-(amount-absorbed))
	e.flash = 0.10
	if e.kind == "boss6":
		if not e.signature and e.hp <= e.max_hp * Data.FINAL_BOSS.signatureThresholdPct:
			e.hp = roundf(e.max_hp * Data.FINAL_BOSS.signatureThresholdPct)
			Foes.signature(self,e)
		elif not e.final and e.signature and e.hp > 0 and e.hp <= e.max_hp * Data.FINAL_BOSS.finalPhaseThresholdPct:
			e.final = true
			e.special = minf(e.special,1.4)
			signature_phase = "final_combo"
			fx("ring",e.pos,4,BOSS_COLOR,0.65)
	elif not e.boss and perk("zero_exec") > 0 and (e.freeze>0 or e.hp < e.max_hp * (0.30 if perk("zero_exec")>=2 else 0.20)):
		e.hp = 0
	var dealt := old_hp - float(e.hp)
	damage_dealt += absorbed + dealt
	if e.hp <= 0:
		_kill(e)
	return dealt

func hurt(amount: float, source: String) -> void:
	if invuln > 0 or result != "":
		return
	invuln = 0.28+(0.10 if stats.get("meta_main","")=="main_holy" else 0.0)
	elemental.enemy_hit(self)
	if result!="":
		return
	var dmg := maxf(1,roundf(amount * (1.25 if armor_break > 0 else 1.0) * (1-float(stats.get("damage_reduce",0)))))
	if perk("frost_domain")>=2:
		dmg=maxf(1,roundf(dmg*0.8))
	if stats.get("sets",{}).get("blood",0)>=3 and hp<=max_hp*0.5:
		dmg=maxf(1,roundf(dmg*0.78))
	if "destiny_aegis_bulwark" in stats.get("destiny",{}):
		dmg=maxf(1,roundf(dmg*0.90))
	if _deflect_ready and "aux_tactical_reserve" in stats.get("meta_aux",[]) and dmg>=roundf(max_hp*0.25):
		_deflect_ready=false
		dmg=maxf(1,roundf(dmg*0.65))
	var absorbed := minf(shield,dmg)
	shield -= absorbed
	damage_taken += minf(hp,dmg-absorbed)
	hp = maxf(0,hp-dmg+absorbed)
	if hp>0 and perk("body_thorns")>0 and elapsed>=_thorns_at:
		_thorns_at=elapsed+3
		var improved:bool=perk("body_thorns")>=2
		grant_shield(60 if improved else 28)
		if improved:
			hp=minf(max_hp,hp+15)
		for e in nearby(hero_pos,3.1):
			attack(e,(55 if improved else 32)*stats.get("dmg_mult",1),"perk",false)
			if improved and not e.boss:
				e.freeze=maxf(e.freeze,1)
	if hp == 0:
		if not _revived and perk("undying_will") > 0:
			_revived = true
			hp = roundf(max_hp*(0.8 if perk("undying_will")>=2 else 0.5))
			invuln = 2.5
			if perk("undying_will")>=2:
				ult_timer = maxf(ult_timer,4)
			for e in nearby(hero_pos,6):
				attack(e,120*stats.get("dmg_mult",1),"perk",false)
		else:
			result = "loss"
			fatal_source = source

func _kill(e: Dictionary) -> void:
	if e.dead:
		return
	e.dead = true
	kills += 1
	var spec: Dictionary = Data.FOES[e.kind]
	var gold: int = spec.gold
	var gm:Dictionary=stats.get("gm",{})
	var bonus:int=int(gm.get("bonusGold",0))+(1 if gm.get("bonusGoldChance",0)>0 and plan.roll()<gm.bonusGoldChance else 0)
	if not e.elite and not e.boss:
		if gold < 2 and plan.roll() >= Data.ECONOMY.singleGoldDropChance:
			gold = 0
		var limit := roundi(Data.ECONOMY.killGoldBudgetBase + (wave-1)*Data.ECONOMY.killGoldBudgetPerWave)
		gold = mini(gold,maxi(0,limit-_normal_gold))
		_normal_gold += gold
		bonus=mini(bonus,maxi(0,Data.ECONOMY.greedKillGoldPerWave-_greed_gold))
		_greed_gold+=bonus
	kill_gold += gold+bonus
	if (e.burn_time>0 or e.get("mark",0)>0) and gm.get("burnKillHeal",0)>0:
		leech_heal(gm.burnKillHeal)
	if e.boss:
		kill_materials += Data.REFINEMENT.bossMaterialDropW21Plus if wave>=21 else Data.ECONOMY.bossMaterialDrop
	elif e.elite:
		kill_materials += Data.REFINEMENT.eliteMaterialDropW25To29 if wave>=25 else (Data.REFINEMENT.eliteMaterialDropW21To24 if wave>=21 else Data.ECONOMY.eliteMaterialDrop)
	if e.kind == "boss6":
		signature_phase = "victory"
		result = "win"
		return
	if e.kind in ["pillar","totem"]:
		for boss in enemies:
			if boss.boss:
				boss.shield = 0
				boss.vuln = 3.5 if e.kind == "pillar" else 3
	if e.kind in ["pillar","void_guard"]:
		fx("orb",e.pos,0.34,Color("#7effb1"),18)
	if e.kind in ["pillar","totem"]:
		return
	if e.kind == "bomber":
		hazard("warn",e.pos,1.55,0.75,roundf(e.dmg*1.35),e.kind,"poison")
	if e.get("shrine",false):
		shrine_cleared = true
		if "aux_shrine_compass" in stats.get("meta_aux",[]):
			hp=minf(max_hp,hp+roundf(max_hp*0.2))
		kill_gold += 25
		kill_materials += Data.REFINEMENT.shrineMaterialDropW21Plus if wave>=21 else 2
		_drop_chest(e.pos,"shrine_chest")
	elif e.boss or e.elite:
		if e.boss or (wave in Data.ECONOMY.eliteChestWaves and not _elite_chest) or (_elite_chest and plan.roll()<0.25):
			_drop_chest(e.pos,"boss_chest" if e.boss else "chest")
			_elite_chest = _elite_chest or e.elite
		else:
			kill_gold += Data.ECONOMY.eliteFallbackBounty
	var gem := fx("gem",e.pos,0.13,Color("#74ecd1"),INF)
	gem.xp = spec.xp + (28 if perk("dao_fortune") > 0 and (e.boss or e.elite) else 0)
	gem.age = 0.0
	gem.magnetized = false
	if perk("ult_engine") > 0 and kills % (15 if perk("ult_engine")>=2 else 25) == 0:
		ult_cd = maxf(0, ult_cd-(4 if perk("ult_engine")>=2 else 3))

func _drop_chest(point: Vector2, type: String) -> void:
	var c:=fx("chest",point,0.38,Color("#ffd169"),INF)
	c.reward=type

func _claim_chest(c: Dictionary) -> void:
	chest_count+=1
	chest_types.append(c.reward)
	c.life=0

func step(dt: float) -> void:
	if result != "" or dt <= 0:
		return
	# Substeps preserve hazard crossings and input timing under accelerated play.
	while dt > 0.000001 and result == "":
		var slice := minf(dt,1.0/30)
		_tick(slice)
		dt -= slice

func _tick(dt: float) -> void:
	if _harvest >= 0:
		_harvest -= dt
		_update_effects(dt)
		if _harvest <= 0 or not effects.any(func(p): return p.kind=="gem"):
			for g in effects:
				if g.kind == "gem":
					kill_xp += g.xp
				elif g.kind == "chest":
					_claim_chest(g)
			result = "win"
		return
	elapsed += dt
	if floori(elapsed) != _leech_window:
		_leech_window = floori(elapsed)
		_leech_used = 0
	dash_cd = maxf(0,dash_cd-dt)
	ult_cd = maxf(0,ult_cd-dt)
	ult_timer = maxf(0,ult_timer-dt)
	invuln = maxf(0,invuln-dt)
	armor_break = maxf(0,armor_break-dt)
	shield_timer = maxf(0,shield_timer-dt)
	if shield_timer == 0:
		shield = 0
		elemental.frost_active=false
	if elapsed>=_holy_regen_at and stats.get("regen",0)>0:
		_holy_regen_at=elapsed+1
		hp=minf(max_hp,hp+stats.regen)
	if elapsed>=_bulwark_at and "destiny_aegis_bulwark" in stats.get("destiny",{}):
		_bulwark_at=elapsed+8
		elemental.frost_shield(self,32,5.5)
	var dir := _direction
	if dir.is_zero_approx() and _goal != Vector2.INF:
		if hero_pos.distance_to(_goal) <= 0.22*UNIT:
			_goal = Vector2.INF
		else:
			dir = hero_pos.direction_to(_goal)
	if not dir.is_zero_approx():
		facing = dir
		var crowd := 0
		if ult_timer <= 0 and invuln <= 0:
			for e in enemies:
				if hero_pos.distance_squared_to(e.pos) < pow((0.75*UNIT+e.radius),2):
					crowd += 1
		var boost:float=1.3 if ult_timer>0 and perk("ult_engine")>=1 else 1.0
		if "destiny_glacial_aegis" in stats.get("destiny",{}) and elemental.glide_until>elapsed:
			boost+=0.12
		hero_pos = bound(hero_pos + dir*float(stats.get("move_speed",5.55))*boost*UNIT*maxf(0.55,1-crowd*0.11)*dt,1.2)
	while _spawn_cursor < plan.queue.size() and plan.queue[_spawn_cursor].at <= elapsed and enemies.size()<145:
		var item: Dictionary = plan.queue[_spawn_cursor]
		spawn(item.kind,item.side,item.scale)
		_spawn_cursor += 1
	attacks.update(self,dt)
	_update_effects(dt)
	for i in enemies.size():
		if result != "":
			break
		var e: Dictionary = enemies[i]
		if e.hp > 0:
			Foes.update(self,e,dt)
	_separate()
	for i in range(enemies.size()-1,-1,-1):
		if enemies[i].hp <= 0:
			enemies.remove_at(i)
	if _spawn_cursor == plan.queue.size() and enemies.is_empty() and result == "":
		_harvest = 1.15

func _separate() -> void:
	# Match the source's 13-neighbour window so collision work stays linear in mob count.
	for i in enemies.size():
		var a:Dictionary=enemies[i]
		if a.hp<=0:
			continue
		for j in range(i+1,mini(enemies.size(),i+14)):
			var b:Dictionary=enemies[j]
			if b.hp<=0:
				continue
			var delta:Vector2=b.pos-a.pos
			var radius:float=a.radius+b.radius
			var distance:=delta.length_squared()
			if distance>0.001 and distance<radius*radius:
				var repel:=delta.normalized()*(radius-sqrt(distance))*0.28
				a.pos-=repel
				b.pos+=repel

func _update_effects(dt: float) -> void:
	for i in range(effects.size()-1,-1,-1):
		var p: Dictionary = effects[i]
		if p.get("retired",false):
			effects.remove_at(i)
			continue
		p.life -= dt
		match p.kind:
			"shot":
				var origin: Vector2 = p.pos
				p.pos += p.velocity*dt
				if p.get("mortar",false):
					if p.life<=0:
						attacks._area(self,p.to,p.splash,p.damage,"firewave")
						attacks._field(self,p.to,p.splash*0.85,3.0,22,"fire_echo")
				elif p.friendly:
					for e in enemies:
						if e.hp<=0 or p.visited.has(e.id):
							continue
						var nearest := Geometry2D.get_closest_point_to_segment(e.pos,origin,p.pos)
						if nearest.distance_squared_to(e.pos)>pow(e.radius+p.radius,2):
							continue
						p.visited[e.id] = true
						var mult: float = Data.COMBAT.lancePriorityMult if p.source=="swordlance" and p.visited.size()==1 and (e.elite or e.boss) else 1.0
						if p.has("volley") and (e.boss or e.elite):
							if p.volley.has(e.id):
								mult*=Data.COMBAT.fireRepeatPriorityMult
							p.volley[e.id]=true
						attack(e,p.damage*mult,p.source,p.source not in ["wind","fire","frost","holy","fire_echo","frost_echo","combo","perk"])
						if p.has("on_hit"):
							p.on_hit.call(self,e,p)
						if p.get("bounce",false):
							p.bounce=false
							var next:=target(e.pos,4.2,false,p.visited)
							if not next.is_empty():
								missile(e.pos,e.pos.angle_to_point(next.pos),13*0.35,0.35,p.damage*0.85,"firewave",true,2,0.50,p.color)
								effects.back().visited=p.visited.duplicate()
						if p.source=="swordlance" and p.visited.size()==1 and e.hp>0 and stats.get("w10_branch","")=="sl_returning_lance":
							line(e.pos,hero_pos,Color("#a6f7d8"))
							attack(e,roundf(p.damage*mult*0.56),"route",false)
						p.pierce -= 1
						if p.source == "swordlance":
							p.damage *= 0.76
						if p.pierce <= 0:
							p.life = 0
							break
				elif p.life<=0 and bound(p.pos).distance_to(hero_pos)<=0.65*UNIT:
					hurt(p.damage,p.source)
					p.life = 0
			"warn":
				if p.life <= 0:
					var impact := fx("ring",p.pos,p.radius/UNIT,p.color,0.25)
					if p.has("sweep_direction"):
						impact.sweep_direction = p.sweep_direction
						impact.sweep_half_angle = p.sweep_half_angle
					if warning_hits(p, hero_pos):
						hurt(p.damage,p.source)
					if p.residue != "":
						var poison: bool = p.residue == "poison"
						var pool := fx("pool",p.pos,p.radius/UNIT*(0.9 if poison else 0.8),p.color,2.8 if poison else 2.2)
						pool.tick = 0.65 if poison else 0.55
						pool.interval = pool.tick
						pool.damage = maxf(4,roundf(p.damage*(0.45 if poison else 0.35)))
						pool.source = p.source
			"pool":
				p.tick -= dt
				if p.tick<=0:
					p.tick = p.interval
					if p.get("friendly",false):
						for e in nearby(p.pos,p.radius/UNIT):
							attack(e,p.damage,p.source,false)
							if p.has("on_hit"):
								p.on_hit.call(self,e,p)
							if p.source=="nova" and not e.boss and e.mode=="chase":
								e.pos=e.pos.move_toward(p.pos,0.35*UNIT)
					elif hero_pos.distance_to(p.pos)<=p.radius:
						hurt(p.damage,p.source)
			"wave":
				if not p.get("hit",false) and absf(hero_pos.distance_to(p.pos)-p.radius*(1.0-p.life/p.max_life)) < (0.85 if p.has("safe") else 0.55)*UNIT:
					if not p.has("safe") or hero_pos.distance_to(p.safe)>Data.FINAL_BOSS.signatureSafeZoneRadius*UNIT:
						hurt(p.damage,p.source)
						p.hit = true
			"gem":
				p.age += dt
				if p.age >= 0.22 and (p.magnetized or _harvest>=0 or hero_pos.distance_to(p.pos)<=float(stats.get("magnet",2.9))*UNIT):
					p.magnetized = true
					p.pos = p.pos.move_toward(hero_pos,(28.0 if _harvest>=0 else 14.5)*UNIT*dt)
					if hero_pos.distance_to(p.pos)<=0.55*UNIT:
						kill_xp += p.xp
						p.life = 0
			"orb":
				if hero_pos.distance_to(p.pos)<=(3.5 if stats.get("meta_main","")=="main_holy" else 2.8)*UNIT:
					p.pos = p.pos.move_toward(hero_pos,10.5*UNIT*dt)
					if hero_pos.distance_to(p.pos)<=0.95*UNIT:
						hp = minf(max_hp,hp+maxf(25,roundf(max_hp*Data.FINAL_BOSS.healOrbHpPct)))
						grant_shield(18,4.5)
						p.life = 0
			"chest":
				if hero_pos.distance_to(p.pos)<=1.15*UNIT:
					_claim_chest(p)
			"shrine":
				if hero_pos.distance_to(p.pos)<=p.radius+0.15*UNIT:
					p.charge += dt
				else:
					p.charge = maxf(0,p.charge-dt*0.5)
				if p.charge >= (0.15 if "aux_shrine_compass" in stats.get("meta_aux",[]) else 0.3) and enemies.size()<142:
					var scale := pow(Data.WAVE.normalHpGrowth,wave-1)
					var guard := spawn("elite","west",scale*2.10,p.pos+Vector2.RIGHT*UNIT*1.2)
					guard.shrine = true
					guard.name = "血煞妖王"
					guard.speed *= 1.18
					guard.dmg = roundf(guard.dmg*1.30)
					for k in 3:
						spawn("wolf","west",scale,p.pos+Vector2.from_angle(TAU*k/3)*1.6*UNIT)
					p.life = 0
		if p.life<=0:
			if p.kind=="shot" and not p.get("retired",false):
				_missiles-=1
			effects.remove_at(i)

