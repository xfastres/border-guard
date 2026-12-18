extends "res://domain/campaign_state.gd"

var reroll_cost := 0
var free_used := false
var elem_buys := {}
var selected_item := {}
var transfer_item := {}
var transfer_slot := -1
var transfer_draft := {}
var buy_index := -1

func _pick_element(pool: Array, table: Dictionary):
	var weights := {}
	for key in pool:
		var elem = table[key].elem
		var w = B.metaProgression.mainRewardWeightMultiplier if elem == _main_elem() else 1.0
		if elem == route().get("elem",""): w *= B.economy.gearFocusWeight
		weights[key] = w
	return weighted(weights)

func _rarity() -> String:
	var r = rnd()
	if wave <= 5: return "rare" if r < .28 else "common"
	if wave <= 10: return "epic" if r < .12 else ("rare" if r < .58 else "common")
	if wave <= 20: return "legend" if r < .08 else ("epic" if r < .42 else ("rare" if r < .85 else "common"))
	return "legend" if r < .22 else ("epic" if r < .65 else "rare")

func _make_gear(rarity: String, high: float, excluded := []) -> Dictionary:
	var pool = gear_pool.filter(func(k): return D.GEARS[k].rarity == rarity and k not in excluded)
	if pool.is_empty(): pool = gear_pool.filter(func(k): return k not in excluded)
	var key = _pick_element(pool, D.GEARS)
	return _gear_instance(key,rarity,high)

func _gear_instance(key: String, rarity: String, high: float) -> Dictionary:
	var spec = D.GEARS[key]
	var weights = B.equipment.slotWeights
	var roll = rnd()
	var slots = 1 if roll < weights["1"] else (2 if roll < weights["1"] + weights["2"] else 3)
	var want_high = rnd() < high
	var affixes := []
	var used := []
	var groups := []
	for i in slots:
		var candidates := {}
		for id in affix_pool:
			var a = D.GEAR_AFFIXES[id]
			if id in used or (a.conflictGroup and a.conflictGroup in groups): continue
			var w := 2.0
			if a.rarity == "epic": w = 2.6 if want_high else 1.0
			if a.rarity == "rare": w = 2.2 if want_high else 1.5
			if a.elem == spec.elem: w *= B.economy.affixElementWeight
			if a.elem == _main_elem(): w *= B.metaProgression.mainRewardWeightMultiplier
			candidates[id] = w
		var id = weighted(candidates)
		affixes.append({"id": id, "tier": 1})
		used.append(id)
		groups.append(D.GEAR_AFFIXES[id].conflictGroup)
	serial += 1
	var uid = serial * 10000 + floori(1000 + rnd()*9000)
	return {"type":"gear", "key":key, "baseKey":key, "uid":uid, "name":spec.name, "elem":spec.elem, "rarity":rarity, "sourceStage":stage(), "slotsCount":slots, "affixes":affixes, "enhanceLv":0, "paidGold":0}

func _gear_price(item: Dictionary) -> int:
	var cfg = B.equipment.shopPricing
	var base = cfg.basePriceByRarity[item.rarity]
	return clampi(roundi(base * cfg.stagePriceMult[str(stage())] * (1 + elem_buys.get(item.elem,0) * cfg.sameElemStep)), base, cfg.priceCapByRarity[item.rarity])

func _seal_item(kind: String, star: int) -> Dictionary:
	return {"type":"seal","kind":kind,"elem":D.ARTIFACTS[kind].elem,"name":D.ARTIFACTS[kind].name,"star":star,"prog":0,"route":""}

func _roll_shop():
	var e = B.economy
	shop.clear()
	for i in 4:
		var item: Dictionary
		var cost: int
		if i == 3 and rnd() < e.pillSlotChance:
			var key = pick(D.PILLS.keys())
			item = {"type":"pill","key":key,"name":D.PILLS[key].name}
			cost = D.PILLS[key].cost
		elif i == 2 or (i == 3 and rnd() < (B.endgameRefinement.shopSecondGearChanceW21Plus if wave >= 21 else e.gearSecondSlotChance)):
			item = _make_gear(_rarity(), B.equipment.shopPricing.highRarityAffixChance + (B.endgameRefinement.shopHighRarityAffixBonusW21Plus if wave >= 21 else 0))
			cost = _gear_price(item)
		else:
			var kind = _pick_element(D.ARTIFACTS.keys(), D.ARTIFACTS)
			var star = 1
			var roll = rnd()
			if wave >= 6:
				var high = e.huashenStar3Chance if realm().idx >= 4 else e.tier3Star3Chance
				star = 3 if roll < high else (2 if roll < high + e.tier3Star2Chance else 1)
			item = _seal_item(kind, star)
			var discount = e.discountAmount if star == 1 and wave >= 2 and rnd() < e.discountChance else 0
			cost = maxi(e.priceFloor, roundi(D.ARTIFACTS[kind].cost * [1,e.star2PriceFactor,e.star3PriceFactor][star-1]) - discount)
		serial += 1
		shop.append({"uid":serial * 1000000000 + floori(rnd()*1e9),"item":item,"cost":cost,"bought":false})

