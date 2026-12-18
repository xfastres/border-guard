extends SceneTree

# Deterministic player using public campaign actions and ordinary combat inputs only.
# godot --headless --path godot --script res://combat/simulate_campaign.gd -- 2026 thunder
const Battle = preload("battle.gd")
const Campaign = preload("res://domain/campaign.gd")
const D = preload("res://domain/catalog.gd")
var starter := "thunder"
var direction := "storm_circuit"

func _initialize() -> void:
	var argv:=OS.get_cmdline_user_args()
	var seed_value:=2026 if argv.is_empty() else int(argv[0])
	if argv.size()>1:
		starter=argv[1]
	var route:Dictionary=D.BUILD_ROUTES[D.SKILL_BUILD_KEYS[starter]]
	direction=route.direction
	var c=Campaign.new()
	c.save_path=""
	c.new_game(seed_value)
	var b=Battle.new()
	print("Natural campaign seed=",seed_value," starter=",starter)
	var run_clock:=0.0
	for wave in range(1,31):
		_pick(c)
		_prepare(c)
		if not c.start_wave():
			printerr("Campaign missed prep action: ",c.choice)
			quit(2)
			return
		b.begin(wave,c.stats(),c.rng_state)
		var ticks:=0
		while b.result=="" and b.elapsed < (600 if wave==30 else 400):
			if ticks%3==0:
				_steer(b)
			if b.ult_cd<=0 and not b.target(b.hero_pos,4.0).is_empty():
				b.overdrive()
			b.step(1.0/30)
			var loot:Dictionary=b.take_live_rewards()
			if not loot.is_empty():
				c.rng_state=b.plan.rng_state
				c.collect_live(loot)
				_pick(c)
				b.apply_stats(c.stats())
				b.plan.rng_state=c.rng_state
			ticks+=1
		c.rng_state=b.plan.rng_state
		run_clock+=b.elapsed
		print("W",wave," ",b.result," ",snappedf(b.elapsed,0.1),"s hp ",roundi(b.hp),"/",roundi(b.max_hp)," kills ",b.kills," level ",c.level,
			" gold ",c.gold," mats ",c.materials," route ",c.w10_branch," ",c.w20_direction," seal ",c.seal.get("kind","")," ",c.seal.get("star",0)," cause ",b.fatal_source)
		if wave==30:
			var bosses:Array=b.enemies.filter(func(e):return e.boss)
			if not bosses.is_empty():
				print("Observed W30 boss HP ",roundi(bosses[0].hp),"/",roundi(bosses[0].max_hp)," phase ",b.signature_phase,
					" close range distance ",snappedf(b.hero_pos.distance_to(bosses[0].pos)/b.UNIT,0.1))
		if b.result=="":
			break
		c.collect_battle(b.report())
		c.finish_wave(b.result=="win",b.kills)
		if b.result=="loss":
			break
	print("Natural campaign phase=",c.phase," reached W",c.wave," combat seconds=",snappedf(run_clock,0.1)," skills=",c.skills)
	# Controlled contrast to the naturally earned late-game loadout above. This
	# diagnostic uses a fresh starter against the same W30 table and input policy.
	var fresh=Campaign.new()
	fresh.save_path=""
	fresh.new_game(seed_value)
	_pick(fresh)
	b.begin(30,fresh.stats(),fresh.rng_state)
	for tick in 3600:
		if b.result!="":
			break
		if tick%3==0:
			_steer(b)
		if b.ult_cd<=0 and not b.target(b.hero_pos,4.0).is_empty():
			b.overdrive()
		b.step(1.0/30)
	var remaining:Array=b.enemies.filter(func(e):return e.kind=="boss6")
	if not remaining.is_empty():
		print("W30 starter control observed ",snappedf(b.elapsed,0.1),"s / ",b.result," / boss HP ",roundi(remaining[0].hp),"/",roundi(remaining[0].max_hp))
	quit()

func _gear_score(g:Dictionary)->float:
	if g.type!="gear":
		return 0
	var tier:int=["common","rare","epic","legend"].find(g.rarity)
	var spec:Dictionary=D.GEARS[g.key]
	var score:float=2.0*tier+g.sourceStage+float(g.enhanceLv)*0.5
	for key in spec.mod:
		if key in ["aspd","crit","dmgPct","critDmg","rangePct"]:
			score+=spec.mod[key]*6
		elif key=="lifesteal":
			score+=spec.mod[key]*0.4
	if g.elem in ["thunder","holy","wind"]:
		score+=1
	for a in g.affixes:
		if a:
			score+=0.65
	return score

