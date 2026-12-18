extends SceneTree

const ArtAssets := preload("res://art/art_assets.gd")
const Battle := preload("res://combat/battle.gd")
const Campaign := preload("res://domain/campaign.gd")
const Training := preload("res://practice/training.gd")
const IDS := ["chr_hero", "chr_wolf", "chr_slime", "chr_boss1", "vfx_thunder_arc", "vfx_thunder_hit", "env_floor", "env_far"]

class ProbeScenery extends "res://art/scenery.gd":
	var grounds := 0

	func _draw_old_ground() -> void:
		grounds += 1
		super._draw_old_ground()

class ProbeArena extends "res://art/arena.gd":
	var draws := 0
	var trace: Array[String] = []
	var thunder_draws := 0

	func _draw() -> void:
		draws += 1
		trace.clear()
		thunder_draws = 0
		super._draw()

	func _contact_shadow(p: Vector2, s: float, radius: float) -> void:
		trace.append("shadow")
		super._contact_shadow(p, s, radius)

	func _hero(p: Vector2, s: float, side: float, pace: float, shielded: bool, frame: Dictionary = {}) -> void:
		trace.append("hero:old" if frame.is_empty() else "hero:art")
		super._hero(p, s, side, pace, shielded, frame)

	func _enemy(e: Dictionary, frame: Dictionary = {}) -> void:
		trace.append(e.kind + (":old" if frame.is_empty() else ":art"))
		super._enemy(e, frame)

	func _draw_thunder(p: Vector2, to: Vector2, remain: float) -> bool:
		var drawn := super._draw_thunder(p, to, remain)
		thunder_draws += int(drawn)
		if drawn:
			trace.append("thunder")
		return drawn

	func _enemy_art_status(e: Dictionary) -> void:
		trace.append("status:" + e.kind)
		super._enemy_art_status(e)

var failures := 0
var checks := 0
var records := {}

func _initialize() -> void:
	call_deferred("_run")

func _check(ok: bool, description: String) -> void:
	checks += 1
	if not ok:
		failures += 1
		printerr("FAIL: ", description)

func _read_manifest() -> bool:
	var path := ProjectSettings.globalize_path("res://").path_join("../ASSET_MANIFEST.json")
	var manifest = JSON.parse_string(FileAccess.get_file_as_string(path))
	var valid: bool = manifest is Dictionary and manifest.get("schema_version") == "1.1" and manifest.get("assets") is Array
	_check(valid, "manifest JSON root and schema version")
	if not valid:
		return false
	var regions := {}
	for record in manifest.assets:
		var valid_record := ArtAssets.valid_record(record)
		_check(valid_record, "complete V1.1 record")
		if not valid_record:
			continue
		var id: String = record.asset_id
		var path_in_game: String = record.runtime_path
		_check(not records.has(id), "unique id " + id)
		_check(record.processing_status == "imported" and record.license.status == "pending", "imported preview awaiting license approval: " + id)
		_check(FileAccess.file_exists(path.get_base_dir().path_join(record.source_image)), "master exists for " + id)
		for ref in record.reference_images:
			var reference_path := path.get_base_dir().path_join(str(ref.path))
			_check(ref.sha256 is String and FileAccess.file_exists(reference_path) and
				FileAccess.get_sha256(reference_path) == ref.sha256, "reference digest matches " + str(ref.path))
		var import_settings := ConfigFile.new()
		_check(import_settings.load(path_in_game + ".import") == OK and
			import_settings.get_value("params", "compress/mode", -1) == 0, "lossless import for " + id)
		if not record.animation.clips.is_empty():
			_check(import_settings.get_value("params", "process/fix_alpha_border", false) and
				not import_settings.get_value("params", "mipmaps/generate", true) and
				not import_settings.get_value("params", "process/premult_alpha", true), "straight alpha with border repair and no mipmaps: " + id)
		if not regions.has(path_in_game):
			regions[path_in_game] = []
		for clip in record.animation.clips:
			for frame in clip.frames:
				var r: Array = frame.rect
				var rect := Rect2(r[0], r[1], r[2], r[3])
				for other: Rect2 in regions[path_in_game]:
					_check(not rect.grow(2).intersects(other.grow(2)), "two-pixel gutters do not overlap on " + path_in_game)
				regions[path_in_game].append(rect)
				_check(FileAccess.file_exists(path.get_base_dir().path_join(str(frame.source))), "source exists for " + str(frame.source))
				_check(frame.source.ends_with(".png"), "frame source is a PNG")
		records[id] = record
	var complete := records.size() == IDS.size() and records.has_all(IDS)
	_check(complete, "eight entries cover the current production cards")
	return complete

