extends RefCounted

const UI = preload("res://interface/atelier.gd")
const STORE := -2
const EMPTY_SLOT := -1

static func attach(grid:GridContainer,game) -> void:
	var c=game.campaign
	var offer:Dictionary=c.shop[c.buy_index]
	var item:Dictionary=offer.item
	grid.columns=1
	var body:=UI.column(17)
	grid.add_child(UI.expand(body))
	var overview:=UI.panel(20)
	body.add_child(overview)
	var about:=UI.column(9)
	overview.add_child(about)
	about.add_child(UI.label(c.gear_label(item),28,UI.GOLD))
	var description:=UI.label(c.item_text(item),17,UI.PALE)
	description.autowrap_mode=TextServer.AUTOWRAP_WORD_SMART
	about.add_child(description)
	about.add_child(UI.label("售价  %d 金　　 当前金币  %d　　 已穿戴  %d / 4" % [offer.cost,c.gold,c.gear.size()],18,UI.JADE))
	var can_pay:bool=c.actions().any(func(a):return a.id=="pay" and a.enabled)
	var can_equip:bool=can_pay and c.queue.is_empty()
	if c.gear.size()<4:
		var primary:=UI.button("购入并穿戴  ·  使用空槽",finish.bind(game,offer.uid,offer.cost,EMPTY_SLOT,-1),true)
		primary.name="BuyEquip"
		primary.disabled=not can_equip
		body.add_child(primary)
	else:
		body.add_child(UI.label("选择要换下的构装",21,UI.IVORY))
		var slots:=GridContainer.new()
		slots.columns=2
		slots.add_theme_constant_override("h_separation",12)
		slots.add_theme_constant_override("v_separation",9)
		body.add_child(slots)
		for i in c.gear.size():
			var old:Dictionary=c.gear[i]
			var button:=UI.button("槽 %d　·　换下 %s"%[i+1,c.gear_label(old)],finish.bind(game,offer.uid,offer.cost,i,old.uid))
			button.name="SwapSlot%d"%i
			button.disabled=not can_equip
			button.tooltip_text=c.gear_label(old)+"\n"+c.item_text(old)+"\n换下后移入背包"
			slots.add_child(UI.expand(button))
	var controls:=UI.row(12)
	body.add_child(controls)
	var store:=UI.button("仅购入背包",finish.bind(game,offer.uid,offer.cost,STORE,-1))
	store.name="BuyStore"
	store.disabled=not can_pay
	controls.add_child(store)
	controls.add_child(UI.button("取消购买",game._action.bind("cancel")))

static func finish(game,offer_uid:int,price:int,destination:int,old_uid:int) -> bool:
	var c=game.campaign
	if c.phase!="prep" or c.choice!="purchase" or c.buy_index<0 or c.buy_index>=c.shop.size(): return false
	var offer:Dictionary=c.shop[c.buy_index]
	if offer.uid!=offer_uid or offer.cost!=price or offer.item.type!="gear": return false
	if destination!=STORE:
		if not c.queue.is_empty(): return false
		if destination==EMPTY_SLOT:
			if c.gear.size()>=4: return false
		elif destination<0 or destination>=c.gear.size() or c.gear.size()!=4 or c.gear[destination].uid!=old_uid:
			return false
	# pay rechecks funds, whether the offer has sold, and available bag capacity.
	# It appends the gear at this index. The validated equip/swap then runs in the
	# same input callback before the next simulation step or another click.
	var bag_index:int=c.bag.size()
	if not c.act("pay"):
		game._prep()
		return false
	if destination!=STORE:
		var selected:bool=c.act("inspect/bag/%d"%bag_index)
		assert(selected)
		var worn:bool=c.act("equip" if destination==EMPTY_SLOT else "swap/%d"%destination)
		assert(worn)
	c.message=("已收入背包 · " if destination==STORE else "已穿戴 · ")+str(offer.item.name)
	game.group="gear"
	game.sound.play_cue("buy")
	game.automatic_left=4.0
	game._prep()
	return true