func _pick(c) -> void:
	for attempt in 35:
		if c.choice.is_empty():
			return
		var rank:float=-INF
		var chosen:int=-1
		for i in c.offers.size():
			var item=c.offers[i]
			var score:=0.0
			if item is String:
				var order:Array=[starter,"thunder","sunward","firewave","berserk","swordlance","nova","stomp","blades"]
				score=20-order.find(item) if item in order else 0
				if c.choice=="w20" and item==D.BUILD_ROUTES[D.SKILL_BUILD_KEYS[starter]].enhancement:
					score=100
			elif c.choice=="branch":
				score=10 if item.key==D.BUILD_ROUTES[D.SKILL_BUILD_KEYS[starter]].branch else 0
			elif item.get("type","")=="gear":
				score=_gear_score(item)
			if score>rank:
				chosen=i
				rank=score
		if chosen<0 or not c.act("pick/%d/%d"%[c.offer_serial,chosen]):
			return

func _equip(c) -> void:
	for turn in 22:
		if c.bag.is_empty():
			break
		var g:Dictionary=c.bag.front()
		if not c.act("inspect/bag/0"):
			break
		if g.type=="seal":
			if not c.act("use_seal"):
				c.act("sell")
		elif c.gear.size()<4:
			c.act("equip")
		else:
			var low:int=0
			for i in c.gear.size():
				if _gear_score(c.gear[i])<_gear_score(c.gear[low]):
					low=i
			if _gear_score(g)>_gear_score(c.gear[low]):
				c.act("swap/%d"%low)
			else:
				c.act("sell")

func _prepare(c) -> void:
	_equip(c)
	if c.wave>=16 and c.wave<=20 and c.preselect!=direction:
		c.act("direction/"+direction)
	for pass_index in 5:
		var best:Dictionary={}
		var high:float=0.0
		for o in c.shop:
			if o.bought or o.cost>c.gold:
				continue
			var g:Dictionary=o.item
			var score:=0.0
			if g.type=="seal":
				if c.seal.is_empty():
					score=80+(15 if g.kind=="thunder" else 0)
				elif g.kind==c.seal.kind and c.seal.star<c.realm().sealCap:
					score=70+g.star
				elif c.sub_seals.size()<c.realm().subCap:
					score=20
			elif g.type=="gear":
				score=30+_gear_score(g) if c.gear.size()<4 else _gear_score(g)-_gear_score(c.gear[0])
			elif g.type=="pill" and c.hp<c.stats().max_hp*0.7 and "heal" in g.key:
				score=60
			if score>high:
				best=o
				high=score
		if best.is_empty() or not c.act("buy/%d"%best.uid):
			break
		if not c.act("pay"):
			c.act("cancel")
			break
		_equip(c)
	if c.seal.get("star",0)>=3 and c.seal.get("route","")=="":
		c.act("route/standard")
	for i in c.gear.size():
		if c.act("inspect/gear/%d"%i):
			c.act("enhance")
			c.act("cancel")
	_pick(c)

func _steer(b) -> void:
	if b.signature_phase in ["signature_telegraph","signature_shockwave"]:
		b.set_goal(b.safe_pos)
		b.move(Vector2.ZERO)
		return
	var center:=Vector2(480,300)
	var priority:Dictionary=b.target(b.hero_pos,100,true)
	var point:Vector2=b.hero_pos
	var target:Vector2=center
	if not priority.is_empty():
		target=priority.pos
	var candidates:Array=[Vector2.ZERO]
	for k in 16:
		candidates.append(Vector2.from_angle(k*TAU/16))
	var high:float=-INF
	var best:=Vector2.ZERO
	for dir in candidates:
		var pos:Vector2=b.bound(point+dir*0.5*b.UNIT*float(b.stats.get("move_speed",5.55)),1.2)
		var score:float=-absf(pos.distance_to(target)-(3.95 if b.wave==30 else 2.6)*b.UNIT)/b.UNIT
		if b.wave==30:
			# Move tangentially around the boss while staying in automatic attack range.
			score+=float(dir.dot(target.direction_to(point).orthogonal()))*1.5
		score-=pos.distance_to(center)/(20*b.UNIT)
		for e in b.enemies:
			var dist:float=pos.distance_to(e.pos)/b.UNIT
			if dist<1.7:
				score-=(1.7-dist)*5
		for h in b.effects:
			if h.kind in ["warn","pool"] and not h.get("friendly",false) and pos.distance_to(h.pos)<h.radius+0.3*b.UNIT:
				score-=22
			if h.kind=="shot" and not h.friendly and h.life<0.6:
				var end:Vector2=b.bound(h.pos+h.velocity*h.life)
				if pos.distance_to(end)<b.UNIT:
					score-=3
			if h.kind=="orb" and b.hp<b.max_hp*0.8:
				score+=maxf(0,4-pos.distance_to(h.pos)/b.UNIT)
		if score>high:
			high=score
			best=dir
	b.move(best)
	if b.dash_cd<=0 and (high< -5 or (b.wave!=30 and b.hp<b.max_hp*0.75)) and not best.is_zero_approx():
		b.dash()

