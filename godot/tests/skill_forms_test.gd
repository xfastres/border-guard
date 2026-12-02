extends SceneTree
const Battle = preload("res://combat/battle.gd")
const Campaign = preload("res://domain/campaign.gd")
var failures := 0

func check(value: bool, description: String):
	if not value:
		failures += 1
		printerr("FAIL: ", description)

func encounter(skill: String, branch: String):
	var c = Campaign.new()
	c.save_path = ""
	c.new_game(2026)
	c.skills = {skill:2}
	c.w10_branch = branch
	c.w10_skill = skill
	c.starter = skill
	var b = Battle.new()
	var stats = c.stats()
	stats.crit = 0
	b.begin(11,stats,2026)
	var enemy = b.spawn("wolf","west",500,b.hero_pos+Vector2.RIGHT*b.UNIT)
	enemy.shield = 0
	return b

func cast(b,skill: String):
	b.attacks._cast(b,skill,2,1.0,1.0,b.stats.w10_branch)

func _initialize():
	var orb = encounter("thunder","th_storm_orb")
	cast(orb,"thunder")
	check(orb.shield==10 and orb.effects.filter(func(p): return p.kind=="shot").size()==2,"two slow piercing orbs")
	orb._update_effects(.16)
	check(orb.shield>10 and orb.enemies[0].slow_time>0 and orb.damage_dealt>0,"orb collision slows, shields and deals damage")
	var pillar = encounter("thunder","th_judgment_pillar")
	cast(pillar,"thunder")
	check(pillar.effects.any(func(p): return p.kind=="pool" and p.source=="thunder" and p.interval==.5),"three-second judgment zone")
	var initial = pillar.damage_dealt
	pillar._update_effects(.51)
	check(pillar.damage_dealt>initial,"judgment zone ticks")
	var circuit = encounter("thunder","th_storm_circuit")
	cast(circuit,"thunder")
	var base = encounter("thunder","")
	cast(base,"thunder")
	check(circuit.damage_dealt>base.damage_dealt,"second chained strike gets its circuit multiplier")
	for branch in ["st_fissure_wave","st_molten_crater","st_glacier_quake","st_aftershock_ring","st_rupture"]:
		var b = encounter("stomp",branch)
		cast(b,"stomp")
		var fields = b.effects.filter(func(p): return p.kind=="pool")
		if branch=="st_fissure_wave":
			check(fields.size()==2 and fields[0].pos!=fields[1].pos,"fissure lays two directional fields")
		if branch=="st_molten_crater":
			check(fields.size()==1 and fields[0].pos==b.hero_pos,"crater persists at caster")
		if branch=="st_glacier_quake":
			check(b.shield==22 and b.enemies[0].slow_time>=3.4,"glacier quake chills and scales shield")
		check(b.damage_dealt>0,"damaging stomp form "+branch)
	var pact = encounter("berserk","bk_crimson_pact")
	pact.hp = pact.max_hp*.4
	cast(pact,"berserk")
	check(pact.damage_dealt==0,"low-health pact waits for overdrive")
	pact.ult_timer=3
	cast(pact,"berserk")
	check(pact.damage_dealt>0 and pact.hp>pact.max_hp*.4,"overdrive releases life-returning strike")
	var blades = encounter("blades","bl_frost_shuriken")
	blades.stats.combos = {"wanjian":true,"ice_blades":true}
	blades.stats.skills.firewave = 2
	var forms = blades.attacks.forms
	var e = blades.enemies[0]
	for i in 3:
		forms.blade_hit(blades,e,"bl_frost_shuriken",e.pos,0,1.0,2,1.0,i>0)
	check(blades.shield==10 and blades.effects.any(func(p): return p.kind=="shot" and p.source=="blades"),"frost shuriken every third orbit contact")
	check(blades.damage_dealt>0,"ice blades shatter a chilled target")
	forms.sword_volley(blades,2.5,0,1.8,3,1,1)
	check(blades.effects.filter(func(p): return p.kind=="shot" and p.source=="combo").size()==3,"wanjian creates blade-centered radial volley")
	var combo = encounter("firewave","")
	combo.stats.combos = {"thunder_fire":true}
	for i in 25: combo.attacks.forms.thunder_fire_hit(combo,combo.enemies[0],{"damage":35})
	check(combo.damage_dealt>0,"thunder-fire projectile contacts can launch a secondary arc")
	if failures==0: print("PASS native W10 lightning, quake, blood pact, blade and combo behaviors")
	quit(1 if failures else 0)
