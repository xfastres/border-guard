extends RefCounted
## Read the production manifest once and cache validated frames for Arena.

const MANIFEST := "ASSET_MANIFEST.json"
const ANCHOR_SPACE := "untrimmed_frame_top_left_px"
const STATUSES := ["planned", "generated", "cleaned", "packed", "imported", "qa_passed", "rework"]
const TIMINGS := ["fps", "duration_ms", "hold_while_mode", "normalized_life"]
var enabled := "--legacy-art" not in OS.get_cmdline_user_args()
var _assets := {}

func load_manifest() -> void:
	_assets.clear()
	var editor := OS.has_feature("editor")
	var directory := ProjectSettings.globalize_path("res://").path_join("..") if editor else OS.get_executable_path().get_base_dir()
	var file := FileAccess.open(directory.path_join(MANIFEST), FileAccess.READ)
	if file == null:
		return
	var json := JSON.new()
	if json.parse(file.get_as_text()) != OK:
		return
	_load_index(json.data, editor)

func _load_index(manifest, editor: bool) -> void:
	if not manifest is Dictionary or manifest.get("schema_version") != "1.1" or not manifest.get("assets") is Array:
		return
	var seen := {}
	for record in manifest.assets:
		if not valid_record(record):
			continue
		var id: String = record.asset_id
		if seen.has(id):
			_assets.erase(id)
			continue
		seen[id] = true
		if record.processing_status not in ["imported", "qa_passed"]:
			continue
		if not editor and (record.processing_status != "qa_passed" or record.license.status != "approved"):
			continue
		var path: String = record.runtime_path
		if editor and not _has_import(path):
			continue
		if ResourceLoader.exists(path, "Texture2D"):
			var texture := ResourceLoader.load(path, "Texture2D") as Texture2D
			if texture != null:
				register(record, texture)

static func _has_import(path: String) -> bool:
	if not FileAccess.file_exists(path) or not FileAccess.file_exists(path + ".import"):
		return false
	var config := ConfigFile.new()
	if config.load(path + ".import") != OK:
		return false
	for key in config.get_section_keys("remap") if config.has_section("remap") else PackedStringArray():
		if (key == "path" or key.begins_with("path.")) and FileAccess.file_exists(str(config.get_value("remap", key))):
			return true
	return false

static func _relative_path(value) -> bool:
	return value is String and not value.is_empty() and not value.is_absolute_path() \
		and ".." not in value.split("/") and not value.contains("\\") and not value.contains(":")

static func _positive(value) -> bool:
	return (value is int or value is float) and is_finite(value) and value > 0

static func _integers(values, count: int) -> bool:
	if not values is Array or values.size() != count:
		return false
	for n in values:
		if (not n is int and not n is float) or not is_finite(n) or n < 0 or n != floorf(n) or n >= 2147483648.0:
			return false
	return true

static func _point(values, size: Vector2) -> bool:
	if not values is Array or values.size() != 2:
		return false
	for i in 2:
		var n = values[i]
		if (not n is int and not n is float) or not is_finite(n) or n < 0 or n > size[i]:
			return false
	return true

static func valid_record(record) -> bool:
	if not record is Dictionary:
		return false
	var id = record.get("asset_id")
	var version = record.get("version")
	if not id is String or RegEx.create_from_string("^[a-z][a-z0-9]*(?:_[a-z0-9]+)*\\z").search(id) == null:
		return false
	if not version is String or RegEx.create_from_string("^(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)\\.(0|[1-9][0-9]*)(?:-[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*)?(?:\\+[0-9A-Za-z-]+(?:\\.[0-9A-Za-z-]+)*)?\\z").search(version) == null:
		return false
	var path = record.get("runtime_path")
	if not _relative_path(record.get("source_image")) or not path is String or not path.begins_with("res://assets/") \
		or not _relative_path(path.trim_prefix("res://assets/")) or not path.ends_with(".png"):
		return false
	var model = record.get("generation_model")
	var prompt = record.get("prompt")
	var refs = record.get("reference_images")
	var license = record.get("license")
	if not model is Dictionary or not model.has_all(["provider", "model", "revision"]) \
		or not prompt is Dictionary or not prompt.get("positive") is String or not prompt.get("negative") is String \
		or not refs is Array or not license is Dictionary \
		or not license.has_all(["status", "model_terms", "reference_rights", "permitted_use"]) \
		or license.status not in ["pending", "approved"] or record.get("processing_status") not in STATUSES:
		return false
	for field in ["provider", "model", "revision"]:
		if model[field] != null and not model[field] is String:
			return false
	for ref in refs:
		if not ref is Dictionary or ref.get("role") not in ["style", "identity", "pose"] or not _relative_path(ref.get("path")) \
			or not ref.get("version") is String or not ref.has("sha256"):
			return false
		if ref.sha256 != null and (not ref.sha256 is String or RegEx.create_from_string("^[a-fA-F0-9]{64}\\z").search(ref.sha256) == null):
			return false
	var dimensions = record.get("dimensions")
	var anchor = record.get("anchor")
	var animation = record.get("animation")
	if not dimensions is Dictionary or not _integers(dimensions.get("frame_px"), 2) \
		or not _integers(dimensions.get("atlas_px"), 2) or not _positive(dimensions.get("texels_per_logic_px")):
		return false
	var size := Vector2(dimensions.frame_px[0], dimensions.frame_px[1])
	var page := Vector2(dimensions.atlas_px[0], dimensions.atlas_px[1])
	if size.x <= 0 or size.y <= 0 or size.x > page.x or size.y > page.y \
		or not anchor is Dictionary or anchor.get("space") != ANCHOR_SPACE or not _point(anchor.get("xy"), size) \
		or not animation is Dictionary or not animation.get("clips") is Array:
		return false
	if id == "vfx_thunder_arc":
		var end = anchor.get("end_xy")
		if not _point(end, size) or end[0] <= anchor.xy[0] or end[1] != anchor.xy[1]:
			return false
	var keys := {}
	for clip in animation.clips:
		if not clip is Dictionary or not clip.get("name") is String or clip.name.is_empty() \
			or clip.get("direction") not in ["left", "right", "neutral"] or not clip.get("loop") is bool \
			or clip.get("timing") not in TIMINGS or not clip.get("frames") is Array or clip.frames.is_empty():
			return false
		var key := [clip.name, clip.direction]
		if keys.has(key) or (clip.timing == "fps" and not _positive(clip.get("fps"))) \
			or (clip.timing == "hold_while_mode" and clip.frames.size() != 1):
			return false
		keys[key] = true
		for i in clip.frames.size():
			var frame = clip.frames[i]
			if not frame is Dictionary or frame.get("index") != i or not _relative_path(frame.get("source")) \
				or not _integers(frame.get("rect"), 4):
				return false
			var rect: Array = frame.rect
			if Vector2(rect[2], rect[3]) != size or rect[0] + rect[2] > page.x or rect[1] + rect[3] > page.y:
				return false
			if clip.timing == "duration_ms" and not _positive(frame.get("duration_ms")):
				return false
	return not animation.clips.is_empty() or size == page

