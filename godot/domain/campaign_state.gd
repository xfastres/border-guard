extends RefCounted

const D = preload("res://domain/catalog.gd")
const B = D.BALANCE
var save_path := "user://border_guard_meta_v1.json"
var meta: Dictionary = {}
var loadout: Dictionary = {}
var gear_pool: Array = []
var affix_pool: Array = []
var save_error := ""
var protected_save := false
var run_id := ""
var seed_value := 0
var rng_state := 0
var wave := 1
var gold := 0
var materials := 0
var tokens := 0
var phase := "prep"
var choice := ""
var message := ""
var starter := ""
var skills := {}
var perks := {}
var destiny := {}
var w10_branch := ""
var w10_skill := ""
var preselect := ""
var w20_direction := ""
var w20_enhancement := ""
var w20_aux := ""
var w30_aux := ""
var w22_theme := ""
var shrines := 0
var boss_kills := 0
var total_kills := 0
var gambles := 0
var granted_shards := 0
var hp := 0.0
var base_hp := 0.0
var shield := 0.0
var level := 1
var xp := 0
var gear := []
var bag := []
var stash := []
var shop := []
var seal := {}
var sub_seals := []
var seal_essence := 0.0
var serial := 0

# Same uint32 arithmetic as src/core/rng.js. GDScript integers are signed 64-bit.
func rnd() -> float:
	rng_state = (rng_state + 0x6d2b79f5) & 0xffffffff
	var t = ((rng_state ^ (rng_state >> 15)) * (rng_state | 1)) & 0xffffffff
	t = (t ^ (t + ((t ^ (t >> 7)) * (t | 61)))) & 0xffffffff
	return float((t ^ (t >> 14)) & 0xffffffff) / 4294967296.0

func pick(pool: Array):
	return pool[floori(rnd() * pool.size())]

func sample(pool: Array, count: int) -> Array:
	var remaining = pool.duplicate()
	var result := []
	while result.size() < count and not remaining.is_empty():
		result.append(remaining.pop_at(floori(rnd() * remaining.size())))
	return result

func weighted(weights: Dictionary):
	var total := 0.0
	for weight in weights.values():
		total += weight
	var roll = rnd() * total
	for key in weights:
		roll -= weights[key]
		if roll <= 0:
			return key
	return weights.keys().back()

func realm() -> Dictionary:
	var node = B.progression.unlockNodes[0]
	for spec in B.progression.unlockNodes:
		if wave < spec.minWave: continue
		if spec.requireBreakthrough == "w10" and w10_branch.is_empty(): continue
		if spec.requireBreakthrough == "w20" and w20_direction.is_empty(): continue
		node = spec
	return node

func stage() -> int:
	return 1 if wave <= 10 else (2 if wave <= 20 else 3)

func route() -> Dictionary:
	var skill = w10_skill if not w10_skill.is_empty() else starter
	return D.BUILD_ROUTES.get(D.SKILL_BUILD_KEYS.get(skill, ""), {})

func row(id: String, label: String, detail: String, enabled := true, group := "build") -> Dictionary:
	return {"id": id, "label": label, "detail": detail, "enabled": enabled, "group": group}

func _read_meta():
	if not meta.is_empty(): return
	meta = D.DEFAULT_META.duplicate(true)
	if save_path.is_empty(): return
	for path in [save_path,save_path+".bak"]:
		if not FileAccess.file_exists(path): continue
		var parsed = JSON.parse_string(FileAccess.get_file_as_string(path))
		var normalized = _normalize_meta(parsed)
		if not normalized.is_empty():
			meta = normalized
			return
		protected_save = true
		save_error = "传承存档损坏或版本较新，已保留原文件"

