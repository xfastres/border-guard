extends SceneTree

const Campaign = preload("res://domain/campaign.gd")
const Training = preload("res://practice/training.gd")

var checks := 0
var mismatches := 0

func check(matches: bool, description: String) -> void:
	checks += 1
	if not matches:
		mismatches += 1
		printerr("Mismatch ", description)

func compare(actual: Dictionary, expected: Dictionary, context: String) -> void:
	for key in expected:
		var value = actual.get(key)
		var target = expected[key]
		var matches: bool = value == target
		if target is float or target is int:
			matches = (value is float or value is int) and absf(value - target) <= 0.000001
		check(matches, "%s.%s (native %s, JS %s)" % [context, key, value, target])

func _initialize() -> void:
	var args := OS.get_cmdline_user_args()
	if args.size() != 1:
		printerr("Run node scripts/verify-godot-parity.mjs to generate the JS reference values.")
		quit(1)
		return
	var rows = JSON.parse_string(FileAccess.get_file_as_string(args[0]))
	if not rows is Dictionary or rows.size() != 168:
		printerr("Expected 168 practice presets from JavaScript.")
		quit(1)
		return
	var native_presets: Dictionary = Training.Presets.ROWS
	check(native_presets.size() == rows.size(), "native and JS preset counts")
	var sealed := 0
	for id in rows:
		check(native_presets.has(id), "native preset %s" % id)
		if not native_presets.has(id):
			continue
		var parts: PackedStringArray = id.split("/")
		var game = Campaign.new()
		game.save_path = ""
		game.new_game(2026)
		Training.apply_to(game, int(parts[0]), parts[1], parts[2])
		var stats: Dictionary = game.stats()
		compare(stats, rows[id].hero, id)
		var native_seal: Dictionary = stats.seal_stats
		var expected_seal: Dictionary = rows[id].seal
		check(native_seal.is_empty() == expected_seal.is_empty(), "%s seal presence" % id)
		if not expected_seal.is_empty():
			sealed += 1
			compare(native_seal, expected_seal, "%s.seal" % id)
	if mismatches == 0:
		print("PASS %d practice presets, %d equipped seals, %d checks" % [rows.size(), sealed, checks])
	else:
		printerr("%d/%d checks failed" % [mismatches, checks])
	quit(int(mismatches > 0))
