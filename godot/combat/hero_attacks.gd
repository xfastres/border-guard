extends RefCounted

const Data = preload("combat_data.gd")
const COLORS = {"spirit":"#9fffe0","blades":"#8cf2ff","firewave":"#ff894e","thunder":"#ca90ff","nova":"#85e7ff","stomp":"#ffc882","berserk":"#f87492","swordlance":"#acf5d8","sunward":"#ffe795","wind":"#72f2b4","fire":"#ff7b47","frost":"#6ce2ff","holy":"#ffe478","fire_echo":"#ff9452"}
var timers: Dictionary = {}
var build_routes := preload("res://combat/build_routes.gd").new()
var breaker := preload("res://combat/breaker.gd").new()
var forms := preload("res://combat/skill_forms.gd").new()
var blade_angle := 0.0
var dash_at := -10.0
var blood_until := -1.0
var blood_debt := 0.0
var visual_tick := 0.0

func reset() -> void:
	forms.blade_hits = 0
	forms.wanjian_left = 2.4
	breaker.echo_count=0
	breaker.aftershock_at=-1
	build_routes.spent_wind_dash = -11
	build_routes.discounted_dash = -11
	timers.clear()
	blade_angle=0
	dash_at=-10
	blood_until=-1
	blood_debt=0
	visual_tick=0

func after_dash(b,dir:Vector2) -> void:
	dash_at=b.elapsed
	var branch: String = b.stats.get("w10_branch","")
	if branch=="sl_returning_lance":
		timers.swordlance=0
	if branch=="bl_crosswinds":
		var level: int = b.stats.get("skills",{}).get("blades",0)
		b.missile(b.hero_pos,dir.angle(),5,5.0/16,(34+level*9)*b.stats.get("skill_dmg_mult",1),"blades",true,3,0.35,Color(COLORS.blades))
	if b.stats.get("w20_direction","")=="breaker_momentum":
		breaker.land(b,dir)

func after_overdrive(b) -> void:
	var active:bool=b.stats.get("w20_direction","")=="blood_requital"
	if not active and _tier(b,"blood_rite")==0 and b.stats.get("gm",{}).get("bloodRite",0)<=0:
		return
	var cfg := Data.COMBAT.routes.blood
	blood_debt = maxf(0,minf(floorf(b.hp-b.max_hp*cfg.minimumLife),roundf(b.max_hp*cfg.cost*(1.0 if active else 0.55))))
	b.hp -= blood_debt
	blood_until=b.elapsed+cfg.duration+(2 if b.stats.get("w20_enhancement","")=="w20_blood_feast" else 0)
	if b.stats.get("w20_enhancement","")=="w20_blood_reserve" and blood_debt>0:
		_build_shield(b,32)
	if blood_debt<=0: blood_until=-1

func update(b,dt:float) -> void:
	breaker.update(b)
	var speed: float = b.stats.get("aspd",1.0)+(0.80 if b.ult_timer>0 else 0.0)
	for key in timers:
		timers[key] -= dt*(1.0 if key in ["seal","blood","holy","ward","aura","frost_domain"] else speed)
	if b.enemies.is_empty():
		return
	var skills: Dictionary = b.stats.get("skills",{"blades":1})
	if not skills.values().any(func(v):return v>0):
		return
	var range_mult: float = b.stats.get("range_mult",1)
	if timers.get("spirit",0)<=0:
		var enemy:Dictionary=b.target(b.hero_pos,4.5*range_mult)
		if not enemy.is_empty():
			timers.spirit=Data.SKILLS.spirit.cd*b.stats.get("skill_cd_mult",1)
			b.missile(b.hero_pos,b.hero_pos.angle_to_point(enemy.pos),15.5*0.30*range_mult,0.30*range_mult,Data.SKILLS.spirit.dmg*b.stats.get("dmg_mult",1),"spirit",true,1,0.28,Color(COLORS.spirit))
	if b.perk("frost_domain")>0 and timers.get("frost_domain",0)<=0:
		timers.frost_domain=0.45
		var lv:int=b.perk("frost_domain")
		_area(b,b.hero_pos,4.5 if lv>=2 else 3.2,(18 if lv>=2 else 11)*b.stats.get("dmg_mult",1),"nova",false)
	if b.shield>0 and b.stats.get("w20_direction","")=="frost_bastion_counter" and timers.get("aura",0)<=0:
		timers.aura=1.6
		for e in b.nearby(b.hero_pos,3.05):
			b.apply_status(e,"frost")
	var branch: String = b.stats.get("w10_branch","")
	for skill in skills:
		var level:int=skills[skill]
		if level<=0:
			continue
		var reach:float=b.stats.get("skill_range_mult",range_mult)
		var mult:float=b.stats.get("skill_dmg_mult",b.stats.get("dmg_mult",1))
		if skill=="blades":
			_blades(b,level,reach,mult,speed,dt,branch)
		elif timers.get(skill,0)<=0:
			_cast(b,skill,level,reach,mult,branch)

