extends RefCounted

const GOLD := Color("#e3c68d")
const IVORY := Color("#eee8d4")
const PALE := Color("#a1b8b6")
const JADE := Color("#78d3bb")
const INK := Color("#0d2126f5")
const LINE := Color("#44605e")
const WINE := Color("#a65d60")

static func font_family(names: PackedStringArray, weight := 400) -> SystemFont:
	var face := SystemFont.new()
	face.font_names = names
	face.font_weight = weight
	return face

static func box(fill: Color, edge: Color, pad := 12) -> StyleBoxFlat:
	var style := StyleBoxFlat.new()
	style.bg_color = fill
	style.border_color = edge
	style.set_border_width_all(1)
	style.set_corner_radius_all(4)
	for side in [SIDE_LEFT, SIDE_RIGHT, SIDE_TOP, SIDE_BOTTOM]:
		style.set_content_margin(side, pad)
	return style

static func label(value: String, pixels := 20, color := IVORY) -> Label:
	var node := Label.new()
	node.text = value
	node.add_theme_font_size_override("font_size", pixels)
	node.add_theme_color_override("font_color", color)
	node.mouse_filter = Control.MOUSE_FILTER_IGNORE
	return node

static func button(value: String, callback: Callable, primary := false) -> Button:
	var node := Button.new()
	node.text = value
	node.custom_minimum_size = Vector2(0, 46)
	node.add_theme_font_size_override("font_size", 18)
	node.add_theme_stylebox_override("normal", box(Color("#354137") if primary else INK, GOLD if primary else LINE))
	node.add_theme_stylebox_override("hover", box(Color("#314948"), GOLD))
	node.add_theme_stylebox_override("pressed", box(Color("#29433f"), JADE))
	node.add_theme_stylebox_override("disabled", box(Color("#15262a"), Color("#344442")))
	node.add_theme_color_override("font_color", GOLD if primary else IVORY)
	node.mouse_default_cursor_shape = Control.CURSOR_POINTING_HAND
	node.pressed.connect(callback)
	return node

static func column(space := 12) -> VBoxContainer:
	var node := VBoxContainer.new()
	node.add_theme_constant_override("separation", space)
	return node

static func row(space := 12) -> HBoxContainer:
	var node := HBoxContainer.new()
	node.add_theme_constant_override("separation", space)
	return node

static func panel(pad := 20) -> PanelContainer:
	var node := PanelContainer.new()
	node.add_theme_stylebox_override("panel", box(INK, LINE, pad))
	return node

static func meter(color: Color, height := 10) -> ProgressBar:
	var bar := ProgressBar.new()
	bar.show_percentage = false
	bar.custom_minimum_size = Vector2(0, height)
	bar.add_theme_stylebox_override("background", box(Color("#263537"), Color("#374746"), 0))
	bar.add_theme_stylebox_override("fill", box(color, color, 0))
	return bar

static func boss_meter(height := 16) -> ProgressBar:
	var bar := ProgressBar.new()
	bar.show_percentage = false
	bar.custom_minimum_size = Vector2(0, height)
	var bg := box(Color("#1a0c12e8"), Color("#c99d58"), 0)
	bg.set_border_width_all(2)
	bg.set_corner_radius_all(3)
	var fill := box(Color("#d93244"), Color("#ff9e6d"), 0)
	fill.set_border_width_all(1)
	fill.set_corner_radius_all(2)
	bar.add_theme_stylebox_override("background", bg)
	bar.add_theme_stylebox_override("fill", fill)
	return bar

static func expand(control: Control) -> Control:
	control.size_flags_horizontal = Control.SIZE_EXPAND_FILL
	return control

