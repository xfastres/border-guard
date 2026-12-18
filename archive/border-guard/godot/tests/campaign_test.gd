extends SceneTree

const Campaign = preload("res://domain/campaign.gd")
var failures := 0

func check(ok: bool, msg: String):
	if not ok:
		printerr("FAIL: "+msg)
		failures += 1

func click_prefix(c, prefix: String) -> bool:
	for option in c.actions():
		if option.enabled and option.id.begins_with(prefix): return c.act(option.id)
	return false

func _initialize():
	var c = Campaign.new()
	c.save_path = ""
	# First shop rows and the following RNG value from createGameSystems().run.startNewRun().
	for sample in [[2026,["frost","thunder","windcord","shatter_maul"],.2784948379267007],
			[1337,["thunder","frost","jade_pendant","thunder"],.20887660374864936],
			[9527,["frost","thunder","smolder_edge","ice_lantern"],.18632648908533156]]:
		c.new_game(sample[0])
		var actual = c.shop.map(func(o): return o.item.get("kind",o.item.get("key","")))
		check(actual==sample[1],"web source seeded first shelf %s %s" % [sample[0],actual])
		check(is_equal_approx(c.rnd(),sample[2]),"seeded gameplay stream %s" % sample[0])
	c.new_game(2026)
	check(c.gold==57 and c.level==1 and c.stats().hp==212,"opening resources")
	check(c.actions().filter(func(a): return a.id.begins_with("pick/")).size()==8,"eight starter choices")
	check(not c.start_wave(),"mandatory starter")
	check(c.act("pick/1/1") and c.starter=="firewave","starter choice")
	var starter_id = "pick/1/1"
	check(not c.act(starter_id),"offer cannot be claimed twice")
	var initial_gold = c.gold
	check(c.act("refresh") and c.gold==initial_gold,"free meta refresh")
	check(c.act("refresh") and c.gold==initial_gold-8,"paid reroll")
	var offer = c.shop[2]
	var buy = "buy/%d" % offer.uid
	check(c.act(buy) and c.gold==initial_gold-8,"purchase preview")
	check(c.act("cancel") and c.bag.is_empty(),"cancel purchase")
	c.gold = 1000
	check(c.act(buy) and c.act("pay") and c.bag.size()==1,"paid gear bag purchase")
	check(c.bag[0].paidGold==offer.cost and c._sell_value(c.bag[0])<offer.cost,"anti-arbitrage")
	check(c.act("inspect/bag/0") and c.act("equip"),"equip")
	c.materials = 100
	var shape = c.gear[0].affixes.duplicate(true)
	check(c.act("inspect/gear/0") and c.act("enhance"),"enhance equipped item")
	check(c.gear[0].affixes[0].id==shape[0].id and c.gear[0].affixes[0].tier==2,"preserve affix IDs")
	c.act("cancel")
	var copy = Campaign.new()
	copy.save_path = ""
	copy.new_game(2026)
	copy.act("pick/1/1")
	var rng_before = copy.rng_state
	var stale_box = copy.actions().filter(func(a): return a.id.begins_with("box/"))[0].id
	check(copy.act("restock") and copy.rng_state==rng_before and not copy.act(stale_box),"free shelf restock and stale box protection")
	check(not copy.place_bet(29) and not copy.place_bet(copy.gold+1),"custom bet boundary")
	copy.gold = 2000
	while copy.choice=="":
		check(copy.place_bet(37),"custom bet")
	var event_id = copy.actions()[0].id
	check(copy.act(event_id) and not copy.act(event_id),"destiny claim once")
	check(copy.start_wave(),"begin live XP test")
	check(copy.collect_live({"kill_xp":copy.xp_next(),"hp":180,"shield":0}) and copy.phase=="battle" and copy.choice=="skill","mid-wave XP opens mandatory skill")
	check(click_prefix(copy,"pick/") and not copy.choice,"resume native combat with skill")
	check(copy.collect_live({"perk_quality":"tian"}) and copy.offers.size()==6 and click_prefix(copy,"pick/"),"explicit legacy perk event")
	check(copy.perks.size()==1,"perk acquisition and stat propagation")
	var forge = Campaign.new()
	forge.save_path = ""
	forge.new_game(1337)
	forge.act("pick/1/1")
	forge.gold = 500
	forge.tokens = 1
	var source = forge._gear_instance("flame_fan","rare",0)
	source.affixes = [{"id":"fire_brand","tier":1}]
	source.slotsCount = 1
	var target = forge._gear_instance("smolder_edge","common",0)
	target.affixes = [{"id":"fire_burst","tier":3},null,{"id":"fire_chain","tier":3}]
	target.slotsCount = 3
	target.enhanceLv = 2
	forge.gear = [source,target]
	check(forge.stats().synergies.size()==1 and forge.stats().synergies[0]=="fire_detonate_trio","global trio replaces duo across items")
	check(forge.act("inspect/gear/0") and forge.act("source/0") and forge.act("transfer/gear/1/1"),"transfer preview")
	check(forge.tokens==1 and forge.gold==500 and source.affixes[0]!=null and forge.act("cancel"),"zero-cost transfer cancel")
	forge.act("inspect/gear/0")
	forge.act("source/0")
	forge.act("transfer/gear/1/1")
	check(forge.act("commit_transfer") and source.affixes[0]==null and target.affixes[1].tier==3 and forge.tokens==0,"atomic transfer uses destination tier")
	forge.wave = 30
	forge.final_prep_left = .01
	forge.seal = forge._seal_item("fire",5)
	forge.choice = "destiny"
	forge.offers = [forge._seal_item("frost",3)]
	while forge.bag.size()<12: forge.bag.append(source.duplicate(true))
	check(forge.tick_final_prep(1) and forge.phase=="battle" and forge.seal.kind=="fire" and forge.stash.size()==1,"timeout safely stores unclaimed seals, retains main")
	var preset_meta = forge.export_meta()
	check(forge.import_meta(preset_meta) and not forge.import_meta('{"schemaVersion":3}'),"web-compatible meta JSON")
	for w in range(1,31):
		check(c.wave==w and c.start_wave(),"start W%d" % w)
		c.collect_battle({"kill_xp":150,"kill_gold":5,"kill_materials":2,"chest_count":int(w%5==0)})
		c.finish_wave(true,10)
		var guard = 0
		while c.choice and guard<30:
			if c.choice=="w10":
				click_prefix(c,"pick/")
				var ids = c.offers.duplicate()
				check(c.act("back_w10") and click_prefix(c,"pick/") and c.offers==ids,"same W10 branch draft after Back")
			if c.choice=="w20":
				var prev = c.offers.duplicate()
				check(c.act("redraw") and c.offers.all(func(k): return k not in prev),"W20 redraw")
			check(click_prefix(c,"pick/"),"resolve "+c.choice)
			guard += 1
		check(guard<30,"choice queue terminates")
		if w==10: check(c.w10_branch!="" and c.realm().idx==2,"W10 breakthrough")
		if w==15: check(c.tokens==1 and c.act("direction/storm_circuit"),"W16 preselect")
		if w==20: check(c.w20_direction=="storm_circuit" and c.w20_enhancement!="","W20 direction and enhancement")
		if w==29: check(c.final_prep_left==90 and not c.tick_final_prep(42),"W30 prep timer")
	check(c.phase=="won" and c.granted_shards>450 and c.meta.stats.totalRuns==1,"victory, milestones and settlement")
	var shards = c.meta.legacyShards
	c.finish_wave(true,10)
	check(c.meta.legacyShards==shards,"idempotent settlement")
	var dir = OS.get_temp_dir().path_join("border-guard-meta-%s" % Time.get_ticks_usec())
	DirAccess.make_dir_recursive_absolute(dir)
	var saved = Campaign.new()
	saved.save_path = dir.path_join("test.json")
	saved.new_game(1)
	for i in 4:
		saved.meta.legacyShards = i + 10
		check(saved._save_meta(),"save replacement %d" % i)
	var loaded = Campaign.new()
	loaded.save_path = saved.save_path
	loaded.new_game(2)
	check(loaded.meta.legacyShards==13,"reload most recent save: %s / %s" % [loaded.meta.legacyShards,loaded.save_error])
	for f in [saved.save_path,saved.save_path+".bak"]:
		DirAccess.remove_absolute(f)
	DirAccess.remove_absolute(dir)
	if failures==0: print("PASS native campaign: shop, equipment, draft, 30 waves, economy, meta persistence")
	quit(1 if failures else 0)

