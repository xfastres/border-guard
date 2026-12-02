extends RefCounted

const Data = preload("combat_data.gd")
const SC = Data.Catalog.BALANCE.equipment.synergyCombat
const BASE = Data.Catalog.BALANCE.w20Breakthrough.baseEffects

var frost_cd := 0.0
var pulse_cd := 0.0
var ember_cd := 0.0
var shield_charge := 0.0
var frost_active := false
var fire_detonations := 0
var frost_shield_gained := 0.0
var frost_echo_count := 0
var ember_boost := false
var reactive_at := 0.0
var glide_until := 0.0

func mark(b,e:Dictionary,count:int=1,duration:float=4.5) -> void:
	e.mark=mini(3,e.get("mark",0)+count)
	e.mark_until=b.elapsed+duration+(0.8 if b.stats.get("meta_main","")=="main_flame" else 0.0)

func _frost_tier(b) -> int:
	var ids:Array=b.stats.get("synergies",[])
	for id in ids:
		if str(id).begins_with("frost_"):
			if "trio" in id:
				return 3
	for id in ids:
		if str(id).begins_with("frost_"):
			return 2
	return 0

func frost_shield(b,amount:float,seconds:float=4.5,base_cap:float=90) -> void:
	var tier:=_frost_tier(b)
	var cap:float=maxf(base_cap,SC.frostTrioShieldCap if tier==3 else (SC.frostDuoShieldCap if tier==2 else base_cap))
	cap+=b.stats.get("gm",{}).get("frostShieldCapBonus",0)
	if b.stats.get("w20_direction","")=="frost_bastion_counter":
		cap+=BASE.frostBaseShieldCapBonus
	if "destiny_glacial_aegis" in b.stats.get("destiny",{}):
		cap+=40
	var before:float=b.shield
	frost_active=true
	b.grant_shield(minf(cap,b.shield+roundf(amount)),seconds+(0.8 if b.stats.get("meta_main","")=="main_frost" else 0.0))
	var gained:float=b.shield-before
	frost_shield_gained+=gained
	var upgrade:String=b.stats.get("w20_enhancement","")
	if upgrade=="w20_frost_pillar_ward":
		shield_charge+=gained
		if shield_charge>=40:
			shield_charge-=40
			b.attacks._field(b,b.hero_pos,2.35,3.2,22,"nova")
	if (tier==3 or upgrade=="w20_frost_overflow_nova") and before+amount>=cap and b.elapsed>=pulse_cd:
		pulse_cd=b.elapsed+SC.frostTrioActivePulseCd
		pulse(b,SC.frostTrioActivePulseRadius,SC.frostTrioActivePulseDmg+((before+amount-cap)*1.4 if upgrade=="w20_frost_overflow_nova" else 0))

func pulse(b,radius:float,power:float) -> void:
	b.fx("ring",b.hero_pos,radius,Color("#a4f0ff"),0.4)
	for enemy in b.nearby(b.hero_pos,radius):
		b.apply_status(enemy,"frost")
		if not enemy.boss and enemy.mode=="chase":
			enemy.freeze=maxf(enemy.freeze,0.9)
		var amp:=1.0
		if b.stats.get("w20_enhancement","")=="w20_frost_aegis_thorns" and (enemy.boss or enemy.elite):
			amp=1.4
		b.attack(enemy,power*amp*b.stats.get("skill_dmg_mult",1),"frost_echo",false)
		if b.stats.get("w20_enhancement","")=="w20_shared_boss_breaker" and _isolated(b,enemy):
			enemy.vuln=maxf(enemy.vuln,3.5)
			b.attack(enemy,maxf(16,power*0.45),"frost_echo",false)
		if b.stats.get("w20_enhancement","")=="w20_frost_shatter_echo" and enemy.hp>0:
			b.attack(enemy,maxf(18,power*0.55),"frost_echo",false)
	if b.stats.get("w20_enhancement","")=="w20_shared_elemental_echo":
		frost_echo_count+=1
		if frost_echo_count%2==0:
			b.attacks.breaker.elemental_echo(b)
	if b.stats.get("w20_enhancement","")=="w20_brk_tempest_step":
		b.dash_cd=maxf(0,b.dash_cd-0.35)
	if "destiny_glacial_aegis" in b.stats.get("destiny",{}):
		glide_until=b.elapsed+2.5
		b.grant_shield(minf(130,b.shield+14),5)