func _blades(b,lv:int,reach:float,mult:float,speed:float,dt:float,branch:String) -> void:
	var echo:int=b.perk("sword_echo")
	blade_angle+=dt*(4.2+lv*0.55)*(1.65 if echo>=2 else (1.35 if echo==1 else 1.0))*(1+(speed-1)*0.35)
	var rad:float=(1.65+lv*0.10)*reach
	if branch=="bl_expanding_storm":
		rad*=1.10+0.35*sin(b.elapsed*3.2)
	visual_tick-=dt
	var display:=visual_tick<=0
	if display:
		visual_tick=0.055
	var near:Array=b.nearby(b.hero_pos,rad*1.24+0.55)
	var rings:Array=[0.72,1.24] if branch=="bl_twin_orbit" else [1.0]
	for ring in rings:
		for i in lv+1:
			var angle:float=blade_angle*(-1.25 if ring==0.72 else 1.0)+TAU*i/(lv+1)
			var pos:Vector2=b.hero_pos+Vector2.from_angle(angle)*rad*ring*b.UNIT
			if display:
				b.line(pos-Vector2.from_angle(angle+0.8)*0.32*b.UNIT,pos+Vector2.from_angle(angle+0.8)*0.32*b.UNIT,Color(COLORS.blades))
			for e in near:
				if e.hp<=0 or pos.distance_squared_to(e.pos)>pow(0.55*b.UNIT+e.radius,2):
					continue
				var hit_key:String="last_blade_inner" if ring==0.72 else "last_blade"
				if b.elapsed-e.get(hit_key,-9.0)<Data.SKILLS.blades.hitCd:
					continue
				e[hit_key]=b.elapsed
				var chilled: bool = e.slow_time>0 or e.freeze>0
				if branch=="bl_crimson_wheel":
					b.apply_status(e,"fire")
				b.attack(e,(Data.SKILLS.blades.dmg+Data.SKILLS.blades.perLv*lv)*mult,"blades")
				forms.blade_hit(b,e,branch,pos,angle,reach,lv,mult,chilled)
	forms.sword_volley(b,dt,blade_angle,rad,lv+1,reach,mult)

