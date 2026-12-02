extends RefCounted
## Dedicated high-impact 2.5D Boss presentation: ground magic sigils, auras, and unique towering designs for W5..W30.

const INK := Color("#090d14")
const GOLD := Color("#f2cf7e")

static func _poly(canvas: CanvasItem, coords: Array, fill: Color, outline := INK, width := 1.6) -> void:
	var pts := PackedVector2Array()
	pts.resize(coords.size() >> 1)
	for i in pts.size():
		pts[i] = Vector2(coords[i * 2], coords[i * 2 + 1])
	canvas.draw_colored_polygon(pts, fill)
	if width > 0.0:
		var closed := PackedVector2Array(pts)
		closed.append(pts[0])
		canvas.draw_polyline(closed, outline, width, true)

## Draw an imposing rotating demonic rune formation beneath any Boss (in ground perspective).
static func draw_ground_aura(canvas: CanvasItem, pos: Vector2, scale_val: float, radius: float, rim: Color, clock: float, windup: bool, glow_tex: Texture2D) -> void:
	var pulse := 0.85 + 0.15 * sin(clock * (9.0 if windup else 3.2))
	var aura_r := radius * (2.6 if windup else 2.25) * pulse
	if glow_tex:
		canvas.draw_set_transform(pos, 0.0, Vector2(scale_val, scale_val * 0.48))
		var glow_col := Color(rim.r, rim.g, rim.b, 0.48 if windup else 0.28)
		canvas.draw_texture_rect(glow_tex, Rect2(-aura_r, -aura_r, aura_r * 2.0, aura_r * 2.0), false, glow_col)
	canvas.draw_set_transform(pos, 0.0, Vector2(scale_val, scale_val * 0.48))
	var r_outer := radius * 1.95
	var r_inner := radius * 1.45
	var spin := clock * (1.8 if windup else 0.65)
	canvas.draw_arc(Vector2.ZERO, r_outer, spin, spin + TAU - 0.18, 64, Color(rim, 0.88 if windup else 0.62), 2.4, true)
	canvas.draw_arc(Vector2.ZERO, r_inner, -spin * 1.3, -spin * 1.3 + TAU - 0.35, 48, Color(GOLD, 0.65 if windup else 0.40), 1.5, true)
	for i in 8:
		var a := spin + i * TAU / 8.0
		var d := Vector2.from_angle(a)
		canvas.draw_line(d * (r_inner - 2.0), d * (r_outer + 5.0), Color(rim, 0.78), 1.8, true)
		if i % 2 == 0:
			var tip := d * (r_outer + 9.0)
			var side := d.orthogonal() * 3.5
			canvas.draw_colored_polygon(PackedVector2Array([tip, d * (r_outer + 1.0) + side, d * (r_outer + 1.0) - side]), Color(GOLD, 0.85))

