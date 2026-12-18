extends RefCounted

const Data = preload("combat_data.gd")
const FIRE = Color("#ff894e")
const ICE = Color("#85e7ff")
const STORM = Color("#ca90ff")
const BLOOD = Color("#f87492")
var blade_hits := 0
var wanjian_left := 2.4

func sword_volley(b, dt: float, angle: float, radius: float, count: int, reach: float, mult: float):
	if not b.stats.get("combos",{}).has("wanjian"): return
	wanjian_left = maxf(0,wanjian_left-dt)
	if wanjian_left>0 or b.target(b.hero_pos,4.6*reach).is_empty(): return
	wanjian_left = 2.4
	var level = b.stats.skills.get("firewave",1)
	var damage = roundf((Data.SKILLS.firewave.dmg+level*Data.SKILLS.firewave.perLv)*mult*.60)
	b.fx("ring",b.hero_pos,2.4,Color("#ffe478"),.28)
	for i in count:
		var direction = angle+TAU*i/count
		var origin = b.hero_pos+Vector2.from_angle(direction)*radius*b.UNIT
		b.missile(origin,direction,12*.35*reach,.35*reach,damage,"combo",true,2,.44,FIRE)

func blade_hit(b, e: Dictionary, branch: String, pos: Vector2, angle: float, reach: float, level: int, mult: float, chilled: bool):
	match branch:
		"bl_frost_shuriken":
			_slow(e,.50,2.5)
			blade_hits += 1
			if blade_hits%3==0:
				b.elemental.frost_shield(b,10,4,80)
				b.missile(pos,angle,14*.45*reach,.45*reach,roundf((18+level*8)*mult),"blades",true,3,.35,ICE)
				b.effects.back().on_hit = _ice_projectile.bind(.45,2.4,false)
		"bl_twin_orbit":
			_slow(e,.40,2.2)
			b.elemental.frost_shield(b,6,3.5,75)
		"bl_expanding_storm":
			_slow(e,.45,2.4)
			b.elemental.frost_shield(b,8,3.8,80)
	if b.stats.get("combos",{}).has("ice_blades"):
		_slow(e,.35,2.0)
		if chilled and e.hp>0 and b.elapsed>=e.get("shatter_at",0):
			e.shatter_at = b.elapsed+.65
			b.fx("ring",e.pos,1.25,ICE,.25)
			b.attack(e,clampf(roundf(e.max_hp*.08),14,140),"combo",false)

func thunder_fire_hit(b, e: Dictionary, shot: Dictionary):
	if e.hp>0 and b.stats.get("combos",{}).has("thunder_fire") and b.plan.roll()<.45:
		b.fx("ring",e.pos,1.35,FIRE,.25)
		b.attacks._chain(b,e,roundf(shot.damage*.7),3,false)

func _slow(e: Dictionary, amount: float, duration: float):
	if e.hp>0 and e.mode=="chase":
		e.slow = maxf(e.slow,amount)
		e.slow_time = maxf(e.slow_time,duration)

func _ice_projectile(b,e: Dictionary,shot: Dictionary,amount: float,duration: float,splash: bool):
	_slow(e,amount,duration)
	b.elemental.frost_shield(b,6,4,90)
	if splash:
		b.fx("ring",shot.pos,1.45,STORM,.22)
		for other in b.nearby(shot.pos,1.45):
			if other.id!=e.id:
				b.attack(other,shot.damage,"thunder")
				_slow(other,amount,duration)

func _ignite(b,e: Dictionary,count: int,mult: float,radius: float):
	if e.hp<=0: return
	b.elemental.mark(b,e,count,5.0)
	var trio = "fire_detonate_trio" in b.stats.get("synergies",[])
	var route = b.stats.get("w20_direction","")=="fire_chain_surge"
	b.elemental.detonate(b,e,trio,route,mult,radius)

func _field_hit(b,e: Dictionary,_field: Dictionary,thunder: bool):
	if e.hp<=0: return
	b.elemental.mark(b,e,1,4.5)
	if e.get("mark",0)>=2:
		_ignite(b,e,0,1.15 if thunder else 1.10,1.80 if thunder else 1.75)

func _field(b,center: Vector2,radius: float,duration: float,dps: float,thunder: bool):
	var field = b.fx("pool",center,radius,STORM if thunder else FIRE,duration)
	field.friendly = true
	field.source = "thunder" if thunder else "firewave"
	field.interval = .50 if thunder else .45
	field.tick = field.interval
	field.damage = maxf(8,roundf(dps*.5)) if thunder else roundf(dps*.45)
	field.on_hit = _field_hit.bind(thunder)

func thunder(b, branch: String, lv: int, reach: float, damage: float):
	var near = b.nearby(b.hero_pos,4.8*reach)
	if near.is_empty(): return
	near.sort_custom(func(a,c): return _priority(b,a)>_priority(b,c))
	if branch=="th_storm_orb":
		b.elemental.frost_shield(b,10,4,80)
		for i in 2:
			var angle = b.hero_pos.angle_to_point(near[i%near.size()].pos)+(-.15 if i==0 else .15)
			b.missile(b.hero_pos,angle,6.2*1.15*reach,1.15*reach,roundf(damage*1.15),"thunder",true,99,.65,STORM)
			b.effects.back().on_hit = _ice_projectile.bind(.45,2.4,true)
		return
	for i in lv+1:
		var second = branch=="th_storm_circuit" and i==1
		var target = near[0] if i==0 or second or branch=="th_heaven_brand" else near[floori(b.plan.roll()*near.size())]
		if target.hp<=0: continue
		var hit = damage*(1.40 if second else 1.0)
		if near.size()==1 and (target.boss or target.elite): hit*=Data.COMBAT.thunderSoloMult
		b.attacks._chain(b,target,roundf(hit),6 if branch=="th_arc_web" else 3,true,"thunder")
		if branch=="th_judgment_pillar" and i==0:
			_ignite(b,target,2,1.15,1.85)
			_field(b,target.pos,2.1*reach,3.0,roundf(damage*.75),true)
		elif branch in ["th_arc_web","th_heaven_brand"]:
			_ignite(b,target,1,1.15 if branch=="th_arc_web" else 1.25,1.8 if branch=="th_arc_web" else 1.90)