func _cast(b,skill:String,lv:int,reach:float,mult:float,branch:String) -> void:
	var cfg:Dictionary=Data.SKILLS.get(skill,{})
	var rad:float
	match skill:
		"firewave": rad=6.2 if branch in ["fw_brand_pierce","fw_homing_ember","fw_mortar_cluster"] else 5.0
		"thunder": rad=4.8
		"nova": rad=5.6 if branch=="nv_seeking_vortex" else (4.8 if branch=="nv_prism_lance" else (1.95+lv*0.24)*(1.35 if branch=="nv_glacial_bastion" else 1.0))
		"stomp": rad=(2+lv*0.24)*(1.45 if branch=="st_aftershock_ring" else (1.30 if branch=="st_glacier_quake" else 1.0))
		"berserk": rad=2.6+lv*0.25
		"swordlance","sunward": rad=cfg.range*(0.64 if branch=="su_shelter" else 1.0)
		_: return
	rad*=reach
	var moving_dash = skill=="swordlance" and branch=="sl_stillpoint" and dash_at>=b.elapsed-2.2
	if moving_dash: rad*=1.22
	var search_radius = rad+2.0 if skill=="berserk" else rad
	var target:Dictionary=b.target(b.hero_pos,search_radius,skill in ["thunder","sunward","berserk"] or branch in ["fw_homing_ember","fw_mortar_cluster"])
	if target.is_empty():
		return
	var dmg:float=(cfg.get("dmg",22)+cfg.get("perLv",12)*lv)*mult
	var cd:=maxf(cfg.get("minCd",0),cfg.get("cd",0)-lv*cfg.get("perLvCd",0))
	var angle:float=b.hero_pos.angle_to_point(target.pos)
	var extra:int=mini(Data.COMBAT.extraShotCap,b.stats.get("gm",{}).get("extraShot",0))
	match skill:
		"firewave":
			if branch=="fw_mortar_cluster":
				for i in 3+extra:
					var angle_offset:float=TAU*i/(3+extra)+(b.plan.roll()-0.5)*0.3
					var point:Vector2=b.bound(target.pos+Vector2.from_angle(angle_offset)*(0.0 if i==0 else 1.35)*b.UNIT)
					b.missile(b.hero_pos,b.hero_pos.angle_to_point(point),b.hero_pos.distance_to(point)/b.UNIT,0.42,dmg*1.15,skill,true,0,0.3,Color(COLORS.firewave))
					var arc:Dictionary=b.effects.back()
					arc.mortar=true
					arc.to=point
					arc.splash=1.85*reach
			else:
				var cnt:=mini(4,ceili(lv/2.0)+1)+extra
				var span:=0.24
				if branch=="fw_ring_detonate":
					cnt=8
					span=TAU/8
				elif branch=="fw_brand_pierce":
					cnt=mini(5,ceili(lv/2.0)+2)+extra
					span=0.13
				elif branch=="fw_homing_ember":
					span=0.20
				var volley:Dictionary={}
				var speed:float=10.5 if branch=="fw_ring_detonate" else (13.8 if branch=="fw_brand_pierce" else (12.2 if branch=="fw_homing_ember" else 11.5))
				var life:float=reach*(0.36 if branch=="fw_ring_detonate" else (0.56 if branch=="fw_brand_pierce" else (0.50 if branch=="fw_homing_ember" else 0.42)))
				var pierce:int=(3 if branch=="fw_ring_detonate" else (4 if branch=="fw_brand_pierce" else 2))+floori(lv/2.0)
				var width:float=0.58 if branch=="fw_ring_detonate" else (0.56 if branch=="fw_brand_pierce" else (0.54 if branch=="fw_homing_ember" else 0.52))
				for i in cnt:
					var aim:float=TAU*i/8 if branch=="fw_ring_detonate" else angle+(i-(cnt-1)*0.5)*span
					b.missile(b.hero_pos,aim,speed*life,life,dmg*(1.12 if branch=="fw_brand_pierce" else 1.0),skill,true,pierce,width,Color(COLORS.firewave))
					b.effects.back().volley=volley
					b.effects.back().on_hit = forms.thunder_fire_hit
					b.effects.back().bounce=branch=="fw_homing_ember"
		"thunder":
			forms.thunder(b,branch,lv,reach,roundf(dmg))
		"nova":
			var center:Vector2=target.pos if branch=="nv_seeking_vortex" else b.hero_pos
			var nova_radius:float=(1.95+lv*0.24)*reach*(1.35 if branch=="nv_glacial_bastion" else (1.05 if branch=="nv_seeking_vortex" else (0.90 if branch=="nv_prism_lance" else 1.0)))
			var targets:Array=b.nearby(center,nova_radius)
			b.fx("ring",center,nova_radius,Color(COLORS.nova),0.3)
			for e in targets:
				if e.mode=="chase":
					var slow:float=0.70 if branch=="nv_glacial_bastion" else (0.60 if branch in ["nv_seeking_vortex","nv_trail_aegis"] else 0.55)
					e.slow=maxf(e.slow,slow)
					e.slow_time=maxf(e.slow_time,3.6 if branch=="nv_glacial_bastion" else 3.0)
				b.attack(e,dmg*(1.15 if branch=="nv_glacial_bastion" else 1),skill)
			if branch=="nv_glacial_bastion":
				b.elemental.frost_shield(b,18+targets.size()*8,5,95)
			elif branch=="nv_seeking_vortex":
				b.elemental.frost_shield(b,14+targets.size()*4,4.8)
			elif branch=="nv_trail_aegis":
				b.elemental.frost_shield(b,22,5,95)
			if branch=="nv_prism_lance":
				b.elemental.frost_shield(b,18,5)
				for i in 8:
					b.missile(b.hero_pos,TAU*i/8,14.5*0.44*reach,0.44*reach,dmg*0.85,skill,true,3,0.34,Color(COLORS.nova))
			if branch=="nv_trail_aegis":
				cd*=0.82
				_field(b,b.hero_pos,1.65*reach,3.2,dmg*0.5,"nova")
			if branch=="nv_seeking_vortex":
				_field(b,center,(1.95+lv*0.24)*reach*1.05,3.2,dmg*0.55,"nova")
		"stomp":
			cd=maxf(1.60,2.45-lv*0.17)
			forms.stomp(b,branch,rad,dmg)
		"berserk":
			cd=0.85
			forms.berserk(b,branch,rad,reach,roundf(dmg))
		"swordlance":
			if branch=="sl_stillpoint" and b._direction.is_zero_approx() and b._goal==Vector2.INF:
				return
			var speed:=21.0 if branch=="sl_stillpoint" else 16.0
			b.missile(b.hero_pos,angle,rad,rad/speed,dmg,skill,true,1 if branch=="sl_sever_guard" else 2+floori(lv/2.0),0.29 if branch=="sl_sever_guard" else 0.43,Color(COLORS.swordlance))
			if moving_dash: _build_shield(b,12)
			if branch=="sl_cross_lanes":
				for side in [-1,1]:
					b.missile(b.hero_pos,angle+side*0.38,rad,rad/speed,dmg*0.66,skill,true,2,0.35,Color(COLORS.swordlance))
		"sunward":
			var ward:float=Data.COMBAT.routes.holy.shieldGain+lv*2+roundf(20*b.stats.get("gm",{}).get("holyOath",0))+(16 if branch=="su_shelter" else 0)
			var had_shield:bool=b.shield>=18
			_build_shield(b,ward)
			b.attack(target,dmg*(1.65 if target.boss or target.elite else 1.0),skill)
			if branch=="su_verdict" and had_shield and (target.boss or target.elite):
				b.attack(target,dmg*0.82,skill,false)
			if branch=="su_cleansing" and b.armor_break>0:
				b.armor_break=0
				b.attack(target,dmg*0.75,skill,false)
			var center:Vector2=b.hero_pos if branch=="su_shelter" else target.pos
			var area:float=3.2*reach if branch=="su_shelter" else 1.55
			var count:=5 if branch=="su_dawning" else 3
			b.fx("ring",center,area,Color(COLORS.sunward),0.3)
			for other in b.nearby(center,area):
				if other.id!=target.id and count>0:
					b.attack(other,dmg*0.72,skill)
					count-=1
	timers[skill]=cd*b.stats.get("skill_cd_mult",1)

