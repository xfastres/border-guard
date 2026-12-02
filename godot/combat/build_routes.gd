extends RefCounted

const Rules := preload("combat_data.gd").COMBAT.routes
var spent_wind_dash := -11.0
var discounted_dash := -11.0

func on_hit(h, b, e: Dictionary, key: String) -> void:
	var dir: String = b.stats.get("w20_direction","")
	var card: String = b.stats.get("w20_enhancement","")
	var mods: Dictionary = b.stats.get("gm",{})
	if key in ["wind","blades","swordlance"] and h.dash_at >= b.elapsed - Rules.wind.duration and h.dash_at != spent_wind_dash:
		var tier: int = h._tier(b,"wind_flow")
		var active := dir == "wind_stride"
		if active or tier or mods.get("windFlow",0)>0:
			spent_wind_dash = h.dash_at
			var wider := active and card == "w20_wind_crosscut"
			var along: Vector2 = b.hero_pos.direction_to(e.pos)
			var others := []
			for foe in b.enemies:
				if foe.id == e.id or foe.hp <= 0: continue
				var offset: Vector2 = foe.pos-e.pos
				var length := along.dot(offset)
				if length > 0 and length <= Rules.wind.reach*b.UNIT and absf(along.cross(offset)) <= (Rules.wind.width+(.45 if wider else 0.0))*b.UNIT+foe.radius:
					others.append(foe)
					if others.size() >= Rules.wind.maxTargets+(2 if wider else 0): break
			var solo: bool = others.is_empty() and (e.elite or e.boss)
			var power := _power(b,Rules.wind,active,tier,mods.get("windFlow",0)) * (float(Rules.wind.soloMult) if solo else 1.0)
			_strike(h,b,e,power,others,Rules.wind.echo,active,card,Color("#9ff5d1"))
			if active and card == "w20_wind_duel" and solo: b.attack(e,roundf(power*.68),"route",false)
			if active and card == "w20_wind_pin":
				for foe in others:
					foe.slow = maxf(foe.slow,.35)
					foe.slow_time = maxf(foe.slow_time,2)
			if tier == 3 or (active and card == "w20_wind_guard"): h._build_shield(b,22)
	if key == "thunder" and e.hp > 0 and b.elapsed >= e.get("overload_at",0):
		var tier: int = h._tier(b,"storm_circuit")
		var active := dir == "storm_circuit"
		if active or tier or mods.get("stormLoad",0)>0:
			e.charge = e.get("charge",0)+1
			if e.charge >= Rules.thunder.threshold + (0 if active else 2) - int(tier == 3):
				e.charge = 2 if active and card == "w20_storm_refill" else 0
				e.overload_at = b.elapsed + Rules.thunder.cooldown
				var others := _nearby(b,e,Rules.thunder.reach,Rules.thunder.maxTargets + (2 if active and card=="w20_storm_fork" else 0))
				var power := _power(b,Rules.thunder,active,tier,mods.get("stormLoad",0)) * (float(Rules.thunder.soloMult) if others.is_empty() else 1.0)
				_strike(h,b,e,power,others,Rules.thunder.echo,active,card,Color("#d8b2ff"))
				if active and card=="w20_storm_focus" and others.is_empty(): b.attack(e,roundf(power*.62),"route",false)
				if active and card=="w20_storm_ground": e.vuln=maxf(e.vuln,2.8)
	if e.hp > 0 and key not in ["fire","wind","frost","holy"] and b.elapsed <= h.blood_until and h.timers.get("blood",0)<=0 and e.pos.distance_to(b.hero_pos)<=Rules.blood.reach*b.UNIT+e.radius:
		var active := dir == "blood_requital"
		var tier: int = h._tier(b,"blood_rite")
		h.timers.blood = Rules.blood.cooldown
		var others := _nearby(b,e,Rules.blood.reach,Rules.blood.maxTargets+(2 if active and card=="w20_blood_spread" else 0))
		var priority: bool = e.boss or e.elite
		var power := _power(b,Rules.blood,active,tier,mods.get("bloodRite",0))*(1.4 if priority else 1.0)
		if _strike(h,b,e,power,others,Rules.blood.echo,active,card,Color("#ff91a9"))>0 and h.blood_debt>0:
			var rate: float = 1.0 if active and card=="w20_blood_hunter" and priority else Rules.blood.refund
			var cap := maxf(1,roundf(b.max_hp*.022*rate*(1.3 if tier==3 else 1.0)))
			var before: float = b.hp
			b.leech_heal(minf(h.blood_debt,cap))
			h.blood_debt -= b.hp-before
	if key in ["holy","sunward"] and e.hp>0 and h.timers.get("holy",0)<=0:
		var active := dir=="sanctum_verdict"
		var tier: int = h._tier(b,"holy_oath")
		if not active and not tier and mods.get("holyOath",0)<=0: return
		var discount: bool = active and card=="w20_sanctum_patience" and h.dash_at>=b.elapsed-3 and discounted_dash!=h.dash_at
		var cost: float = Rules.holy.shieldCost*(.5 if discount else 1.0)
		if b.shield<cost: return
		b.shield-=cost
		if discount: discounted_dash=h.dash_at
		h.timers.holy=Rules.holy.cooldown
		var wider := active and card=="w20_sanctum_reach"
		var others := _nearby(b,e,Rules.holy.reach+(1.2 if wider else 0.0),Rules.holy.maxTargets+(2 if wider else 0))
		var priority: bool = e.boss or e.elite
		var power := _power(b,Rules.holy,active,tier,mods.get("holyOath",0))*(1.5 if priority else 1.0)
		var dealt := _strike(h,b,e,power,others,Rules.holy.echo,active,card,Color("#ffe88e"))
		if active and card=="w20_sanctum_purify": b.armor_break=0
		if active and card=="w20_sanctum_heal" and dealt>0 and priority: b.leech_heal(14)
		if tier==3 and not others.is_empty(): h._build_shield(b,10)

func _power(b, cfg: Dictionary, active: bool, tier: int, gear: float) -> float:
	return cfg.base*b.stats.get("skill_dmg_mult",1)*(1.0 if active else .44)*(1+minf(.65,gear)+maxi(0,tier-1)*.16)

func _nearby(b,e:Dictionary,reach:float,count:int) -> Array:
	var found: Array = b.nearby(e.pos,reach)
	found.erase(e)
	return found.slice(0,count)

func _strike(h,b,e:Dictionary,power:float,others:Array,echo:float,active:bool,card:String,tint:Color) -> float:
	b.fx("ring",e.pos,1.6,tint,.24)
	var dealt: float = b.attack(e,roundf(power),"route",false)
	for foe in others:
		b.line(e.pos,foe.pos,tint)
		dealt += b.attack(foe,roundf(power*echo),"route",false)
	if active and card=="w20_route_ward" and h.timers.get("ward",0)<=0:
		h.timers.ward=Rules.shared.guardCd
		h._build_shield(b,Rules.shared.guard)
	if active and card=="w20_route_interrupt" and (e.boss or e.elite):
		e.vuln=maxf(e.vuln,Rules.shared.vulnerability)
	return dealt