func _imported(art: ArtAssets) -> bool:
	for id in IDS:
		_check(art.has(id), "real imported texture is available for " + id)
		if not art.has(id):
			continue
		var record: Dictionary = records[id]
		var clips: Array = record.animation.clips
		if clips.is_empty():
			var texture := art.still(id)
			_check(texture != null and texture.resource_path == record.runtime_path, "real environment texture " + id)
		for clip in clips:
			var frame := art.sample(id, clip.name, false, 0.0)
			var texture: Texture2D = frame.get("texture")
			_check(texture != null and texture.resource_path == record.runtime_path, "real texture for " + id + "/" + str(clip.name))
	return IDS.all(func(id): return art.has(id))

func _sampling(art: ArtAssets) -> void:
	var right := art.sample("chr_hero", "idle", false, 0.0)
	var left := art.sample("chr_hero", "idle", true, 0.0)
	_check(right.get("rect") == Rect2(2, 2, 160, 160) and left.get("rect") == right.get("rect"), "rectangle excludes gutters")
	_check(not right.get("mirror", true) and left.get("mirror", false), "right frame mirrored only for missing left clip")
	if left.is_empty() or right.is_empty():
		return
	var p := Vector2(20, 40)
	var u := Vector2(12, 72)
	var anchor: Vector2 = right.anchor
	var offset := (u-anchor)/float(right.density)
	var normal := ArtAssets.anchored_transform(p, anchor, Vector2.ONE/right.density)
	var flipped := ArtAssets.anchored_transform(p, anchor, Vector2(-1,1)/left.density)
	_check(normal*anchor == p and flipped*anchor == p, "both directions pin the feet to P")
	_check(normal*u == p+offset and flipped*u == p+Vector2(-offset.x,offset.y), "P + (u-a)/d around the anchor")
	var arc := art.sample("vfx_thunder_arc", "arc", false, 0.0)
	var delta := Vector2(-91, 42)
	var bolt := ArtAssets.anchored_transform(p, arc.anchor, Vector2(delta.length()/(arc.end.x-arc.anchor.x), 1.0/arc.density), delta.angle())
	_check((bolt*Vector2(arc.anchor)).is_equal_approx(p) and (bolt*Vector2(arc.end)).is_equal_approx(p+delta), "rotated arc matches both real endpoints")
	var hit := art.sample("vfx_thunder_hit", "hit", false, 0.0, 1.0)
	var first_hit := art.sample("vfx_thunder_hit", "hit", false, 0.0, 0.0)
	_check(first_hit.get("rect") == Rect2(2, 70, 96, 96) and hit.get("rect") == first_hit.get("rect"),
		"the single hit preview frame holds over the whole effect lifetime")
	var invalid: Dictionary = records.chr_hero.duplicate(true)
	invalid.animation.clips[0].frames[0].rect[0] = 865
	_check(not art.register(invalid, right.texture), "reject region outside imported page")
	invalid = records.chr_hero.duplicate(true)
	invalid.runtime_path = "res://assets/../hero.png"
	_check(not ArtAssets.valid_record(invalid), "reject path traversal")
	invalid = records.chr_hero.duplicate(true)
	invalid.animation.clips[0].frames[0].rect[0] = 0.5
	_check(not ArtAssets.valid_record(invalid), "reject fractional sample coordinates")
	var wrong_size := ImageTexture.create_from_image(Image.create_empty(8, 8, false, Image.FORMAT_RGBA8))
	_check(not art.register(records.chr_hero, wrong_size), "reject texture size that differs from the index")
	var directional: Dictionary = records.chr_hero.duplicate(true)
	var left_clip: Dictionary = directional.animation.clips[0].duplicate(true)
	left_clip.direction = "left"
	directional.animation.clips.append(left_clip)
	var directional_art := ArtAssets.new()
	_check(directional_art.register(directional, right.texture), "explicit left clip accepted")
	_check(not directional_art.sample("chr_hero", "idle", true, 0.0).get("mirror", true), "explicit left clip is used as authored")

