extends RefCounted

const Data = preload("combat_data.gd")

static func update(b, e: Dictionary, dt: float) -> void:
	e.cd -= dt
	e.ai_cd -= dt
	e.flash = maxf(0,e.flash-dt)
	e.vuln = maxf(0,e.vuln-dt)
	if e.get("mark",0)>0 and b.elapsed>=e.get("mark_until",0):
		e.mark=0
	e.frenzy = maxf(0,e.frenzy-dt)
	if e.burn_time>0:
		b.raw_damage(e,e.burn*minf(dt,e.burn_time))
		e.burn_time -= dt
		if e.hp <= 0:
			return
	if e.slow_time>0:
		e.slow_time -= dt
		if e.slow_time<=0:
			e.slow = 0
	if e.lock:
		_signature_tick(b,e,dt)
		return
	if e.freeze > 0 and e.mode=="chase":
		e.freeze -= dt
		return
	var distance: float = e.pos.distance_to(b.hero_pos)/b.UNIT
	var spec: Dictionary = Data.FOES[e.kind]
	if e.kind in ["pillar","totem"]:
		e.pulse -= dt
		if e.pulse <= 0:
			var pillar: bool = e.kind=="pillar"
			e.pulse = 2.8 if pillar else 2.4
			for o in b.enemies:
				if o.boss and o.hp>0 and not o.lock:
					o.shield = minf(o.max_hp*(0.04 if pillar else 0.14),o.shield+(650 if pillar else 160))
					b.line(e.pos,o.pos,Color("#c997fa"))
		return
	if e.elite:
		e.affix_cd -= dt
		if e.affix_cd <= 0:
			e.affix_cd = 3 if e.get("shrine",false) else 3.8
			var affix: String = e.affixes[floori(b.plan.roll()*e.affixes.size())].key
			match affix:
				"sprint":
					if distance>1.8 and e.mode=="chase":
						e.mode="charge"
						e.mode_time=0.45
						e.dir=e.pos.direction_to(b.hero_pos)
				"volley":
					_volley(b,e,8,TAU/8,5.2,0.72,roundf(e.dmg*0.75),true)
				"shield":
					e.shield = roundf(e.max_hp*0.16)
					for o in b.nearby(e.pos,3.2):
						o.frenzy = maxf(o.frenzy,2)
				"vortex":
					if distance>1.2 and distance<=6.5:
						b.hero_pos = b.bound(b.hero_pos.move_toward(e.pos,1.45*b.UNIT),1.2)
	if e.kind=="shaman":
		e.pulse -= dt
		if e.pulse <=0:
			e.pulse = 2.6
			b.fx("ring",e.pos,3.4,Color("#ff9f43"),0.26)
			for o in b.nearby(e.pos,3.4):
				if not o.lock:
					var pct: float = Data.COMBAT.bossShamanHealingPct if o.boss else Data.COMBAT.normalShamanHealingPct
					o.hp = minf(o.max_hp,o.hp+roundf(o.max_hp*pct))
				o.frenzy = maxf(o.frenzy,2.4)
			if distance<=7.5:
				b.hazard("warn",b.hero_pos,1.55,1.05,roundf(e.dmg*1.65),e.kind,"lava")
	if e.boss:
		if e.kind!="boss6" and not e.frenzied and e.hp<=e.max_hp*0.5:
			e.frenzied = true
			e.speed *= 1.25
			b.fx("ring",e.pos,3.6,b.BOSS_COLOR,0.5)
		if e.kind=="boss4" or (e.kind=="boss6" and e.signature):
			e.aux -= dt
			if e.aux <= 0:
				_aux(b,e)
		if e.get("chase_bursts",0)>0:
			e.burst_cd -= dt
			if e.burst_cd<=0:
				e.burst_cd=0.65
				e.chase_bursts -= 1
				_volley(b,e,4,0.2,8.4,0.84,_scale(b,28))
		e.special -= dt
		if e.special<=0:
			_core(b,e)
	if e.mode=="windup":
		e.mode_time -= dt
		if e.mode_time<=0:
			e.mode=e.charge_kind
			e.mode_time=0.30 if e.mode=="leap" else 0.48
		return
	if e.mode in ["leap","charge"]:
		e.mode_time -= dt
		e.pos = b.bound(e.pos+e.dir*e.speed*(3.1 if e.mode=="leap" else 3.6)*dt,0.4)
		if e.pos.distance_to(b.hero_pos)<=0.65*b.UNIT+e.radius and e.cd<=0:
			e.cd=0.85
			b.armor_break=2.5
			b.hurt(e.dmg*(1.25 if e.mode=="leap" else 1.5),e.kind)
		if e.mode_time<=0:
			e.mode="chase"
		return
	if e.ai_cd<=0:
		if spec.get("leaper",false) and distance>=2.0 and distance<=4.4:
			_windup(b,e,true)
			return
		if spec.get("charger",false) and distance>=1.8 and distance<=5.5:
			_windup(b,e,false)
			return
	if (spec.get("ranged",false) or e.kind=="shaman") and distance<=spec.get("range",0):
		if spec.get("ranged",false) and e.cd<=0:
			e.cd=1.5
			_volley(b,e,2 if b.wave>=8 else 1,0.32,minf(distance+0.6,spec.range),maxf(0.42,distance/7.5),e.dmg)
		return
	var hit_distance: float = 0.62 + e.radius/b.UNIT
	if distance<=hit_distance:
		if e.cd<=0:
			e.cd=0.95
			if e.boss:
				e.cd += Data.COMBAT.bossMeleeWindup
				var radius := hit_distance + 0.55
				var aim := Vector2.ZERO
				if b.visual_slice and e.kind == "boss1":
					aim = Vector2(e.pos).direction_to(b.hero_pos)
					if aim.is_zero_approx():
						aim = Vector2.RIGHT
					# Keep the ordinary warning's area, damage and countdown in practice.
					radius *= sqrt(PI / b.SLICE_SWEEP_HALF_ANGLE)
				b.hazard("warn",e.pos,radius,Data.COMBAT.bossMeleeWindup,roundf(e.dmg*Data.COMBAT.bossMeleeDamageMult),e.kind,"",aim)
			else:
				b.hurt(e.dmg,e.kind)
		return
	var slow: float = e.slow*(0.4 if spec.get("charger",false) or e.get("shrine",false) else 1)
	e.pos = b.bound(e.pos.move_toward(b.hero_pos,e.speed*maxf(0.25,1-slow)*(1.35 if e.frenzy>0 else 1.0)*dt),0.4)

