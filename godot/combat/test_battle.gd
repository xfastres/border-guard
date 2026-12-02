extends SceneTree

const Battle = preload("battle.gd")
const WavePlan = preload("wave_plan.gd")
const Data = preload("combat_data.gd")
var checks:=0
var failures:=0

func check(ok:bool,label:String) -> void:
	checks+=1
	if not ok:
		failures+=1
		printerr("FAIL ",label)

func _initialize() -> void:
	var p=WavePlan.new()
	p.rng_state=2026
	for n in [0.45540769933722913,0.30849614599719644,0.6611574492417276,0.6184752183035016]:
		check(p.roll()==n,"Mulberry32 matches JS")
	# Fixtures are from createWavesSystem(...).buildWaveQueue(w), seed 2026.
	for row in [[1,48,13.719925239825967],[2,53,14.025070512162745],[5,67,16.222775419267332],
		[10,90,18.462463416820107],[20,138,23.412089954429376],[22,140,24.123809124606744],
		[25,164,25.943118453941743],[26,163,26.41851437230909],[27,164,26.82853045146803],
		[28,169,27.10887542007802],[29,179,26.30038447883411],[30,17,10.85]]:
		p.build(row[0],2026,"flame_siege")
		check(p.queue.size()==row[1],"W%d queue count"%row[0])
		check(absf(p.queue.back().at-row[2])<1e-8,"W%d spawn timing"%row[0])
	for w in range(1,31):
		p.build(w,1337)
		var bosses=p.queue.filter(func(x):return x.kind.begins_with("boss"))
		check(bosses.size()==(1 if w%5==0 else 0),"W%d boss schedule"%w)
	var b=Battle.new()
	b.begin(1,{"skills":{"blades":1},"hp":220,"max_hp":220},2026)
	b.move(Vector2.RIGHT)
	b.step(0.2)
	check(b.hero_pos.x>480,"hero movement")
	var start:Vector2=b.hero_pos
	check(b.dash() and absf(start.distance_to(b.hero_pos)-3.8*b.UNIT)<0.01 and b.shield==35,"dash distance and shield")
	check(not b.dash(),"dash respects cooldown")
	check(b.overdrive() and not b.overdrive(),"overdrive cooldown")
	b.move(Vector2.ZERO)
	b.set_goal(Vector2(480,300))
	b.step(1)
	check(b.hero_pos.distance_to(Vector2(480,300))<10,"waypoint")
	for i in 5400:
		b.step(1.0/60)
		if b.result!="":
			break
	check(b.result=="win" and b.kills==48,"W1 starter clears real wave")
	check(b.kill_xp==96 and b.kill_gold<=13,"harvest and gold budget")
	b.begin(2,{"skills":{}},77)
	var elite=b.spawn("elite","west",1,b.hero_pos)
	b.raw_damage(elite,1e9)
	b.step(1.0/60)
	check(b.chest_count==1 and b.kill_materials==1 and b.kill_gold==8,"elite reward")
	var live=b.take_live_rewards()
	check(live.chest_types==["chest"] and live.kill_gold==8 and live.kill_materials==1,"live typed pickups")
	check(b.take_live_rewards().is_empty() and b.report().chest_count==0 and b.report().kill_materials==0,"live credit exactly once")
	b.hurt(1e9,"test")
	check(b.result=="loss" and b.fatal_source=="test","loss records cause")
	b.begin(30,{"skills":{},"hp":1200,"max_hp":1200},2026)
	b.step(1.1)
	var boss:Dictionary=b.enemies.filter(func(e):return e.kind=="boss6").front()
	check(boss.max_hp==Data.FOES.boss6.hp,"final boss source HP")
	b.raw_damage(boss,1e12)
	check(boss.lock and boss.hp==boss.max_hp*0.80,"W30 crossing truncation")
	var snapshot:float=boss.hp
	check(b.raw_damage(boss,1e12)==0 and boss.hp==snapshot,"W30 lock")
	b.hero_pos=b.safe_pos
	b.step(4.9)
	check(not boss.lock and b.signature_phase=="mid_skirmish","W30 unlock")
	b.raw_damage(boss,boss.max_hp*0.46)
	check(boss.final and b.signature_phase=="final_combo","W30 phase at 35%")
	b.raw_damage(boss,1e12)
	check(b.result=="win" and b.enemies.size()>1,"immediate W30 victory")
	b.begin(3,{"skills":{}},2026)
	var shrine:Dictionary=b.effects.filter(func(effect):return effect.kind=="shrine").front()
	b.hero_pos=shrine.pos
	b.step(0.35)
	var guards=b.enemies.filter(func(e):return e.get("shrine",false))
	check(guards.size()==1,"shrine charging")
	b.raw_damage(guards[0],1e9)
	b.hero_pos=guards[0].pos
	b.step(1.0/60)
	check(b.shrine_cleared and b.chest_count==1,"shrine rewards")
	for key in ["blades","firewave","thunder","nova","stomp","berserk","swordlance","sunward"]:
		b.begin(1,{"skills":{key:3},"max_hp":99999},2026)
		var target=b.spawn("elite","west",100,b.hero_pos+Vector2(45,0))
		b.step(2.0)
		check(target.hp<target.max_hp-20,"skill "+key)
		b.begin(1,{"skills":{key:1},"hp":212,"max_hp":212,"crit":0.12+(0.08 if key=="berserk" else 0.0),
			"crit_dmg":1.75,"aspd":1.18 if key=="berserk" else 1.0,"lifesteal":2 if key=="berserk" else 0},2026)
		for tick in 4500:
			b.step(1.0/60)
			if b.result!="":
				break
		print("W1 ",key," ",b.result," ",b.kills," kills / ",snappedf(b.elapsed,0.01),"s / ",snappedf(b.hp,0.1)," HP")
		check(b.result=="win" and b.kills==48,"fresh W1 victory for "+key)
	for w in [5,10,15,20,25,30]:
		b.begin(w,{"skills":{},"max_hp":999999},2026)
		b.step(9)
		check(b.effects.any(func(effect):return effect.kind in ["wave","warn","shot","pool"]) or b.damage_taken>0,"W%d enemy attacks"%w)
	var stamp:=Time.get_ticks_usec()
	b.begin(29,{"skills":{"firewave":4,"blades":3,"swordlance":4},"max_hp":999999},9527)
	for i in 145:
		b.spawn("brute","west",100,b.hero_pos+Vector2.from_angle(i*TAU/145)*3.5*b.UNIT)
	for i in 120:
		b.step(1.0/60)
	print("combat assertions=",checks," failures=",failures," / dense 120 updates (145 enemies) ms=",snappedf((Time.get_ticks_usec()-stamp)/1000.0,0.1))
	quit(1 if failures else 0)