func _normalize_meta(raw) -> Dictionary:
	if not raw is Dictionary: return {}
	var version = raw.get("schemaVersion")
	if not (version is int or version is float) or (version!=0 and version!=1): return {}
	var result = D.DEFAULT_META.duplicate(true)
	var cfg = B.metaProgression
	var lists = {"unlockedMain":cfg.mains,"unlockedAux":cfg.auxiliaries,"unlockedPacks":cfg.unlockPacks,"claimedMilestones":cfg.milestones}
	for field in lists:
		var ids = raw.get(field,[])
		if not ids is Array: continue
		for spec in lists[field]:
			if spec.id in ids and spec.id not in result[field]: result[field].append(spec.id)
	var saved_loadout = raw.get("loadout")
	if saved_loadout is Dictionary:
		if saved_loadout.get("main") in result.unlockedMain: result.loadout.main = saved_loadout.main
		if saved_loadout.get("aux") is Array:
			result.loadout.aux.clear()
			var points = 0
			for id in saved_loadout.aux:
				if id not in result.unlockedAux or id in result.loadout.aux: continue
				var cost = _spec_by_id(cfg.auxiliaries,id).costPoints
				if result.loadout.aux.size() < cfg.budget.maxAuxCount and points+cost<=cfg.budget.maxAuxPoints:
					result.loadout.aux.append(id)
					points += cost
	var shards = raw.get("legacyShards",0)
	if shards is int or shards is float: result.legacyShards = maxi(0,int(shards))
	var saved_stats = raw.get("stats")
	if saved_stats is Dictionary:
		for id in result.stats:
			var value = saved_stats.get(id)
			if value is int or value is float: result.stats[id] = maxi(0,int(value))
	var ids = raw.get("settledRunIds")
	if ids is Array: result.settledRunIds = ids.filter(func(id): return id is String and not id.is_empty()).slice(-250)
	if raw.get("lastSettlement") is Dictionary: result.lastSettlement = raw.lastSettlement.duplicate(true)
	return result

func export_meta() -> String:
	_read_meta()
	return JSON.stringify(meta,"  ")

func import_meta(raw: String) -> bool:
	var normalized = _normalize_meta(JSON.parse_string(raw))
	if normalized.is_empty(): return false
	var previous = meta
	var was_protected = protected_save
	protected_save = false
	meta = normalized
	if not _save_meta():
		meta = previous
		protected_save = was_protected
		return false
	if choice=="starter": _sync_pool()
	return true

func retry_save() -> bool:
	return _save_meta()

func _save_meta() -> bool:
	if protected_save: return false
	if save_path.is_empty(): return true
	var out = FileAccess.open(save_path + ".tmp", FileAccess.WRITE)
	if out == null:
		save_error = "传承存档写入失败"
		return false
	out.store_string(JSON.stringify(meta))
	out.flush()
	var write_error = out.get_error()
	out.close()
	if write_error != OK:
		save_error = "传承存档写入失败"
		return false
	var path = ProjectSettings.globalize_path(save_path)
	if FileAccess.file_exists(path):
		if DirAccess.rename_absolute(path, path + ".bak") != OK:
			save_error = "传承备份写入失败"
			return false
	if DirAccess.rename_absolute(path + ".tmp", path) != OK:
		save_error = "传承存档替换失败"
		return false
	save_error = ""
	return true

func _spec_by_id(pool: Array, id: String) -> Dictionary:
	for spec in pool:
		if spec.id == id: return spec
	return {}

func _main_elem() -> String:
	return _spec_by_id(B.metaProgression.mains, loadout.get("main", "")).get("elem", "")

func _aux(id: String) -> bool:
	return id in loadout.get("aux", [])

func _sync_pool():
	loadout = meta.loadout.duplicate(true)
	gear_pool = D.BASE_GEAR_KEYS.duplicate()
	affix_pool = D.BASE_AFFIX_KEYS.duplicate()
	var cfg = B.metaProgression.activePoolControl
	for spec in B.metaProgression.unlockPacks:
		if spec.id not in meta.unlockedPacks or spec.type == "challenge": continue
		var is_gear = spec.type == "gear_pack"
		var pool = gear_pool if is_gear else affix_pool
		var table = D.GEARS if is_gear else D.GEAR_AFFIXES
		var limit = cfg.targetActiveGearPoolSize if is_gear else cfg.targetActiveAffixPoolSize
		for extra in spec.items:
			if extra in pool: continue
			if pool.size() >= limit:
				var fallback = ""
				for key in pool:
					var item = table[key]
					if item.has("unlockPack") or key in ["flame_fan", "frost_mirror"]: continue
					if is_gear and item.elem == _main_elem(): continue
					if not is_gear and item.chain != "general": continue
					if fallback == "": fallback = key
					if (is_gear and item.rarity == table[extra].rarity) or (not is_gear and item.elem != _main_elem()):
						fallback = key
						break
				pool.erase(fallback)
			pool.append(extra)

