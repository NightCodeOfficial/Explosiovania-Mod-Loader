extends CanvasLayer

func _ready() -> void:
	var config: Dictionary = get_meta("mod_config", {})
	var greeting := Label.new()
	greeting.text = str(config.get("message", "Hello, Explosiovania!"))
	greeting.mouse_filter = Control.MOUSE_FILTER_IGNORE
	greeting.position = Vector2(20, 20)
	add_child(greeting)