static func _windup(b,e: Dictionary,leap: bool) -> void:
	e.ai_cd=(3.2 if leap else 4.6)+b.plan.roll()*1.2
	e.mode="windup"
	e.charge_kind="leap" if leap else "charge"
	e.mode_time=0.36 if leap else 0.55
	e.slow=0
	e.slow_time=0
	e.freeze=0
	e.dir=e.pos.direction_to(b.hero_pos)
	b.line(e.pos,e.pos+e.dir*2.0*b.UNIT,Color("#ffc264"))

static func _scale(b,value: float) -> float:
	return value * Data.COMBAT.bossHazardByWave.get(str(b.wave),1)

static func _volley(b,e: Dictionary,count: int,spread: float,reach: float,seconds: float,power: float,radial: bool=false) -> void:
	var base: float = b.elapsed if radial else e.pos.angle_to_point(b.hero_pos)-(count-1)*spread*0.5
	for i in count:
		b.missile(e.pos,base+spread*i,reach,seconds,power,e.kind)

static func _summon(b,e: Dictionary,kind: String,count: int,around_hero: bool=false) -> void:
	var scale:=pow(Data.WAVE.normalHpGrowth,b.wave-1)
	for k in count:
		var point: Vector2 = b.hero_pos+Vector2.from_angle(TAU*k/count)*5.5*b.UNIT if around_hero else e.pos+Vector2(b.plan.roll()-0.5,b.plan.roll()-0.5)*1.8*b.UNIT
		b.spawn(kind,"west",scale,point)

static func _slams(b,e:Dictionary,count:int,reach:float,radius:float,seconds:float,dmg:float,lava:bool=false) -> void:
	for k in count:
		var angle:float = TAU*k/count+b.plan.roll()*0.6
		var p:Vector2=b.hero_pos+Vector2.from_angle(angle)*(0.0 if k==0 else reach)*b.UNIT
		b.hazard("warn",b.bound(p),radius,seconds,_scale(b,dmg),e.kind,"lava" if lava else "")

static func _core(b,e:Dictionary) -> void:
	e.special=4.5 if e.frenzied else (Data.COMBAT.w20CoreCooldown if e.kind=="boss4" else 6.0)
	match e.kind:
		"boss1":
			_windup(b,e,false)
			_slams(b,e,2,2.1,1.9,1.4,30,true)
			_summon(b,e,"bomber",2)
		"boss2":
			_volley(b,e,10,TAU/10,7.2,0.88,_scale(b,26),true)
			_slams(b,e,1,0,2.1,1.4,34)
			_summon(b,e,"wolf",4,true)
		"boss3":
			_slams(b,e,1,0,2.7,1.4,44)
			b.hazard("wave",e.pos,5.8,1.15,_scale(b,36),e.kind)
			_summon(b,e,"brute",2)
		"boss4":
			_slams(b,e,3,2.3,2.0,1.2,46)
			_volley(b,e,6,0.28,8.0,0.78,_scale(b,32))
			_summon(b,e,"brute",2)
		"boss5":
			b.hazard("wave",e.pos,6.4,1.15,_scale(b,44),e.kind)
			_volley(b,e,8,TAU/8,8.2,0.80,_scale(b,36),true)
			_summon(b,e,"shaman",2)
		"boss6":
			e.special = Data.FINAL_BOSS.coreCooldownFinal if e.final else (Data.FINAL_BOSS.coreCooldownMid if e.signature else Data.FINAL_BOSS.coreCooldownOpening)
			_slams(b,e,4 if e.final else (3 if e.signature else 2),2.6,2.15 if e.final else 1.95,1.18 if e.final else 1.28,44 if e.final else 36,e.final)
			if e.final:
				b.hazard("wave",e.pos,7.5,1.25,_scale(b,38),e.kind)
			_volley(b,e,8 if e.final else (6 if e.signature else 5),0.24,8.6,0.86,_scale(b,34 if e.final else 28))