func _new_arena() -> ProbeArena:
	var arena := ProbeArena.new()
	arena.scenery.free()
	arena.scenery = ProbeScenery.new()
	root.add_child(arena)
	arena.set_anchors_and_offsets_preset(Control.PRESET_FULL_RECT)
	return arena

func _new_battle(seed: int) -> Battle:
	var campaign := Campaign.new()
	campaign.save_path = ""
	campaign.new_game(seed)
	Training.apply_to(campaign, 7, "thunder", "strong")
	var battle := Battle.new()
	battle.begin(5, campaign.stats(), seed)
	return battle

func _visibility(arena: ProbeArena, legacy_only: bool) -> void:
	var battle := _new_battle(2026)
	var wolf := battle.spawn("wolf", "west", 90, battle.hero_pos+Vector2(54,0))
	var alias := battle.spawn("wolf", "east", 90, battle.hero_pos+Vector2(-58,0))
	battle.spawn("boss1", "north", 90, battle.hero_pos+Vector2(0,-90))
	wolf.mode = "windup"
	wolf.mode_time = 0.18
	wolf.dir = Vector2.LEFT
	battle.stats.seal = {"kind":"thunder", "star":1}
	battle.stats.seal_stats = {}
	battle.stats.gm = {}
	battle.stats.sub_seals = []
	battle.attacks.forms.thunder(battle, "", 1, 1.0, 40.0)
	var lines := battle.effects.filter(func(fx): return fx.kind == "line")
	var main := lines.filter(func(fx): return fx.get("visual", "") == "thunder")
	var seal := lines.filter(func(fx): return not fx.has("visual"))
	_check(main.size() >= 2 and seal.size() >= 1, "actual main cast and triggered thunder seal produce distinct lines")
	for fx in lines:
		_check(fx.life == 0.13 and fx.max_life == 0.13, "line lifetime retained")
	battle.line(battle.hero_pos, wolf.pos, Battle.HERO_COLOR)
	_check(not battle.effects.back().has("visual"), "generic line has no visual marker")
	# FoeAtlas has legacy aliases absent from the current gameplay roster.
	alias.kind = "runner"

	var imported := arena.art
	arena.art.enabled = false
	arena.battle = battle
	await process_frame
	await process_frame
	_check(arena.draws > 0, "Arena draw callback executed")
	for id in IDS:
		_check(not arena.art.has(id), "disabled art is unavailable for " + id)
	var missing: Dictionary = records.chr_hero.duplicate(true)
	missing.runtime_path = "res://assets/__missing_pipeline_test__.png"
	var partial := ArtAssets.new()
	partial._load_index({"schema_version":"1.1", "assets":[missing, records.env_far]}, true)
	_check(not partial.has("chr_hero"), "imported manifest entry with a missing page is skipped")
	_check(arena.trace == ["boss1:old","wolf:old","runner:old","hero:old"], "legacy hero, wolf and boss with no extra shadows")
	_check(arena.thunder_draws == 0 and arena.scenery.get("grounds") > 0, "legacy thunder and battle scenery")
	if legacy_only:
		return

	arena.art = partial
	arena.scenery.set("grounds", 0)
	await process_frame
	await process_frame
	_check(arena.scenery.far_texture != null and not arena.scenery.has_floor and arena.scenery.get("grounds") > 0, "far page alone keeps the old ground")
	imported.enabled = true
	arena.art = imported
	_sampling(arena.art)
	arena.scenery.set("grounds", 0)
	await process_frame
	await process_frame
	_check(arena.trace.slice(0,7) == ["shadow","shadow","shadow","boss1:art","wolf:art","runner:old","hero:art"], "three separate shadows before Y-sorted bodies, shared runner cell stays legacy")
	_check(arena.thunder_draws == main.size(), "only main lightning lines draw arc and hit textures")
	_check(arena.trace.find("thunder") >= 7 and arena.trace.slice(-2) == ["status:wolf","status:boss1"], "air effects precede the replaced actors' status overlays")
	_check(arena.scenery.far_texture != null and arena.scenery.has_floor and arena.scenery.get("grounds") == 0, "new environment suppresses old ground")
	arena.reduced_effects = true
	await process_frame
	await process_frame
	_check(arena.thunder_draws == 0, "reduced effects draws legacy lines")
	arena.reduced_effects = false

	arena.art.enabled = false
	await process_frame
	await process_frame
	_check(arena.trace == ["boss1:old","wolf:old","runner:old","hero:old"] and arena.thunder_draws == 0, "runtime toggle restores legacy actors and lightning")
	_check(arena.scenery.far_texture == null and not arena.scenery.has_floor and arena.scenery.get("grounds") > 0, "runtime toggle invalidates backdrop cache")
	arena.art.enabled = true
	arena.battle = null
	await process_frame
	await process_frame
	_check(arena.trace == ["shadow","hero:art"] and not arena.scenery.in_battle, "menu keeps its hero staging and procedural backdrop")