func _area(b,center:Vector2,rad:float,dmg:float,key:String,trigger:bool=true) -> void:
	b.fx("ring",center,rad,Color(COLORS.get(key,"#f6c476")),0.30)
	for e in b.nearby(center,rad):
		b.attack(e,dmg,key,trigger)

func _chain(b,start:Dictionary,damage:float,count:int,trigger:bool,visual: String = "") -> void:
	var cur:=start
	var seen:Dictionary={}
	var origin:Vector2=b.hero_pos
	var set_level:int=b.stats.get("sets",{}).get("thunder",0)
	for i in count+(1 if set_level>=3 else 0):
		if cur.is_empty():
			break
		b.line(origin,cur.pos,Color(COLORS.thunder),visual)
		seen[cur.id]=true
		b.attack(cur,damage,"thunder",trigger)
		origin=cur.pos
		cur=b.target(origin,3.4 if b.stats.get("meta_main","")=="main_thunder" else 2.8,false,seen)
		damage=roundf(damage*(Data.COMBAT.chainSetDecay if set_level>=2 else Data.COMBAT.chainDecay))

func _build_shield(b,amount:float) -> void:
	b.grant_shield(minf(b.max_hp*0.28,b.shield+roundf(amount)),4.5)

func on_hit(b,e:Dictionary,key:String,dealt:float) -> void:
	if dealt>0 and e.hp>0:
		build_routes.on_hit(self,b,e,key)
	var seal=b.stats.get("seal",{})
	if not seal is Dictionary or seal.is_empty() or timers.get("seal",0)>0:
		return
	if e.pos.distance_to(b.hero_pos)>4.8*b.UNIT*float(b.stats.get("range_mult",1)):
		return
	var kind:String=seal.get("kind","")
	if not Data.SEALS.has(kind):
		return
	var star:=clampi(seal.get("star",1),1,5)
	var s:Dictionary=Data.SEALS[kind].stars[star-1]
	var standard:bool=seal.get("route","")=="standard" and star>=3
	var mastery:bool=seal.get("route","")=="mastery" and star>=3
	var dmg:float=s.dmg*b.stats.get("dmg_mult",1)*(1.18 if standard else 1.0)
	var secs:float=s.cd*(0.92 if standard else 1.0)
	for sub in b.stats.get("sub_seals",[]):
		var elem:String=sub.get("elem",sub.get("kind",""))
		var index:=clampi(sub.get("star",1)-1,0,2)
		if elem=="fire":
			dmg*=1.0+Data.Catalog.SUB_SEAL_RESONANCE.fire.dmgBonus[index]
		if elem=="wind":
			secs*=1.0-Data.Catalog.SUB_SEAL_RESONANCE.wind.cdRed[index]
	timers.seal=maxf(0.16,secs/float(b.stats.get("aspd",1)))
	var effective:Dictionary=b.stats.get("seal_stats",{})
	if not effective.is_empty():
		s=effective
		dmg=effective.dmg
		timers.seal=effective.cd*float(b.stats.get("aspd",1))/(float(b.stats.get("aspd",1))+(0.8 if b.ult_timer>0 else 0.0))
	var color:=Color(COLORS[kind])
	match kind:
		"fire","frost":
			_area(b,e.pos,s.splash*(1.25 if effective.is_empty() and mastery and kind=="fire" else 1),dmg,kind,false)
			if kind=="fire" and star>=2:
				_field(b,e.pos,s.splash*(0.96 if mastery else 0.82),3.5 if mastery else 2.8,s.get("burn",12),"fire")
			if kind=="frost" and mastery:
				b.elemental.frost_shield(b,10,4.5,105)
		"wind":
			if (e.boss or e.elite) and b.nearby(e.pos,2.75).size()<=1:
				b.attack(e,dmg*Data.COMBAT.windSealDuelMult,kind,false)
			var shots:int=s.shots+(1 if effective.is_empty() and mastery else 0)
			var aim:float=b.hero_pos.angle_to_point(e.pos)
			for i in shots:
				var angle:=aim+(TAU*i/shots if shots>=4 else (i-(shots-1)*0.5)*0.55)
				b.missile(e.pos,angle,s.range,s.range/14.5,dmg,kind,true,s.pierce+(2 if effective.is_empty() and mastery else 0),0.28,color)
				b.effects.back().visited[e.id]=true
		"thunder":
			_chain(b,e,dmg,s.chains+(2 if effective.is_empty() and mastery else 0),false)
		"holy":
			var angle:float=b.plan.roll()*PI
			var beams:int=s.beams+(1 if effective.is_empty() and mastery else 0)
			for i in beams:
				var delta:Vector2=Vector2.from_angle(angle+PI*i/beams)*s.range*b.UNIT
				b.line(e.pos-delta,e.pos+delta,color)
				for o in b.nearby(e.pos,s.range+0.52):
					if Geometry2D.get_closest_point_to_segment(o.pos,e.pos-delta,e.pos+delta).distance_to(o.pos)<=0.52*b.UNIT+o.radius:
						b.attack(o,dmg,kind,false)
	for sub in b.stats.get("sub_seals",[]):
		var sub_kind:String=sub.get("elem",sub.get("kind",""))
		var index:=clampi(sub.get("star",1)-1,0,2)
		var resonance:Dictionary=Data.Catalog.SUB_SEAL_RESONANCE[sub_kind]
		match sub_kind:
			"wind":
				var cnt:int=resonance.blades[index]
				var aim:float=b.hero_pos.angle_to_point(e.pos)
				for i in cnt:
					b.missile(e.pos,aim+(i-(cnt-1)*0.5)*0.45+0.2,14.5*0.32,0.32,maxf(6,dmg*0.55),"wind",true,1,0.25,Color(COLORS.wind))
					b.effects.back().visited[e.id]=true
			"thunder":
				if b.plan.roll()<resonance.proc[index]:
					_chain(b,e,maxf(8,dmg*0.68),resonance.chains[index],false)
			"holy":
				b.leech_heal(resonance.heal[index])
	if "holy_omni" in b.stats.get("dual_resonances",[]):
		b.grant_shield(minf(75,b.shield+6))
	if "fire_thunder" in b.stats.get("dual_resonances",[]):
		var strong:Dictionary={}
		for o in b.enemies:
			if o.hp>0 and (strong.is_empty() or o.hp>strong.hp):
				strong=o
		if not strong.is_empty():
			_chain(b,strong,maxf(10,dmg*0.75),2,false)

func _field(b,point:Vector2,rad:float,seconds:float,dps:float,key:String) -> void:
	var p:Dictionary=b.fx("pool",point,rad,Color(COLORS[key]),seconds)
	p.friendly=true
	p.source=key
	p.tick=0.45
	p.interval=0.45
	p.damage=roundf(dps*0.45)

func _tier(b,chain:String) -> int:
	var syn:Array=b.stats.get("synergies",[])
	return 3 if chain+"_trio" in syn else (2 if chain+"_duo" in syn else 0)