func _seal_cap() -> int:
	return mini(5, realm().sealCap + int(perks.get("artifact_overclock",0) >= 2))

func _sub_cap() -> int:
	return mini(2, realm().subCap + int(perks.get("artifact_overclock",0) >= 1))

func _seal_refund(s: Dictionary) -> int:
	var pts = 1 + s.prog
	for i in range(1,s.star): pts += D.SEAL_FUSE_NEED[i]
	return roundi(pts * D.ARTIFACTS[s.kind].cost * B.economy.sealRefundRatio)

func _matching(s: Dictionary) -> Dictionary:
	if seal.get("kind") == s.kind: return seal
	for sub in sub_seals:
		if sub.kind == s.kind: return sub
	return {}

func _store(item: Dictionary):
	if bag.size() < B.progression.bagCapacity: bag.append(item)
	else: stash.append(item)

func _grant_seal(s: Dictionary, replace_main := false, store_only := false):
	var existing = _matching(s)
	if store_only:
		_store(s)
	elif seal.is_empty():
		seal = s
		seal.star = mini(seal.star, _seal_cap())
	elif not existing.is_empty():
		var cap = _seal_cap() if existing == seal else 3
		if existing.star >= cap:
			_store(s)
			return
		existing.prog += [1,2,4][mini(s.star,3)-1]
		while existing.star < cap and existing.prog >= D.SEAL_FUSE_NEED[existing.star]:
			existing.prog -= D.SEAL_FUSE_NEED[existing.star]
			existing.star += 1
		if existing.star == cap: existing.prog = 0
	elif sub_seals.size() < _sub_cap(): sub_seals.append(s)
	elif replace_main:
		gold += _seal_refund(seal)
		seal = s
		seal.star = mini(s.star, _seal_cap())
	else: _store(s)

func gear_label(item: Dictionary) -> String:
	if item.type == "seal": return "%s %d★" % [item.name,item.star]
	if item.type != "gear": return item.name
	return "%s%s · %s" % [item.name, (" +%d" % item.enhanceLv) if item.enhanceLv else "", D.GEAR_RARITY_LABELS[item.rarity]]

func item_text(item: Dictionary) -> String:
	if item.type == "seal": return D.ARTIFACTS[item.kind].desc
	if item.type == "pill": return D.PILLS[item.key].get("desc", "")
	var affix_labels := []
	for a in item.affixes:
		if a: affix_labels.append("%s T%d" % [D.GEAR_AFFIXES[a.id].name,a.tier])
		else: affix_labels.append("空槽")
	return "%s · %d槽 · %s" % [D.GEARS[item.key].desc,item.slotsCount,"、".join(affix_labels)]

func _can_buy(offer: Dictionary) -> bool:
	if offer.bought or offer.cost > gold: return false
	var item = offer.item
	if item.type == "gear": return bag.size() < B.progression.bagCapacity
	if item.type == "seal":
		var existing = _matching(item)
		return existing.is_empty() or existing.star < (_seal_cap() if existing == seal else 3)
	return true

func _shop_actions() -> Array:
	var result := []
	for i in shop.size():
		var o = shop[i]
		var label = "%s · %d金" % [gear_label(o.item),o.cost]
		if o.bought: label += " · 已购"
		var detail = item_text(o.item)
		if o.item.type == "seal" and not seal.is_empty() and _matching(o.item).is_empty() and sub_seals.size() >= _sub_cap():
			detail += " · 替换主印%s，返还%d金" % [seal.name,_seal_refund(seal)]
		result.append(row("buy/%d" % o.uid,label,detail,_can_buy(o),"shop"))
	var cost = 0 if _aux("aux_shop_first_refresh") and not free_used else reroll_cost
	result.append(row("refresh","刷新 · %d金" % cost,"重抽四件货品",gold >= cost,"shop"))
	return result

