extends Node2D
## High-detail multi-layered ink-outlined 2.5D raster atlas for all non-boss enemy kinds.
const KINDS := ["slime", "wolf", "bomber", "mage", "shaman", "brute", "elite", "totem", "pillar", "void_guard"]
const CELL := 96
const ZOOM := 2
const INK := Color("#0a1419")

static func index_for(kind: String) -> int:
	match kind:
		"wolf", "runner", "hound": return 1
		"bomber": return 2
		"mage": return 3
		"shaman": return 4
		"brute", "guard", "tank": return 5
		"elite": return 6
		"totem": return 7
		"pillar": return 8
		"void_guard": return 9
	return 0

func _draw() -> void:
	var rims := [
		Color("#83d970"), Color("#f6af84"), Color("#6bffa8"), Color("#c988f5"), Color("#ff9854"),
		Color("#d9b477"), Color("#d280ff"), Color("#7be6ff"), Color("#ff78d4"), Color("#b88cff"),
	]
	for i in KINDS.size():
		var mid := Vector2(i + 0.5, 0.5) * CELL * ZOOM
		draw_set_transform(mid + Vector2(0, 18.0 * ZOOM), 0.0, Vector2(ZOOM, ZOOM * 0.45))
		draw_circle(Vector2.ZERO, 20.0, Color(0.02, 0.05, 0.08, 0.65), true, -1, true)
		draw_set_transform(mid, 0.0, Vector2.ONE * ZOOM)
		_draw_kind(KINDS[i], rims[i])

func _poly(coords: Array, fill: Color, outline := INK, width := 1.8) -> void:
	var pts := PackedVector2Array()
	pts.resize(coords.size() >> 1)
	for i in pts.size():
		pts[i] = Vector2(coords[i * 2], coords[i * 2 + 1])
	draw_colored_polygon(pts, fill)
	if width > 0.0:
		var closed := PackedVector2Array(pts)
		closed.append(pts[0])
		draw_polyline(closed, outline, width, true)

