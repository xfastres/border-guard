extends SceneTree

const Battle := preload("res://combat/battle.gd")
var errors := 0

func check(value: bool, name_: String) -> void:
	if not value:
		printerr("FAIL ",name_)
		errors += 1

func target(b, offset: Vector2) -> Dictionary:
	return b.spawn("elite","west",300,b.hero_pos+offset)

func make(dir: String, card: String):
	var b = Battle.new()
	b.begin(20,{"w20_direction":dir, "w20_enhancement":card, "max_hp":1000, "crit":0.0,"skills":{"blades":1}},2026)
	b.elapsed = 5.0
	return b

func _initialize() -> void:
	var b = make("wind_stride","w20_wind_pin")
	var front := target(b,Vector2(50,0))
	var rear := target(b,Vector2(100,2))
	var flank := target(b,Vector2(50,65))
	b.attacks.dash_at = b.elapsed
	b.attacks.build_routes.on_hit(b.attacks,b,front,"swordlance")
	check(rear.hp<rear.max_hp and rear.slow_time==2 and flank.hp==flank.max_hp,"wind follows sword path and pins")
	var remain: float = rear.hp
	b.attacks.build_routes.on_hit(b.attacks,b,front,"swordlance")
	check(rear.hp==remain,"one wind relay per dash")
	b = make("storm_circuit","w20_storm_refill")
	front = target(b,Vector2(50,0))
	for i in b.Data.COMBAT.routes.thunder.threshold:
		b.attacks.build_routes.on_hit(b.attacks,b,front,"thunder")
	check(front.hp<front.max_hp and front.charge==2 and front.overload_at>b.elapsed,"storm charge and refill")
	b = make("blood_requital","w20_blood_reserve")
	front=target(b,Vector2(20,0))
	b.attacks.after_overdrive(b)
	var after_cost:float=b.hp
	check(after_cost<1000 and b.shield==32,"blood cost and shield")
	b.attacks.build_routes.on_hit(b.attacks,b,front,"blades")
	check(b.hp>after_cost and b.attacks.blood_debt>=0,"recover paid blood on hit")
	b = make("sanctum_verdict","w20_sanctum_patience")
	front = target(b,Vector2(80,0))
	b.attacks.dash_at=b.elapsed
	var cost:float=b.Data.COMBAT.routes.holy.shieldCost
	b.shield=cost*2
	b.attacks.build_routes.on_hit(b.attacks,b,front,"sunward")
	check(is_equal_approx(b.shield,cost*1.5),"first post-dash verdict discount")
	b.attacks.timers.holy=0
	b.attacks.build_routes.on_hit(b.attacks,b,front,"sunward")
	check(is_equal_approx(b.shield,cost*.5),"discount cannot be reused")
	b = make("","")
	front=target(b,Vector2(50,0))
	b.stats.gm={"stormLoad":.1}
	for i in b.Data.COMBAT.routes.thunder.threshold+2:
		b.attacks.build_routes.on_hit(b.attacks,b,front,"thunder")
	check(front.hp<front.max_hp,"affix unlocks weaker route before W20")
	if errors==0: print("Native route tests passed (8 checks).")
	quit(1 if errors else 0)