## Towering bespoke 2.5D Boss bodies for bosses without AI sprites yet (boss2..boss6) and boss1 legacy fallback.
## Drawn in local space with origin at feet (0, 0), body rising cleanly upward to ~y=-56..-74 before scale.
static func draw_procedural_boss(canvas: CanvasItem, kind: String, rim: Color, clock: float, windup: bool, glow_tex: Texture2D) -> void:
	var pulse := 0.5 + 0.5 * sin(clock * (12.0 if windup else 4.2))
	var core := Color("#fff0b5").lerp(rim, 0.35)
	match kind:
		"boss2":
			# W10 暗影死灵王 — Floating Shadow Lich Sovereign with crescent soul-scythe
			var hover := sin(clock * 3.4) * 3.5
			if glow_tex:
				canvas.draw_texture_rect(glow_tex, Rect2(-44, -76 + hover, 88, 88), false, Color(0.62, 0.25, 0.96, 0.32 + 0.14 * pulse))
			# Flowing spectral cloak
			_poly(canvas, [-22, -4 + hover, -28, -28 + hover, -16, -46 + hover, 16, -46 + hover, 26, -24 + hover, 20, -2 + hover, 9, -10 + hover, 0, 1 + hover, -10, -9 + hover], Color("#1f1230"), Color("#a86bff"), 1.8)
			_poly(canvas, [-14, -44 + hover, 14, -44 + hover, 16, -14 + hover, 0, -6 + hover, -15, -14 + hover], Color("#3f2066"), GOLD, 1.3)
			# Horned skeletal crown & skull visage
			_poly(canvas, [-13, -52 + hover, -16, -68 + hover, -6, -57 + hover, 0, -70 + hover, 6, -57 + hover, 16, -68 + hover, 13, -52 + hover], GOLD, INK, 1.5)
			_poly(canvas, [-11, -55 + hover, 11, -55 + hover, 9, -40 + hover, 0, -36 + hover, -9, -40 + hover], Color("#e5dec8"), INK, 1.6)
			canvas.draw_circle(Vector2(-4, -48 + hover), 2.8, Color("#7dffcc"), true, -1, true)
			canvas.draw_circle(Vector2(5, -48 + hover), 2.8, Color("#7dffcc"), true, -1, true)
			# Giant soul-reaping crescent scythe
			canvas.draw_line(Vector2(20, -4 + hover), Vector2(26, -64 + hover), Color("#634c42"), 3.6, true)
			_poly(canvas, [25, -66 + hover, 48, -58 + hover, 44, -44 + hover, 32, -52 + hover, 23, -54 + hover], Color("#d89eff"), Color("#ffffff"), 1.6)
			# Orbiting ghost wisps
			for i in 3:
				var a := clock * 2.4 + i * TAU / 3.0
				var orb := Vector2(cos(a) * 32.0, -34.0 + hover + sin(a) * 10.0)
				canvas.draw_circle(orb, 4.2, Color("#a2ffdb", 0.9), true, -1, true)
		"boss3":
			# W15 毁灭泰坦 — Colossal Crimson-Bronze Armored War Titan
			if glow_tex:
				canvas.draw_texture_rect(glow_tex, Rect2(-52, -82, 104, 96), false, Color(1.0, 0.24, 0.24, 0.30 + 0.16 * pulse))
			# Heavy armored pillar legs
			_poly(canvas, [-22, -20, -25, 0, -9, 2, -6, -18], Color("#382b2e"), GOLD, 1.5)
			_poly(canvas, [6, -18, 9, 2, 25, 0, 22, -20], Color("#382b2e"), GOLD, 1.5)
			# Massive torso + blazing molten furnace chest
			_poly(canvas, [-26, -54, 26, -54, 22, -16, -22, -16], Color("#4d2028"), GOLD, 1.8)
			_poly(canvas, [-12, -46, 12, -46, 9, -25, -9, -25], Color("#ff4633"), Color("#fff2a6"), 1.4)
			canvas.draw_circle(Vector2(0, -35), 7.5 + pulse * 2.0, Color("#ffe38a"), true, -1, true)
			# Fortress-sized spiked shoulder pauldrons
			_poly(canvas, [-42, -56, -24, -68, -16, -42, -36, -34], Color("#692930"), GOLD, 1.8)
			_poly(canvas, [16, -42, 24, -68, 42, -56, 36, -34], Color("#692930"), GOLD, 1.8)
			# Horned iron war-helm
			_poly(canvas, [-14, -62, -20, -76, -8, -66, 0, -74, 8, -66, 20, -76, 14, -62, 10, -50, -10, -50], Color("#332329"), GOLD, 1.6)
			canvas.draw_line(Vector2(-7, -57), Vector2(7, -57), Color("#fff09c"), 3.2, true)
			# Colossal jagged greatsword
			_poly(canvas, [28, -28, 46, -66, 52, -58, 36, -18], Color("#ff7066"), Color("#fff3bd"), 1.8)
			canvas.draw_line(Vector2(22, -30), Vector2(36, -22), GOLD, 3.6, true)
		"boss4":
			# W20 天劫魔尊 — Winged Tribulation Demon Lord wreathed in lightning
			var flap := sin(clock * 5.0) * 4.0
			if glow_tex:
				canvas.draw_texture_rect(glow_tex, Rect2(-56, -88, 112, 104), false, Color(1.0, 0.18, 0.56, 0.34 + 0.16 * pulse))
			# Massive jagged demon wings
			_poly(canvas, [-14, -44, -52, -74 + flap, -44, -46 + flap, -54, -32 + flap, -20, -28], Color("#3b102e"), Color("#ff5ea8"), 1.8)
			_poly(canvas, [14, -44, 52, -74 + flap, 44, -46 + flap, 54, -32 + flap, 20, -28], Color("#3b102e"), Color("#ff5ea8"), 1.8)
			# Armored demonic body
			_poly(canvas, [-16, -18, -19, 0, -7, 2, -4, -16], Color("#2b1229"), GOLD, 1.4)
			_poly(canvas, [4, -16, 7, 2, 19, 0, 16, -18], Color("#2b1229"), GOLD, 1.4)
			_poly(canvas, [-20, -52, 20, -52, 17, -15, -17, -15], Color("#5c193f"), GOLD, 1.8)
			# Grand tribulation horns & crown
			_poly(canvas, [-15, -58, -28, -80, -9, -64, 0, -73, 9, -64, 28, -80, 15, -58, 10, -48, -10, -48], Color("#361029"), GOLD, 1.8)
			canvas.draw_circle(Vector2(-4, -55), 2.8, Color("#ffe98a"), true, -1, true)
			canvas.draw_circle(Vector2(5, -55), 2.8, Color("#ffe98a"), true, -1, true)
			# Crackling heavenly tribulation arcs around shoulders
			for i in 4:
				var a := clock * 4.0 + i * TAU / 4.0
				var p1 := Vector2(cos(a) * 26.0, -44.0 + sin(a) * 14.0)
				var p2 := Vector2(cos(a + 0.8) * 34.0, -44.0 + sin(a + 0.8) * 18.0)
				canvas.draw_line(p1, (p1 + p2) * 0.5 + Vector2(0, -5), Color("#ffffff", 0.92), 1.8, true)
				canvas.draw_line((p1 + p2) * 0.5 + Vector2(0, -5), p2, Color("#ff8ce0", 0.92), 1.8, true)
		"boss5":
			# W25 玄冥妖皇 — Imperial Obsidian-Violet Demon Emperor with celestial halo
			var hover := sin(clock * 2.8) * 3.0
			if glow_tex:
				canvas.draw_texture_rect(glow_tex, Rect2(-58, -94 + hover, 116, 110), false, Color(0.76, 0.26, 1.0, 0.34 + 0.16 * pulse))
			# Imperial golden-violet celestial ring behind head
			canvas.draw_arc(Vector2(0, -56 + hover), 28.0, clock * 0.8, clock * 0.8 + TAU - 0.12, 54, GOLD, 2.8, true)
			canvas.draw_arc(Vector2(0, -56 + hover), 33.0, -clock * 1.1, -clock * 1.1 + TAU - 0.25, 54, Color("#d880ff", 0.85), 1.6, true)
			# Flowing imperial battle robes
			_poly(canvas, [-28, -2 + hover, -32, -32 + hover, -18, -54 + hover, 18, -54 + hover, 32, -32 + hover, 28, -2 + hover, 10, -10 + hover, 0, 2 + hover, -10, -10 + hover], Color("#26123d"), GOLD, 1.8)
			_poly(canvas, [-14, -50 + hover, 14, -50 + hover, 12, -10 + hover, -12, -10 + hover], Color("#6727a6"), Color("#ffe89c"), 1.4)
			# Imperial horned diadem
			_poly(canvas, [-16, -60 + hover, -24, -78 + hover, -8, -66 + hover, 0, -82 + hover, 8, -66 + hover, 24, -78 + hover, 16, -60 + hover, 10, -48 + hover, -10, -48 + hover], Color("#3c1763"), GOLD, 1.8)
			canvas.draw_circle(Vector2(-4, -56 + hover), 2.8, Color("#a3f5ff"), true, -1, true)
			canvas.draw_circle(Vector2(5, -56 + hover), 2.8, Color("#a3f5ff"), true, -1, true)
		"boss6":
			# W30 深渊主宰 — Ultimate Apocalyptic Crimson-Gold Abyssal Overlord
			var hover := sin(clock * 3.0) * 4.5
			if glow_tex:
				canvas.draw_texture_rect(glow_tex, Rect2(-68, -102 + hover, 136, 120), false, Color(1.0, 0.12, 0.26, 0.40 + 0.18 * pulse))
			# Rotating Abyssal Eclipse Halo
			canvas.draw_arc(Vector2(0, -56 + hover), 38.0, clock * 1.1, clock * 1.1 + TAU - 0.08, 64, Color("#ff3b5c"), 3.2, true)
			canvas.draw_arc(Vector2(0, -56 + hover), 43.0, -clock * 1.4, -clock * 1.4 + TAU - 0.22, 64, GOLD, 2.0, true)
			# Six fanned blazing crimson-gold ruin blades / wings
			for side: float in [-1.0, 1.0]:
				for idx in 3:
					var ang: float = (-0.95 + idx * 0.42) * side + sin(clock * 3.5 + idx) * 0.06
					var base := Vector2(side * 16.0, -44.0 + hover + idx * 8.0)
					var tip := base + Vector2(side * (40.0 - idx * 4.0), -26.0 + idx * 14.0).rotated(ang * 0.12)
					var mid := (base + tip) * 0.5 + Vector2(0, -6.0)
					_poly(canvas, [base.x, base.y, mid.x, mid.y, tip.x, tip.y, mid.x, mid.y + 9.0], Color("#7a1026"), Color("#ffdb80"), 1.6)
			# Titanic obsidian-crimson sovereign body
			_poly(canvas, [-26, -6 + hover, -30, -42 + hover, -18, -58 + hover, 18, -58 + hover, 30, -42 + hover, 26, -6 + hover, 0, 4 + hover], Color("#1f0912"), Color("#ff4763"), 2.0)
			_poly(canvas, [-14, -52 + hover, 14, -52 + hover, 11, -14 + hover, 0, -4 + hover, -11, -14 + hover], Color("#541022"), GOLD, 1.5)
			# Shattered void crown & triple blazing eyes
			_poly(canvas, [-18, -62 + hover, -28, -86 + hover, -10, -70 + hover, 0, -90 + hover, 10, -70 + hover, 28, -86 + hover, 18, -62 + hover, 11, -50 + hover, -11, -50 + hover], Color("#2e0a16"), GOLD, 2.0)
			canvas.draw_circle(Vector2(-6, -58 + hover), 2.8, Color("#fff299"), true, -1, true)
			canvas.draw_circle(Vector2(6, -58 + hover), 2.8, Color("#fff299"), true, -1, true)
			canvas.draw_circle(Vector2(0, -64 + hover), 3.2, Color("#ff3b5c"), true, -1, true)
			canvas.draw_circle(Vector2(0, -64 + hover), 1.6, Color("#ffffff"), true, -1, true)
		_:
			# Boss1 Molten Troll fallback (when --legacy-art is enabled)
			_poly(canvas, [-20, -18, -22, 0, -8, 2, -5, -16], Color("#382b2e"), Color("#ff9854"), 1.6)
			_poly(canvas, [5, -16, 8, 2, 22, 0, 20, -18], Color("#382b2e"), Color("#ff9854"), 1.6)
			_poly(canvas, [-28, -52, 28, -52, 24, -14, -24, -14], Color("#333842"), Color("#d48752"), 1.8)
			_poly(canvas, [-14, -44, 14, -44, 8, -22, -8, -22], core, Color("#ff5926"), 1.2)
			_poly(canvas, [-15, -58, -24, -74, -8, -62, 8, -62, 24, -74, 15, -58, 10, -48, -10, -48], Color("#2b303a"), GOLD, 1.6)
			canvas.draw_circle(Vector2(-4, -55), 2.6, Color("#ff9e42"), true, -1, true)
			canvas.draw_circle(Vector2(5, -55), 2.6, Color("#ff9e42"), true, -1, true)