func _draw_kind(kind: String, rim: Color) -> void:
	match kind:
		"slime":
			# Frontier Goblin Raider (legacy/fallback when chr_slime sprite is disabled)
			_poly([-12, 6, -15, 19, -7, 21, -4, 10], Color("#4c7c39"))
			_poly([4, 6, 10, 19, 17, 17, 11, 5], Color("#4c7c39"))
			_poly([-13, -10, 11, -10, 13, 10, -11, 10], Color("#5c4430"))
			_poly([-11, -9, 9, -9, 10, 2, -9, 2], Color("#7c5c3f"), INK, 1.3)
			_poly([-16, -24, -6, -16, 4, -18, 13, -24, 10, -10, 8, -2, -8, -2, -10, -10], Color("#67a846"))
			_poly([-8, -15, 7, -15, 9, -6, -7, -6], Color("#81c457"), INK, 1.0)
			draw_circle(Vector2(2, -11), 2.4, Color("#ffe36e"), true, -1, true)
			draw_circle(Vector2(7, -11), 2.1, Color("#ffe36e"), true, -1, true)
			# Curved cleaver
			_poly([11, -2, 26, -11, 29, -4, 21, 5, 12, 3], Color("#b5c2c6"), INK, 1.5)
			draw_line(Vector2(14, -2), Vector2(26, -9), Color("#eef8fa"), 1.2, true)
		"wolf":
			# Fierce Gale Demon Wolf
			_poly([-26, -8, -16, -13, -8, -8, -18, -2], Color("#4e5f70"))
			_poly([-16, 4, -21, 18, -14, 19, -9, 7], Color("#49383f"))
			_poly([6, 4, 10, 19, 16, 18, 13, 4], Color("#49383f"))
			_poly([-20, -6, -8, -13, 9, -12, 16, -4, 11, 8, -12, 9, -18, 2], Color("#66474d"))
			_poly([-16, -6, -4, -12, 10, -11, 12, -5, -4, -3], Color("#b58468"), INK, 1.2)
			# Spiky wind-swept mane
			_poly([-6, -13, 2, -21, 7, -14, 14, -20, 15, -10, 22, -11, 26, -4, 17, 2, 7, 1], Color("#8b635b"))
			_poly([-4, -13, 2, -19, 7, -13, 12, -17, 11, -9], Color("#a2e2d8"), INK, 1.0)
			draw_circle(Vector2(17, -6), 2.3, Color("#ffd15c"), true, -1, true)
		"bomber":
			# Blight Venom Scarab with glowing neon-emerald sac
			for j in 3:
				var x := -11.0 + j * 10.0
				draw_polyline(PackedVector2Array([Vector2(x, -6), Vector2(x - 6, -16), Vector2(x - 2, -22)]), Color("#2b3b36"), 2.6, true)
				draw_polyline(PackedVector2Array([Vector2(x, 6), Vector2(x - 5, 16), Vector2(x + 2, 22)]), Color("#2b3b36"), 2.6, true)
			_poly([-22, -4, -16, -15, 2, -16, 15, -9, 23, -3, 18, 7, 6, 13, -13, 12, -21, 5], Color("#2c423b"))
			# Glowing bloated venom sac
			draw_circle(Vector2(-5, -1), 13.5, Color(0.28, 0.96, 0.56, 0.30), true, -1, true)
			_poly([-17, -3, -11, -12, 1, -12, 7, -3, 2, 8, -11, 8], Color("#42e388"), Color("#164a32"), 1.6)
			_poly([-12, -5, -5, -10, 1, -7, -3, 1, -10, 1], Color("#b8ffd2"), Color("#42e388"), 0.8)
			# Mandibles & eyes
			_poly([16, -8, 28, -12, 24, -4], Color("#879c92"), INK, 1.3)
			_poly([16, 4, 28, 9, 23, 2], Color("#879c92"), INK, 1.3)
			draw_circle(Vector2(16, -4), 2.2, Color("#fff39e"), true, -1, true)
			draw_circle(Vector2(16, 3), 2.2, Color("#fff39e"), true, -1, true)
		"mage":
			# Shadow Bow-Witch
			_poly([-12, 18, -15, 0, -9, -15, 7, -15, 13, 0, 14, 18, 3, 14, -4, 19], Color("#372347"))
			_poly([-10, -10, 6, -10, 10, 10, -9, 10], Color("#5b3a73"), INK, 1.4)
			# Peaked dark hood + glowing amethyst eyes
			_poly([-13, -12, -3, -29, 9, -22, 12, -10, 1, -7], Color("#281736"))
			_poly([-8, -15, -2, -26, 7, -20, 6, -12], Color("#7c4ea1"), INK, 1.2)
			draw_circle(Vector2(3, -15), 2.1, Color("#eb9eff"), true, -1, true)
			draw_circle(Vector2(8, -15), 1.9, Color("#eb9eff"), true, -1, true)
			# Curved Spirit Bow & glowing violet arrow
			draw_arc(Vector2(11, -2), 18.0, -1.25, 1.25, 24, Color("#c7a9db"), 3.2, true)
			draw_arc(Vector2(11, -2), 18.0, -1.25, 1.25, 24, Color("#f2d4ff"), 1.2, true)
			draw_line(Vector2(17, -18), Vector2(17, 14), Color("#cfa4f5", 0.7), 1.2, true)
			draw_line(Vector2(8, -2), Vector2(31, -2), Color("#e6a6ff"), 2.4, true)
			_poly([27, -6, 35, -2, 27, 2], Color("#ffffff"), Color("#c06eff"), 1.2)
		"shaman":
			# Demon-Fire Shaman with horned bone mask & blazing skull staff
			_poly([-14, 19, -17, -2, -8, -14, 9, -14, 15, 0, 13, 19, 2, 14, -5, 19], Color("#4f1f24"))
			_poly([-12, -8, 10, -8, 12, 8, -11, 8], Color("#8c3329"), INK, 1.5)
			# Horned bone mask
			_poly([-14, -22, -9, -31, -4, -20, 5, -20, 11, -31, 14, -21, 9, -9, -9, -9], Color("#e8dcc0"))
			draw_circle(Vector2(-3, -15), 2.4, Color("#ff6b3d"), true, -1, true)
			draw_circle(Vector2(5, -15), 2.4, Color("#ff6b3d"), true, -1, true)
			# Blazing iron brazier staff
			draw_line(Vector2(16, 18), Vector2(21, -18), Color("#5c443a"), 3.4, true)
			draw_circle(Vector2(22, -22), 11.0, Color(1.0, 0.45, 0.16, 0.35), true, -1, true)
			_poly([14, -18, 22, -34, 30, -18, 25, -13, 18, -13], Color("#ff6d2e"), Color("#6b1b12"), 1.4)
			_poly([18, -19, 22, -29, 26, -19, 22, -15], Color("#ffe48a"), Color("#ff9838"), 0.9)
		"brute":
			# Ironclad Orc Juggernaut with horned helm & spiked war-maul
			_poly([-18, 8, -20, 21, -8, 22, -4, 10], Color("#382b27"))
			_poly([4, 8, 9, 22, 20, 20, 16, 7], Color("#382b27"))
			_poly([-22, -14, 20, -14, 22, 11, -20, 11], Color("#5e483f"))
			# Heavy steel-bronze shoulder pauldrons & chestplate
			_poly([-25, -17, -11, -20, -7, -4, -23, -1], Color("#7e8f99"))
			_poly([9, -20, 24, -16, 22, -1, 7, -4], Color("#7e8f99"))
			_poly([-11, -13, 11, -13, 9, 8, -9, 8], Color("#9faeb8"), INK, 1.5)
			# Horned war helm
			_poly([-16, -24, -10, -33, -6, -22, 6, -22, 11, -33, 15, -24, 10, -12, -10, -12], Color("#495863"))
			draw_line(Vector2(-6, -17), Vector2(7, -17), Color("#ff8d54"), 2.6, true)
			# Massive spiked war-maul
			draw_line(Vector2(17, 14), Vector2(28, -22), Color("#5c4636"), 3.6, true)
			_poly([19, -26, 37, -21, 34, -10, 16, -15], Color("#637480"), INK, 1.8)
			_poly([22, -24, 34, -20, 32, -15, 20, -19], Color("#a8bec9"), INK, 1.0)
		"elite":
			# Violet-Flame Commander (imposing armored demonic warlord)
			draw_circle(Vector2(0, -4), 30.0, Color(0.68, 0.28, 0.98, 0.22), true, -1, true)
			_poly([-18, 22, -24, -8, -11, -18, 12, -18, 22, -6, 18, 22, 0, 16], Color("#2e1845"))
			_poly([-16, -14, 16, -14, 14, 12, -14, 12], Color("#552d7a"), Color("#ffd97d"), 1.6)
			# Gilded demonic pauldrons & horned crown helm
			_poly([-26, -18, -11, -22, -8, -5, -24, -3], Color("#793eb0"), Color("#ffe082"), 1.5)
			_poly([10, -22, 26, -18, 23, -3, 8, -5], Color("#793eb0"), Color("#ffe082"), 1.5)
			_poly([-14, -26, -10, -39, -3, -25, 3, -25, 11, -39, 14, -26, 9, -13, -9, -13], Color("#3c1d59"), Color("#ffe082"), 1.6)
			draw_circle(Vector2(-3, -19), 2.5, Color("#ff82e8"), true, -1, true)
			draw_circle(Vector2(5, -19), 2.5, Color("#ff82e8"), true, -1, true)
			# Flaming rune halberd
			draw_line(Vector2(18, 22), Vector2(24, -32), Color("#d4b46a"), 3.2, true)
			_poly([24, -35, 38, -23, 30, -9, 22, -15], Color("#d88cff"), Color("#fff0b5"), 1.6)
		"totem":
			# Tribulation Shield Totem (carved bronze-cyan floating monolith)
			draw_circle(Vector2(0, -4), 26.0, Color(0.32, 0.88, 1.0, 0.22), true, -1, true)
			_poly([-16, 16, 0, 8, 16, 16, 0, 24], Color("#3c5c63"))
			_poly([0, -34, 14, -14, 11, 12, 0, 18, -11, 12, -14, -14], Color("#295363"), Color("#8ef0ff"), 1.8)
			_poly([0, -30, 6, -12, 4, 8, 0, 12, -6, 6, -7, -12], Color("#7be6ff"), Color("#d6fbff"), 1.2)
			draw_arc(Vector2(0, -4), 21.0, -0.5, 4.1, 36, Color("#ffe678", 0.9), 2.0, true)
		"pillar":
			# Abyssal Ward Crystal Pillar (chained magenta spire)
			draw_circle(Vector2(0, -6), 28.0, Color(0.95, 0.30, 0.78, 0.25), true, -1, true)
			_poly([-18, 17, 0, 10, 18, 17, 0, 25], Color("#38233d"))
			_poly([0, -38, 15, -12, 11, 14, 0, 20, -12, 13, -15, -12], Color("#7a2569"), Color("#ffb5eb"), 1.8)
			_poly([0, -34, 2, 14, -9, 10, -12, -12], Color("#f26ad2"), Color("#ffdbf6"), 1.2)
			draw_line(Vector2(-15, -4), Vector2(15, 2), Color("#302a38"), 3.2, true)
			draw_line(Vector2(-14, 6), Vector2(14, -10), Color("#302a38"), 3.2, true)
		"void_guard":
			# Dark-Tide Vanguard (sleek obsidian-violet twin-blade knight)
			_poly([-16, 20, -18, -8, -8, -18, 9, -18, 18, -8, 16, 20, 0, 14], Color("#201833"))
			_poly([-13, -12, 13, -12, 11, 10, -11, 10], Color("#45316e"), Color("#d89eff"), 1.5)
			_poly([-10, -24, 0, -32, 10, -24, 8, -12, -8, -12], Color("#2e204d"), Color("#ff98cc"), 1.5)
			draw_line(Vector2(-5, -18), Vector2(6, -18), Color("#ff66b8"), 2.4, true)
			# Twin glowing crimson-violet blades
			_poly([-14, 0, -34, -12, -28, -2, -12, 6], Color("#d878ff"), Color("#fff0ff"), 1.4)
			_poly([14, 0, 34, -12, 28, -2, 12, 6], Color("#ff6ec7"), Color("#fff0ff"), 1.4)
		_:
			draw_circle(Vector2.ZERO, 16.0, rim, true, -1, true)
