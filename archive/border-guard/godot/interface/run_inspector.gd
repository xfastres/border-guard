extends RefCounted

const UI = preload("res://interface/atelier.gd")
const D = preload("res://domain/catalog.gd")

static func attach(stack:Container,game) -> void:
	var c=game.campaign
	var stats:Dictionary=c.stats()
	var tabs:=TabContainer.new()
	tabs.name="InspectorTabs"
	tabs.size_flags_vertical=Control.SIZE_EXPAND_FILL
	tabs.add_theme_stylebox_override("panel",UI.box(Color("#11242b"),UI.LINE,13))
	tabs.add_theme_stylebox_override("tab_selected",UI.box(Color("#31423e"),UI.GOLD,10))
	tabs.add_theme_stylebox_override("tab_unselected",UI.box(UI.INK,UI.LINE,10))
	tabs.add_theme_color_override("font_selected_color",UI.GOLD)
	tabs.add_theme_color_override("font_unselected_color",UI.PALE)
	stack.add_child(tabs)
	var attributes:=_tab(tabs,"属性")
	_heading(attributes,"%s  Lv.%d　·　修为 %d / %d"%[c.realm().name,c.level,c.xp,c.xp_next()])
	var grid:=GridContainer.new()
	grid.columns=3
	grid.add_theme_constant_override("h_separation",10)
	grid.add_theme_constant_override("v_separation",9)
	attributes.add_child(grid)
	var metrics:Dictionary={
		"气血":"%d / %d"%[ceili(c.hp),stats.max_hp],"护盾":str(ceili(c.shield)),"移速":"%.2f"%stats.move_speed,
		"神通伤害":"× %.2f"%stats.skill_dmg_mult,"攻击速度":"× %.2f"%stats.aspd,"神通范围":"× %.2f"%stats.skill_range_mult,
		"暴击率":"%.1f%%"%(stats.crit*100),"暴击伤害":"× %.2f"%stats.crit_dmg,"神通冷却":"× %.2f"%stats.skill_cd_mult,
	}
	for key in metrics:
		var tile:=UI.panel(10)
		grid.add_child(UI.expand(tile))
		var body:=UI.column(3)
		tile.add_child(body)
		body.add_child(UI.label(key,15,UI.PALE))
		body.add_child(UI.label(metrics[key],22,UI.IVORY))
	var powers:=_tab(tabs,"神通与灵印")
	_powers(powers,c,stats)
	var gear:=_tab(tabs,"装备")
	_gear(gear,c,stats)
	var intel:=_tab(tabs,"战况情报")
	_intel(intel,game)

static func _tab(tabs:TabContainer,title:String) -> VBoxContainer:
	var scroll:=ScrollContainer.new()
	scroll.name=title
	scroll.horizontal_scroll_mode=ScrollContainer.SCROLL_MODE_DISABLED
	scroll.follow_focus=true
	tabs.add_child(scroll)
	var body:=UI.column(10)
	scroll.add_child(UI.expand(body))
	return body

static func _heading(parent:Control,title:String) -> void:
	parent.add_child(UI.label(title,20,UI.GOLD))

static func _entry(parent:Control,title:String,detail:String="") -> void:
	var line:=UI.column(3)
	parent.add_child(line)
	line.add_child(UI.label(title,18,UI.IVORY))
	if not detail.is_empty():
		var desc:=UI.label(detail,16,UI.PALE)
		desc.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
		line.add_child(desc)

