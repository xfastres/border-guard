extends RefCounted

const Base := preload("combat_data.gd").Catalog.BALANCE.w20Breakthrough.baseEffects
var echo_count := 0
var aftershock_at := -1.0
var aftershock_pos := Vector2.ZERO

func land(b, dir: Vector2) -> void:
	var card: String = b.stats.get("w20_enhancement","")
	var boost := 1.30 if card=="w20_brk_vanguard_aegis" and b.shield>0 else 1.0
	_slam(b,b.hero_pos,Base.breakerDashRadius*boost,Base.breakerDashDmgMult,false)
	match card:
		"w20_brk_aftershock_dash":
			aftershock_pos=b.hero_pos
			aftershock_at=b.elapsed+.45
		"w20_brk_tempest_step":
			for i in range(-1,2):
				b.missile(b.hero_pos,dir.angle()+i*.22,16.5*.45,.45,roundf(38*b.stats.get("skill_dmg_mult",1)),"wind",true,3,.34,Color("#9effdc"))
		"w20_shared_elemental_echo":
			echo_count+=1
			if echo_count>=2:
				echo_count=0
				elemental_echo(b)

func update(b) -> void:
	if aftershock_at>=0 and b.elapsed>=aftershock_at:
		aftershock_at=-1
		_slam(b,aftershock_pos,3.8,1.25,true)

func elemental_echo(b) -> void:
	b.fx("ring",b.hero_pos,3.6,Color("#ffe688"),.34)
	for target in b.nearby(b.hero_pos,3.6):
		b.elemental.mark(b,target)
		target.slow=maxf(target.slow,.50)
		target.slow_time=maxf(target.slow_time,3)
		b.attack(target,roundf(44*b.stats.get("skill_dmg_mult",1)),"route",false)
	b.elemental.frost_shield(b,18)

func _slam(b, pos: Vector2, radius: float, mult: float, second: bool) -> void:
	var card: String=b.stats.get("w20_enhancement","")
	var power:=roundf(46*b.stats.get("skill_dmg_mult",1)*mult)
	b.fx("ring",pos,radius,Color("#ffe478" if second else "#d89eff"),.32)
	var targets: Array=b.nearby(pos,radius)
	var priority := false
	var chilled := false
	for target in targets:
		if target.hp<=0: continue
		if second and not target.boss and target.mode=="chase" and target.pos.distance_to(pos)>.4*b.UNIT:
			target.pos=b.bound(target.pos.move_toward(pos,.85*b.UNIT))
		target.vuln=maxf(target.vuln,3)
		if card=="w20_brk_state_resonance":
			b.elemental.mark(b,target)
			target.slow=maxf(target.slow,.55)
			target.slow_time=maxf(target.slow_time,3)
		chilled=chilled or target.slow_time>0 or target.freeze>0
		priority=priority or target.boss or target.elite
		b.attack(target,power,"route",false)
		if target.hp>0 and target.get("mark",0)>0:
			b.elemental.detonate(b,target,"fire_detonate_trio" in b.stats.get("synergies",[]),false,1.10,1.85)
		if card=="w20_brk_elite_hunter" and target.hp>0:
			b.attacks._chain(b,target,roundf(power*.9),2,false)
		if card=="w20_shared_boss_breaker" and target.hp>0 and (target.boss or target.elite) and b.nearby(target.pos,3.2).size()==1:
			target.vuln=maxf(target.vuln,3.5)
			b.attack(target,roundf(power*.65),"route",false)
	if chilled or card=="w20_brk_state_resonance":
		b.elemental.frost_shield(b,Base.breakerDashShieldOnSlow)
	if card=="w20_brk_vanguard_aegis" and not targets.is_empty():
		b.elemental.frost_shield(b,targets.size()*12,4.8)
	if card=="w20_brk_elite_hunter" and priority:
		b.dash_cd=maxf(0,b.dash_cd-1)