static func _aux(b,e:Dictionary) -> void:
	var key: String
	if e.kind=="boss4":
		e.aux=5.2 if e.frenzied else 6.6
		key=b.stats.get("w20_aux","oppression_ring")
	else:
		e.aux=Data.FINAL_BOSS.auxCooldownFinal if e.final else Data.FINAL_BOSS.auxCooldownMid
		key=b.stats.get("w30_aux","abyss_pillars")
	e.aux_casts=e.get("aux_casts",0)+1
	match key:
		"oppression_ring":
			b.hazard("wave",e.pos,6.2,1.25,_scale(b,38),e.kind)
		"shield_totem","abyss_pillars":
			var kind: String = "pillar" if key=="abyss_pillars" else "totem"
			if not b.enemies.any(func(o):return o.hp>0 and o.kind==kind):
				var offset:=Vector2.from_angle(b.plan.roll()*TAU)*(3.8 if kind=="pillar" else 3.0)*float(b.UNIT)
				b.spawn(kind,"west",1,e.pos+offset)
			elif kind=="totem":
				e.shield=minf(e.max_hp*0.14,e.shield+140)
			else:
				b.fx("orb",b.hero_pos+Vector2(b.plan.roll()-0.5,b.plan.roll()-0.5)*4.5*b.UNIT,0.34,Color("#7effb1"),24)
		"chase_barrage":
			e.chase_bursts=2
			e.burst_cd=0.01
		"charged_shockwave":
			for k in 4:
				b.hazard("warn",b.bound(b.hero_pos+Vector2.from_angle(TAU*k/4)*2.1*b.UNIT),1.85,1.30,_scale(b,42),e.kind)
		"eclipse_seekers":
			_volley(b,e,5,0.28,9.2,0.95,_scale(b,30))
		"rift_rings":
			b.hazard("wave",e.pos,7.4,1.35,_scale(b,34),e.kind)
			b.hazard("wave",e.pos,9.8,2.05,_scale(b,34),e.kind)
		"void_guards":
			var live:int=b.enemies.filter(func(o):return o.kind=="void_guard" and o.hp>0).size()
			for k in clampi(3-live,0,2):
				b.spawn("void_guard","west",1,e.pos+Vector2.from_angle(b.plan.roll()*TAU)*3.0*b.UNIT)
	if key in ["rift_rings","eclipse_seekers"] and e.aux_casts%2==0:
		b.fx("orb",b.bound(b.hero_pos+Vector2.from_angle(b.plan.roll()*TAU)*2.1*b.UNIT),0.34,Color("#7effb1"),24)

static func signature(b,e:Dictionary) -> void:
	e.signature = true
	e.lock = true
	e.signature_timer = Data.FINAL_BOSS.signatureTelegraphSeconds
	b.signature_phase = "signature_telegraph"
	var angle: float = e.pos.angle_to_point(b.hero_pos)+(0.55 if b.plan.roll()<0.5 else -0.55)
	b.safe_pos = b.bound(e.pos+Vector2.from_angle(angle)*Data.FINAL_BOSS.signatureSafeZoneDist*b.UNIT,4.0)
	b.fx("safe",b.safe_pos,Data.FINAL_BOSS.signatureSafeZoneRadius,Color("#73ffbb"),e.signature_timer+Data.FINAL_BOSS.signatureShockwaveSeconds)
	b.fx("ring",e.pos,16.5,Color("#f97cbd"),e.signature_timer)

static func _signature_tick(b,e:Dictionary,dt:float) -> void:
	e.signature_timer -= dt
	if e.signature_timer > 0:
		return
	if b.signature_phase=="signature_telegraph":
		b.signature_phase="signature_shockwave"
		e.signature_timer=Data.FINAL_BOSS.signatureShockwaveSeconds
		b.hazard("wave",e.pos,17,e.signature_timer,Data.FINAL_BOSS.signatureDamage,e.kind)
		b.effects.back().safe=b.safe_pos
	else:
		e.lock=false
		e.special=minf(e.special,2.2)
		e.aux=minf(e.aux,3.6)
		b.signature_phase="mid_skirmish"
		b.fx("orb",b.safe_pos,0.34,Color("#7effb1"),24)