static func _powers(powers:Control,c,s:Dictionary) -> void:
	_heading(powers,"已学神通　%d"%c.skills.size())
	for id in c.skills:
		var lv:int=c.skills[id]
		var spec:Dictionary=D.HERO_SKILLS[id]
		_entry(powers,"%s  Lv.%d"%[spec.name,lv],spec.descriptions[lv-1])
	if c.skills.is_empty(): _entry(powers,"尚待选择起手神通")
	if c.w10_branch:
		for branch in D.W10_SKILL_BRANCHES[c.w10_skill]:
			if branch.key==c.w10_branch: _entry(powers,branch.name,branch.desc)
	if c.w20_direction: _entry(powers,D.W20_DIRECTIONS[c.w20_direction].name,D.W20_DIRECTIONS[c.w20_direction].baseDesc)
	if c.w20_enhancement: _entry(powers,D.W20_ENHANCEMENTS[c.w20_enhancement].name,D.W20_ENHANCEMENTS[c.w20_enhancement].desc)
	for id in s.combos: _entry(powers,D.COMBOS[id].name,D.COMBOS[id].desc)
	_heading(powers,"主印与辅印")
	if c.seal.is_empty():
		_entry(powers,"主印空置")
	else:
		_entry(powers,"主印　"+c.gear_label(c.seal),"伤害 %d　冷却 %.2f 秒　范围 %.1f"%[s.seal_stats.dmg,s.seal_stats.cd,s.seal_stats.range])
	for sub in c.sub_seals: _entry(powers,"辅印　"+c.gear_label(sub),c.item_text(sub))
	for spec in D.DUAL_RESONANCES:
		if spec.key in s.dual_resonances: _entry(powers,spec.name,spec.desc)
	if not c.perks.is_empty() or not c.destiny.is_empty():
		_heading(powers,"道果与天命")
		for id in c.perks:
			var spec:Dictionary=D.PERKS[id]
			_entry(powers,spec.name,spec.d2 if c.perks[id]>=2 else spec.d1)
		for id in c.destiny: _entry(powers,D.DESTINY_ENHANCEMENTS[id].name,D.DESTINY_ENHANCEMENTS[id].desc)

static func _gear(gear:Control,c,s:Dictionary) -> void:
	_heading(gear,"已穿戴 %d / 4　·　背包 %d　·　暂存 %d"%[c.gear.size(),c.bag.size(),c.stash.size()])
	for i in 4:
		if i>=c.gear.size():
			_entry(gear,"槽 %d　·　空置"%(i+1))
			continue
		var item:Dictionary=c.gear[i]
		_entry(gear,"槽 %d　·　%s"%[i+1,c.gear_label(item)],c.item_text(item))
		for affix in item.affixes:
			if affix:
				var spec:Dictionary=D.GEAR_AFFIXES[affix.id]
				_entry(gear,"%s  T%d"%[spec.name,affix.tier],spec.descriptions[affix.tier-1])
	for spec in D.GEAR_SYNERGIES:
		if spec.id in s.synergies: _entry(gear,spec.name,spec.desc)
	for key in s.sets:
		if s.sets[key]>=2:
			var spec:Dictionary=D.GEAR_SETS[key]
			_entry(gear,spec.name,spec.d3 if s.sets[key]>=3 else spec.d2)

static func _intel(intel:Control,game) -> void:
	var c=game.campaign
	_heading(intel,"第 %02d 波　·　守境进度 %d / 30"%[c.wave,game.cleared])
	_entry(intel,"击退 %d　·　击败首领 %d　·　净化妖碑 %d"%[game.run_kills,c.boss_kills,c.shrines])
	if c.wave>=19 and c.wave<=20:
		_entry(intel,"第二十波　·　"+D.BALANCE.w20Breakthrough.bossCore.name,c._boss_intel(D.BALANCE.w20Breakthrough.bossAuxPool,c.w20_aux))
	if c.wave>=29:
		_entry(intel,"第三十波　·　"+D.BALANCE.w30Boss.core.name,c._boss_intel(D.BALANCE.w30Boss.auxPool,c.w30_aux))
	_heading(intel,"逐波记录")
	if game.records.is_empty(): _entry(intel,"守住首波后记录用时、击退和伤害。")
	for i in range(game.records.size()-1,-1,-1):
		var rec:Dictionary=game.records[i]
		_entry(intel,"第 %02d 波　·　%.1f 秒　·　击退 %d"%[rec.wave,rec.elapsed,rec.kills],"造成伤害 %d　承受伤害 %d"%[rec.damage_dealt,rec.damage_taken])