func _priority(b,e: Dictionary) -> float:
	var rank = 1000 if e.boss else (500 if e.elite else (300 if e.kind=="shaman" else 0))
	return rank-5*b.hero_pos.distance_to(e.pos)/b.UNIT

func stomp(b, branch: String, radius: float, damage: float):
	var combo = "quake_blood" in b.stats.get("combos",{})
	if combo: damage *= 1+clampf(1-b.hp/b.max_hp,0,1)
	damage = roundf(damage)
	b.fx("ring",b.hero_pos,radius,ICE if branch=="st_glacier_quake" else FIRE,.35)
	var near = b.nearby(b.hero_pos,radius)
	for e in near:
		var distance = b.hero_pos.distance_to(e.pos)
		var strong = e.boss or e.elite
		var inner = strong and distance<=radius*.86*b.UNIT+e.radius
		var dealt = b.attack(e,roundf(damage*(Data.COMBAT.stompPriorityMult if inner else 1.0)),"stomp")
		if combo and dealt>0: b.leech_heal(3)
		if branch=="st_rupture" and strong and distance<=radius*.78*b.UNIT+e.radius:
			e.vuln = maxf(e.vuln,2.2)
			b.attack(e,roundf(damage*.68),"stomp",false)
		if branch=="st_glacier_quake":
			if not e.boss and e.mode=="chase": e.freeze=maxf(e.freeze,1.2)
			_slow(e,.65,3.4)
		elif branch in ["st_fissure_wave","st_aftershock_ring","st_molten_crater"]:
			_ignite(b,e,2,1.25,2.0)
	match branch:
		"st_fissure_wave":
			var target = b.target(b.hero_pos,radius+2.5,true)
			var dir = b.hero_pos.direction_to(target.pos if not target.is_empty() else near[0].pos)
			for i in [1,2]:
				_field(b,b.bound(b.hero_pos+dir*i*1.6*b.UNIT,1),1.45,3.0,roundf(damage*.55),false)
		"st_molten_crater": _field(b,b.hero_pos,radius*.95,2.8,roundf(damage*.55),false)
		"st_aftershock_ring": b.fx("ring",b.hero_pos,radius*1.25,FIRE,.30)
		"st_glacier_quake": b.elemental.frost_shield(b,16+near.size()*6,5,95)

func berserk(b,branch: String,radius: float,reach: float,damage: float):
	var active = b.ult_timer>0
	var branch_key = branch if branch.begins_with("bk_") else ""
	match branch_key:
		"","bk_crimson_pact":
			var search = radius+1.25 if branch_key and active else radius*.84
			var target = b.target(b.hero_pos,search,true)
			if target.is_empty() or (branch_key and not active and b.hp < b.max_hp*.55): return
			var power = damage*(1.75 if branch_key and active else .90)
			if branch_key and (target.boss or target.elite): power*=Data.COMBAT.bloodSkillPriorityMult
			b.line(b.hero_pos,target.pos,BLOOD)
			b.fx("ring",target.pos,1.75 if active else .7,BLOOD,.25)
			if b.attack(target,roundf(power),"berserk")>0 and active: b.leech_heal(4)
			if active:
				for e in b.nearby(target.pos,1.75):
					if e.id!=target.id and b.attack(e,roundf(power*.54),"berserk")>0: b.leech_heal(4)
		"bk_flame_aura","bk_frost_armor":
			var fiery = branch_key=="bk_flame_aura"
			b.fx("ring",b.hero_pos,radius,FIRE if fiery else ICE,.3)
			if not fiery: b.elemental.frost_shield(b,16,4.5,90)
			for e in b.nearby(b.hero_pos,radius):
				if fiery:
					b.elemental.mark(b,e)
					e.burn=maxf(e.burn,18)
					e.burn_time=maxf(e.burn_time,3)
				else: _slow(e,.55,2.8)
				b.attack(e,damage,"berserk")
				if fiery: _ignite(b,e,0,1.15,1.85)
		"bk_blood_crescent":
			var target = b.target(b.hero_pos,5.2*reach,true)
			if target.is_empty(): return
			b.missile(b.hero_pos,b.hero_pos.angle_to_point(target.pos),12.5*.45*reach,.45*reach,roundf(damage*1.25),"berserk",true,4,.62,BLOOD)
			b.effects.back().on_hit = _crescent_hit
		"bk_war_tempest":
			b.elemental.frost_shield(b,14,4.5,90)
			for i in 4:
				b.missile(b.hero_pos,b.elapsed+TAU*i/4,13.5*.42*reach,.42*reach,damage,"berserk",true,3,.34,ICE)
				b.effects.back().on_hit = _ice_projectile.bind(.50,2.6,false)

func _crescent_hit(b,e: Dictionary,shot: Dictionary):
	_ignite(b,e,1,1.15,1.75)
	thunder_fire_hit(b,e,shot)