func enemy_hit(b) -> void:
	if not frost_active or b.shield<=0 or b.elapsed<reactive_at:
		return
	reactive_at=b.elapsed+0.55
	if _frost_tier(b)==3 or b.stats.get("w20_direction","")=="frost_bastion_counter":
		pulse(b,SC.frostTrioHitPulseRadius,SC.frostTrioHitPulseDmg)
	elif b.stats.get("w10_branch","")=="nv_prism_lance":
		pulse(b,2.8,36)

func on_hit(b,e:Dictionary,key:String,hero_hit:bool,marked_before:bool) -> void:
	if key in ["route","fire_echo","frost_echo","perk","combo"] or e.hp<=0:
		return
	var stats:Dictionary=b.stats
	var syn:Array=stats.get("synergies",[])
	var trio:bool="fire_detonate_trio" in syn
	var duo:bool=trio or "fire_detonate_duo" in syn or "fire_ember_duo" in syn or "fire_blast_duo" in syn
	var fire:bool=key in ["fire","firewave","dash"]
	var branch:String=stats.get("w10_branch","")
	var fire_branch:bool=(branch.begins_with("fw_") and key=="firewave") or (branch=="bl_crimson_wheel" and key=="blades")
	var fire_route:bool=stats.get("w20_direction","")=="fire_chain_surge"
	if hero_hit and b.elapsed<b.tactical_until:
		b.tactical_until=-1
		mark(b,e,1,4.8)
		e.slow=maxf(e.slow,.50)
		e.slow_time=maxf(e.slow_time,3)
		if duo or fire_route:
			detonate(b,e,trio,fire_route,1.15,1.9)
		else:
			frost_shield(b,20)
	var chance:float=stats.get("gm",{}).get("fireMarkChance",0)
	if fire_branch or ((duo or fire_route or chance>0) and (hero_hit or fire) and (duo or (fire_route and fire) or b.plan.roll()<chance)):
		mark(b,e)
	if marked_before and (fire_branch or duo or (fire_route and fire)) and b.elapsed>=e.get("detonate_at",0):
		detonate(b,e,trio,fire_route)
	var tier:=_frost_tier(b)
	if tier>0 and (e.slow_time>0 or e.freeze>0) and b.elapsed>=frost_cd:
		frost_cd=b.elapsed+(SC.frostTrioShieldCd if tier==3 else SC.frostDuoShieldCd)
		frost_shield(b,SC.frostTrioShieldGain if tier==3 else SC.frostDuoShieldGain,5 if tier==3 else 4.5)
	var duals:Array=stats.get("dual_resonances",[])
	if "wind_fire" in duals and key in ["wind","swordlance","blades"]:
		e.burn=maxf(e.burn,14)
		e.burn_time=maxf(e.burn_time,3)
		if b.plan.roll()<0.35:
			b.attack(e,14*b.stats.get("dmg_mult",1),"fire_echo",false)
	if "frost_thunder" in duals and key=="thunder" and e.slow_time>0:
		e.vuln=maxf(e.vuln,3)

func _isolated(b,e:Dictionary) -> bool:
	if e.hp<=0 or not (e.boss or e.elite):
		return false
	for o in b.enemies:
		if o.id!=e.id and o.hp>0 and e.pos.distance_to(o.pos)<=3.2*b.UNIT:
			return false
	return true

