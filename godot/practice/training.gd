extends RefCounted

const Presets := preload("res://practice/presets.gd")
const Data := preload("res://domain/catalog.gd")
const WAVES := [1,7,10,15,20,25,29,30]
const TIERS := ["standard","weak","strong"]

static func apply_to(game, wave: int, route: String, tier: String) -> void:
	var preset: Dictionary = Presets.ROWS["%d/%s/%s" % [wave, route, tier]].duplicate(true)
	game.practice = true
	game.choice = ""
	for key in ["wave","gold","materials","tokens","level","hp","base_hp","skills","starter","gear",
			"w10_skill","w10_branch","preselect","w20_direction","w20_enhancement","destiny"]:
		game.set(key, preset[key])
	game.seal = _seal(game, preset.seal) if preset.seal else {}
	game.sub_seals.clear()
	for sub in preset.sub_seals:
		game.sub_seals.append(_seal(game, sub))
	game._roll_shop()

static func _seal(game, source: Dictionary) -> Dictionary:
	var result: Dictionary = game._seal_item(source.kind, source.star)
	result.route = source.get("route") if source.get("route") else ""
	return result