func _sell_value(g: Dictionary) -> int:
	if g.type == "seal": return maxi(8,roundi(D.ARTIFACTS[g.kind].cost * [1,2,4][g.star-1] * .65))
	var cfg = B.equipment.recycle
	var val = roundi(cfg.sellGoldBase[g.rarity] * B.equipment.sourceStages[g.sourceStage-1].sellMult)
	if g.paidGold > 0: val = mini(val, maxi(1,mini(g.paidGold-1,floori(g.paidGold * cfg.paidGoldSellCapRatio))))
	return val

func _salvage_value(g: Dictionary) -> int:
	if g.type == "seal": return g.star * 2
	var val = roundi(B.equipment.recycle.dismantleMatBase[g.rarity] * B.equipment.sourceStages[g.sourceStage-1].dismantleMult)
	return val + int(_aux("aux_salvage_craft") and g.rarity in ["epic","legend"])

func _gear_actions() -> Array:
	var result := []
	for where in ["gear","bag","stash"]:
		var pool = get(where)
		for i in pool.size():
			var g = pool[i]
			var prefix = {"gear":"已装备","bag":"背包","stash":"暂存"}[where]
			result.append(row("inspect/%s/%d" % [where,i], "%s · %s" % [prefix,gear_label(g)],item_text(g),true,"gear"))
	if not seal.is_empty():
		result.append(row("sellseal/main","出售主印 · %s" % seal.name,"返还%d金" % _seal_refund(seal),true,"gear"))
		if seal.star >= 3 and not seal.route:
			for id in D.SEAL_SPECIALIZATIONS[seal.elem]:
				var spec = D.SEAL_SPECIALIZATIONS[seal.elem][id]
				result.append(row("route/"+id,spec.name+" · %d金" % spec.cost,spec.desc,gold>=spec.cost,"gear"))
	for i in sub_seals.size():
		result.append(row("sellseal/%d" % i,"出售辅印 · "+sub_seals[i].name,"返还%d金" % _seal_refund(sub_seals[i]),true,"gear"))
	return result

func _inspect_actions() -> Array:
	var result := []
	var g = selected_item
	var in_bag = g in bag
	if g in stash:
		result.append(row("retrieve","取回%s" % g.name,"移入背包",bag.size() < B.progression.bagCapacity,"gear"))
	elif g.type == "gear":
		if in_bag:
			if gear.size() < 4: result.append(row("equip","装备 "+g.name,item_text(g),true,"gear"))
			else:
				for i in gear.size():
					result.append(row("swap/%d" % i,"换下 "+gear[i].name,"装备 "+g.name,true,"gear"))
		else: result.append(row("unequip","卸下 "+g.name,"放回背包",bag.size()<B.progression.bagCapacity,"gear"))
		var cfg = B.equipment.materialEnhance
		if g.enhanceLv < cfg.maxEnhanceLv:
			var m = cfg.matCostByNextLv[g.enhanceLv]
			var cost = cfg.goldCostByNextLv[g.enhanceLv]
			result.append(row("enhance","精修至 +%d" % (g.enhanceLv+1),"%d锻材 · %d金" % [m,cost],materials>=m and gold>=cost,"gear"))
		for i in g.affixes.size():
			var a = g.affixes[i]
			if a: result.append(row("source/%d" % i,"转印 · "+D.GEAR_AFFIXES[a.id].name,"选择另一件构装的目标槽位",tokens>=1 and gear.size()+bag.size()>1,"gear"))
	elif in_bag and (_matching(g).size() > 0 or seal.is_empty() or sub_seals.size() < _sub_cap()):
		var same = _matching(g)
		result.append(row("use_seal","铭刻 "+g.name,"合并同系或填入空位",same.is_empty() or same.star < (_seal_cap() if same == seal else 3),"gear"))
	if in_bag:
		result.append(row("sell","出售 · %d金" % _sell_value(g),g.name,true,"gear"))
		result.append(row("salvage","拆解 · %d锻材" % _salvage_value(g),g.name,true,"gear"))
	result.append(row("cancel","返回装备栏","保留当前配置",true,"gear"))
	return result