func _projection(b: Battle) -> Array:
	var effects := []
	for fx: Dictionary in b.effects:
		var state := fx.duplicate()
		state.erase("visual")
		effects.append(state)
	return [b.hero_pos, b.facing, b.report(), b.enemies, effects, b.plan.rng_state,
		b.attacks.timers, b.shield_timer, b.ult_timer, b.invuln, b.armor_break]

func _parity(art_arena: ProbeArena, old_arena: ProbeArena, seed: int) -> void:
	var on := _new_battle(seed)
	var off := _new_battle(seed)
	art_arena.battle = on
	old_arena.battle = off
	var textured_draws := 0
	var steps := 0
	var rewards := 0
	for i in 7200:
		var direction := Vector2.ZERO
		var target := off.target(off.hero_pos, 100.0, false)
		if not target.is_empty() and off.hero_pos.distance_to(target.pos) > 100.0:
			direction = off.hero_pos.direction_to(target.pos)
		for battle in [on, off]:
			battle.move(direction)
			if i % 180 == 60:
				battle.dash()
			if i % 720 == 500:
				battle.overdrive()
			battle.step(1.0/60.0)
		steps += 1
		if i % 8 == 0 or not on.result.is_empty():
			await process_frame
			textured_draws += art_arena.thunder_draws
		var live_on := on.take_live_rewards()
		var live_off := off.take_live_rewards()
		rewards += int(not live_on.is_empty())
		if live_on != live_off or _projection(on) != _projection(off):
			_check(false, "seed %d first authority mismatch at step %d" % [seed, steps])
			return
		if not on.result.is_empty():
			break
	_check(not on.result.is_empty() and textured_draws > 0 and rewards > 0, "seed %d reached settlement, rendered lightning and claimed rewards" % seed)
	print("W5 seed %d: %d identical steps, %s, %d kills, %d reward updates, %d sampled art arcs" % [seed, steps, on.result, on.kills, rewards, textured_draws])

func _run() -> void:
	if not _read_manifest():
		quit(1)
		return
	var arena := _new_arena()
	var legacy_only := "--legacy-art" in OS.get_cmdline_user_args()
	_check(arena.art.enabled != legacy_only, "startup respects the legacy art flag")
	if legacy_only:
		await _visibility(arena, true)
	elif _imported(arena.art):
		await _visibility(arena, false)
		var old := _new_arena()
		old.art.enabled = false
		for seed in [1337, 2026, 9527]:
			await _parity(arena, old, seed)
		old.queue_free()
	arena.queue_free()
	await process_frame
	print("Art pipeline checks=%d failures=%d" % [checks, failures])
	quit(int(failures > 0))