func detonate(b,e:Dictionary,trio:bool,route:bool,power_mult:float=-1,radius_override:float=-1) -> void:
	if e.hp<=0 or b.elapsed<e.get("detonate_at",0):
		return
	e.detonate_at=b.elapsed+Data.COMBAT.fireDetonateCooldown
	fire_detonations+=1
	var upgrade:String=b.stats.get("w20_enhancement","")
	var lv:int=b.stats.get("skills",{}).get("firewave",1)
	var multiplier:= power_mult if power_mult>0 else float(SC.fireTrioDetonateMult if trio else SC.fireDuoDetonateMult)
	var base:float=roundf((32+lv*14)*b.stats.get("skill_dmg_mult",1)*multiplier)
	var power:float=maxf(10,roundf(base*(1+float(b.stats.get("gm",{}).get("fireDetonateBonus",0)))*(1+maxi(0,e.get("mark",1)-1)*0.25)*Data.COMBAT.fireDetonatePower))
	var radius:float=SC.fireTrioRadius if trio else SC.fireDuoRadius
	if ember_boost:
		power=roundf(power*1.18)
		ember_boost=false
	if radius_override>0:
		radius=radius_override
	if route:
		for o in b.nearby(e.pos,BASE.firePullRadius):
			if o.id!=e.id:
				if not o.boss and o.mode=="chase":
					o.pos=o.pos.move_toward(e.pos,minf(BASE.firePullStrength*b.UNIT,maxf(0,o.pos.distance_to(e.pos)-0.3*b.UNIT)))
				if o.get("mark",0)==0:
					mark(b,o)
	e.mark=1
	b.fx("ring",e.pos,radius,Color("#ff7046"),0.3)
	for o in b.nearby(e.pos,radius):
		b.attack(o,power,"fire_echo",false)
	if trio or route:
		var transfers:int=(SC.fireTrioMaxChains if trio else 0)+(BASE.fireBaseExtraChains if route else 0)+(2 if upgrade=="w20_fire_supernova_chain" else 0)
		var visited:Dictionary={e.id:true}
		var curr:Dictionary=e
		var n:=0
		for k in transfers:
			var closest:Dictionary={}
			var distance:float=SC.fireTrioChainRange*b.UNIT
			for o in b.enemies:
				var d:float=curr.pos.distance_to(o.pos)
				if o.hp>0 and not visited.has(o.id) and o.get("mark",0)>0 and d<distance:
					closest=o
					distance=d
			if closest.is_empty():
				break
			b.line(curr.pos,closest.pos,Color("#ffb467"))
			b.attack(closest,power*pow(SC.fireTrioChainDecay,k+1),"fire_echo",false)
			visited[closest.id]=true
			curr=closest
			n+=1
		if n<transfers and e.hp>0 and (e.boss or e.elite):
			var focus:float=SC.fireTrioFocusMaxTotalRatio if trio else BASE.fireBaseFocusRatio
			if trio and route:
				focus=BASE.fireTrioBonusFocusCap
			if upgrade=="w20_fire_isolated_exec":
				focus=1.45
				e.vuln=maxf(e.vuln,3.5)
			b.attack(e,power*focus,"fire_echo",false)
			if upgrade=="w20_fire_isolated_exec":
				b.attack(e,power*focus*0.48,"fire_echo",false)
	if upgrade=="w20_fire_mark_vortex":
		b.attacks._field(b,e.pos,2.1,2.8,power*0.35,"fire_echo")
	if upgrade=="w20_fire_ember_barrage":
		for i in 4:
			b.missile(e.pos,TAU*i/4,5.6,0.45,power*0.42,"fire_echo",true,2,0.34,Color("#ffa367"))
	if upgrade=="w20_shared_boss_breaker" and _isolated(b,e):
		e.vuln=maxf(e.vuln,3.5)
		b.attack(e,maxf(16,power*0.45),"fire_echo",false)
	if upgrade=="w20_brk_tempest_step":
		b.dash_cd=maxf(0,b.dash_cd-0.35)
	if upgrade=="w20_shared_elemental_echo" and fire_detonations%3==0:
		b.attacks.breaker.elemental_echo(b)
	if "destiny_ember_echo" in b.stats.get("destiny",{}) and b.elapsed>=ember_cd:
		ember_cd=b.elapsed+0.6
		ember_boost=true
		for o in b.nearby(e.pos,2.8):
			mark(b,o)