func _meta_actions() -> Array:
	var result := []
	var lists = [B.metaProgression.mains, B.metaProgression.auxiliaries, B.metaProgression.unlockPacks]
	var fields = ["unlockedMain", "unlockedAux", "unlockedPacks"]
	var points := 0
	for id in meta.loadout.aux:
		points += int(_spec_by_id(lists[1], id).get("costPoints", 0))
	for i in 3:
		for spec in lists[i]:
			var id = spec.id
			var unlocked = id in meta[fields[i]]
			var label = spec.name
			var enabled = true
			if not unlocked:
				label += " · 解锁 %d 碎片" % spec.unlockCost
				enabled = meta.legacyShards >= spec.unlockCost
			elif i == 0:
				enabled = meta.loadout.main != id
				label += " · 已选" if not enabled else " · 选用"
			elif i == 1:
				var active = id in meta.loadout.aux
				enabled = active or (points + spec.costPoints <= B.metaProgression.budget.maxAuxPoints and meta.loadout.aux.size() < B.metaProgression.budget.maxAuxCount)
				label += " · 卸下" if active else " · 携带"
			else:
				label += " · 已解锁"
				enabled = false
			result.append(row("meta/%d/%s" % [i,id], label, spec.desc, enabled, "meta"))
	return result

func _meta_act(group: int, id: String):
	var lists = [B.metaProgression.mains, B.metaProgression.auxiliaries, B.metaProgression.unlockPacks]
	var fields = ["unlockedMain", "unlockedAux", "unlockedPacks"]
	var spec = _spec_by_id(lists[group], id)
	if id not in meta[fields[group]]:
		meta.legacyShards -= spec.unlockCost
		meta[fields[group]].append(id)
	elif group == 0:
		meta.loadout.main = id
	elif group == 1:
		if id in meta.loadout.aux: meta.loadout.aux.erase(id)
		else: meta.loadout.aux.append(id)
	_sync_pool()
	_save_meta()

func _settle(victory: bool):
	if run_id in meta.settledRunIds: return
	var f = B.metaProgression.rewardFormula
	var cleared = 30 if victory else wave - 1
	granted_shards = 0
	if victory or boss_kills > 0 or cleared >= f.minClearedWaveForAnyReward:
		for i in range(1, 4):
			var prefix = "band%d" % i
			var band = f[prefix + "Range"]
			granted_shards += floori(maxi(0, mini(cleared, band[1]) - band[0] + 1) * f[prefix + "PerWave"])
		granted_shards += boss_kills * f.bossKillBonus
		if w10_branch: granted_shards += f.w10BreakthroughBonus
		if w20_direction: granted_shards += f.w20VoucherBonus
		if victory: granted_shards += f.w30VictoryBonus
	for ms in B.metaProgression.milestones:
		if ms.id in meta.claimedMilestones: continue
		var c = ms.condition
		if cleared < c.get("minClearedWave",0) or wave < c.get("minWave",0): continue
		if c.get("w10Breakthrough") and not w10_branch: continue
		if c.get("w20Voucher") and not w20_direction: continue
		if c.get("victory") and not victory: continue
		if c.get("zeroGamble") and gambles > 0: continue
		meta.claimedMilestones.append(ms.id)
		granted_shards += ms.shardReward
	meta.stats.totalRuns += 1
	meta.stats.bestWave = maxi(meta.stats.bestWave, wave)
	meta.stats.shrinesClearedTotal += shrines
	meta.stats.totalLegacyShardsEarned += granted_shards
	if victory:
		meta.stats.victories += 1
		if gambles == 0: meta.stats.noGambleVictories += 1
	meta.legacyShards += granted_shards
	var marks := []
	if "pack_challenge_marks" in meta.unlockedPacks:
		if victory and gambles==0: marks.append("零赌清修")
		if shrines>=3: marks.append("妖碑狩猎")
	meta.settledRunIds.append(run_id)
	meta.settledRunIds = meta.settledRunIds.slice(-250)
	meta.lastSettlement = {"runId":run_id,"victory":victory,"wave":wave,"settledAtWave":wave,"shards":granted_shards,
		"totalShardsGranted":granted_shards,"shardsAfter":meta.legacyShards,"challengeMarks":marks,"loadoutSnapshot":loadout.duplicate(true)}
	_save_meta()