func _transfer_actions() -> Array:
	var result := []
	var source = transfer_item.affixes[transfer_slot]
	var spec = D.GEAR_AFFIXES[source.id]
	var cfg = B.affixTransfer
	for where in ["gear","bag"]:
		var pool = get(where)
		for j in pool.size():
			var g = pool[j]
			if g.type != "gear" or g.uid == transfer_item.uid: continue
			for k in g.slotsCount:
				var old = g.affixes[k]
				var allowed = true
				for i in g.slotsCount:
					var a = g.affixes[i]
					if i != k and a and (a.id == source.id or (spec.conflictGroup and D.GEAR_AFFIXES[a.id].conflictGroup == spec.conflictGroup)): allowed = false
				var price = cfg.goldCostByAffixRarity[spec.rarity] + (cfg.overwriteGoldExtra if old else 0)
				var count = cfg.baseTokenCost + (cfg.overwriteExtraTokenCost if old else 0)
				var label = "%s · 槽%d" % [g.name,k+1]
				var detail = "%s → %s · %d金 / %d符" % [D.GEAR_AFFIXES[old.id].name if old else "空槽",spec.name,price,count]
				result.append(row("transfer/%s/%d/%d" % [where,j,k],label,detail,allowed and tokens>=count and gold>=price,"gear"))
	result.append(row("cancel","取消转印","保留原词条与资源",true,"gear"))
	return result

func _inventory_act(parts: PackedStringArray) -> bool:
	var g = selected_item
	match parts[0]:
		"buy":
			buy_index = shop.find_custom(func(o): return o.uid == int(parts[1]))
			choice = "purchase"
		"pay":
			var o = shop[buy_index]
			if not _can_buy(o): return false
			o.bought = true
			gold -= o.cost
			var item = o.item
			if item.type == "gear":
				item.paidGold = o.cost
				_store(item)
				elem_buys[item.elem] = elem_buys.get(item.elem,0)+1
				for other in shop:
					if not other.bought and other.item.type == "gear": other.cost = _gear_price(other.item)
			elif item.type == "seal": _grant_seal(item,true)
			else: _pill(item.key)
			choice = ""
			if shop.all(func(offer): return offer.bought): _roll_shop()
		"refresh":
			if _aux("aux_shop_first_refresh") and not free_used: free_used = true
			elif not (perks.get("gold_power",0) >= 2 and rnd() < 0.25):
				gold -= reroll_cost
				reroll_cost += B.economy.rerollIncrement
			_roll_shop()
		"inspect":
			selected_item = get(parts[1])[int(parts[2])]
			choice = "inventory"
		"retrieve":
			stash.erase(g)
			bag.append(g)
			choice = ""
		"equip":
			bag.erase(g)
			gear.append(g)
			choice = ""
		"unequip":
			gear.erase(g)
			bag.append(g)
			choice = ""
		"swap":
			var i = int(parts[1])
			bag[bag.find(g)] = gear[i]
			gear[i] = g
			choice = ""
		"use_seal":
			bag.erase(g)
			_grant_seal(g)
			choice = ""
		"enhance":
			var cfg = B.equipment.materialEnhance
			materials -= cfg.matCostByNextLv[g.enhanceLv]
			gold -= cfg.goldCostByNextLv[g.enhanceLv]
			g.enhanceLv += 1
			for a in g.affixes:
				if a: a.tier = 1 + g.enhanceLv
		"source":
			transfer_item = g
			transfer_slot = int(parts[1])
			choice = "transfer"
		"transfer":
			var target = get(parts[1])[int(parts[2])]
			var idx = int(parts[3])
			var a = transfer_item.affixes[transfer_slot]
			var cfg = B.affixTransfer
			var overwrite = target.affixes[idx] != null
			transfer_draft = {"item":target, "slot":idx, "gold":cfg.goldCostByAffixRarity[D.GEAR_AFFIXES[a.id].rarity] + (cfg.overwriteGoldExtra if overwrite else 0),
				"tokens":cfg.baseTokenCost + (cfg.overwriteExtraTokenCost if overwrite else 0)}
			choice = "transfer_confirm"
		"commit_transfer":
			var target = transfer_draft.item
			var moved = transfer_item.affixes[transfer_slot].duplicate()
			moved.tier = 1 + target.enhanceLv
			gold -= transfer_draft.gold
			tokens -= transfer_draft.tokens
			target.affixes[transfer_draft.slot] = moved
			transfer_item.affixes[transfer_slot] = null
			transfer_draft.clear()
			choice = ""
		"sell","salvage":
			if parts[0] == "sell": gold += _sell_value(g)
			else: materials += _salvage_value(g)
			bag.erase(g)
			choice = ""
		"sellseal":
			if parts[1] == "main":
				gold += _seal_refund(seal)
				seal = {}
			else: gold += _seal_refund(sub_seals.pop_at(int(parts[1])))
		"route":
			gold -= D.SEAL_SPECIALIZATIONS[seal.elem][parts[1]].cost
			seal.route = parts[1]
		_: return false
	return true

# Implemented by the campaign, which owns XP and pickup rewards.
func _pill(_id: String): pass
