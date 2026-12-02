extends CanvasLayer

var panel: PanelContainer
var speed_label: Label
var show_vertical := true
var decimals := 1
var speed_format := "%.1f"
var vertical_format := "%+.1f"


func _ready() -> void:
	var config: Dictionary = get_meta("mod_config", {})
	var vertical_setting: Variant = config.get("show_vertical", true)
	if vertical_setting is bool:
		show_vertical = vertical_setting
	var precision_setting: Variant = config.get("decimals", 1)
	if precision_setting is float or precision_setting is int:
		decimals = int(clampf(float(precision_setting), 0.0, 3.0))
	speed_format = "%%.%df" % decimals
	vertical_format = "%%+.%df" % decimals
	layer = 50
	panel = PanelContainer.new()
	panel.mouse_filter = Control.MOUSE_FILTER_IGNORE
	add_child(panel)
	var corner: String = str(config.get("location", "Top right"))
	var right := corner.ends_with("right")
	var bottom := corner.begins_with("Bottom")
	var x_anchor := 1.0 if right else 0.0
	var y_anchor := 1.0 if bottom else 0.0
	panel.anchor_left = x_anchor
	panel.anchor_right = x_anchor
	panel.anchor_top = y_anchor
	panel.anchor_bottom = y_anchor
	panel.grow_horizontal = Control.GROW_DIRECTION_BEGIN if right else Control.GROW_DIRECTION_END
	panel.grow_vertical = Control.GROW_DIRECTION_BEGIN if bottom else Control.GROW_DIRECTION_END
	var offset := Vector2(-16 if right else 16, -16 if bottom else 16)
	panel.offset_left = offset.x
	panel.offset_right = offset.x
	panel.offset_top = offset.y
	panel.offset_bottom = offset.y

	var style := StyleBoxFlat.new()
	style.bg_color = Color(0.06, 0.09, 0.14, 0.88)
	style.set_corner_radius_all(7)
	style.set_content_margin_all(9)
	panel.add_theme_stylebox_override("panel", style)

	speed_label = Label.new()
	speed_label.mouse_filter = Control.MOUSE_FILTER_IGNORE
	var font_size: Variant = config.get("font_size", 16)
	speed_label.add_theme_font_size_override("font_size", clampi(int(font_size), 12, 30) if font_size is int or font_size is float else 16)
	speed_label.add_theme_color_override("font_color", Color.from_string(str(config.get("text_color", "#E7EEF7")), Color("#E7EEF7")))
	panel.add_child(speed_label)
	panel.hide()


func _process(_delta: float) -> void:
	var events := get_node_or_null("/root/Events")
	var candidate: Variant = events.get("player") if events else null
	if not is_instance_valid(candidate) or not candidate is CharacterBody3D or not candidate.is_inside_tree():
		panel.hide()
		return

	var player := candidate as CharacterBody3D
	var movement := player.get_real_velocity()
	var horizontal_speed := Vector2(movement.x, movement.z).length()
	speed_label.text = "Speed  %s u/s" % (speed_format % horizontal_speed)
	if show_vertical:
		speed_label.text += "\nVertical  %s u/s" % (vertical_format % movement.y)
	panel.show()