func register(record: Dictionary, texture: Texture2D) -> bool:
	if not valid_record(record) or texture == null:
		return false
	var page := _vector(record.dimensions.atlas_px)
	if texture.get_size() != page:
		return false
	var asset := {"texture": texture, "clips": {}}
	var anchor := _vector(record.anchor.xy)
	var density := float(record.dimensions.texels_per_logic_px)
	var end := _vector(record.anchor.get("end_xy", record.anchor.xy))
	for clip in record.animation.clips:
		var frames := []
		var mirrored_frames := []
		var duration := 0.0
		for frame in clip.frames:
			var r: Array = frame.rect
			if clip.timing == "duration_ms":
				duration += float(frame.duration_ms) / 1000.0
			var data := {
				"texture": texture, "rect": Rect2(r[0], r[1], r[2], r[3]), "anchor": anchor,
				"density": density, "end": end, "mirror": false, "until": duration,
			}
			frames.append(data)
			var mirrored := data.duplicate()
			mirrored.mirror = true
			mirrored_frames.append(mirrored)
		if not asset.clips.has(clip.name):
			asset.clips[clip.name] = {}
		asset.clips[clip.name][clip.direction] = {
			"frames": frames, "mirrored_frames": mirrored_frames,
			"timing": clip.timing, "loop": clip.loop, "fps": clip.get("fps", 0.0),
		}
	_assets[record.asset_id] = asset
	return true

func has(id: String) -> bool:
	return enabled and _assets.has(id)

func still(id: String) -> Texture2D:
	if not has(id) or not _assets[id].clips.is_empty():
		return null
	return _assets[id].texture

## Seconds for timed clips, fraction through the effect for normalized_life.
func sample(id: String, name: String, left: bool, time: float, progress: float = 0.0) -> Dictionary:
	if not has(id):
		return {}
	var directions: Dictionary = _assets[id].clips.get(name, {})
	var direction := "left" if left else "right"
	var clip: Dictionary = directions.get(direction, directions.get("neutral", {}))
	var mirror := clip.is_empty()
	if mirror:
		clip = directions.get("right" if left else "left", {})
	if clip.is_empty():
		return {}
	var frames: Array = clip.mirrored_frames if mirror else clip.frames
	var index := 0
	match clip.timing:
		"normalized_life":
			index = mini(floori(clampf(progress, 0.0, 1.0) * frames.size()), frames.size() - 1)
		"fps":
			var tick := floori(maxf(time, 0.0) * float(clip.fps))
			index = tick % frames.size() if clip.loop else mini(tick, frames.size() - 1)
		"duration_ms":
			var elapsed := maxf(time, 0.0)
			if clip.loop:
				elapsed = fposmod(elapsed, frames.back().until)
			while index < frames.size() - 1 and elapsed >= frames[index].until:
				index += 1
	return frames[index]

static func _vector(xy: Array) -> Vector2:
	return Vector2(xy[0], xy[1])

static func anchored_transform(point: Vector2, anchor: Vector2, scale: Vector2, angle: float = 0.0) -> Transform2D:
	var transform := Transform2D(angle, scale, 0.0, point)
	transform.origin = point - transform.basis_xform(anchor)
	return transform

static func draw_frame(canvas: CanvasItem, frame: Dictionary, point: Vector2, logical_scale: float) -> void:
	var scale := Vector2(-1.0 if frame.mirror else 1.0, 1.0) * (logical_scale / float(frame.density))
	canvas.draw_set_transform_matrix(anchored_transform(point, frame.anchor, scale))
	var source: Rect2 = frame.rect
	canvas.draw_texture_rect_region(frame.texture, Rect2(Vector2.ZERO, source.size), source)
