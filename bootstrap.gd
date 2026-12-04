extends Node

const MOD_DIRECTORY_ENV = "EXPLOSIOVANIA_MODS"
const PACK_NAMESPACE = "res://explosiovania_mods"
const GRAPHICS_PREFS := [
	"window_mode", "vsync_mode", "max_fps", "aspect_ratio", "dithering", "brightness", "retro_font",
	"accesibility/retro_resolution", "accesibility/disable_low_fps_animations",
	"accesibility/vertex_wobble", "accesibility/reduce_gloom_glow"
]

func _ready() -> void:
	_boot.call_deferred()


func _boot() -> void:
	var tree := get_tree()
	reparent(tree.root)

	var mods_dir := OS.get_environment(MOD_DIRECTORY_ENV).replace("\\", "/")
	var setting := OS.get_environment("EXPLOSIOVANIA_DISABLED_MODS")
	var disabled: Variant = JSON.parse_string(setting) if not setting.is_empty() else []
	var config_path := OS.get_environment("EXPLOSIOVANIA_PROFILE_CONFIG")
	var overrides: Variant = JSON.parse_string(FileAccess.get_file_as_string(config_path)) if FileAccess.file_exists(config_path) else {}
	var session_path: String = get_script().resource_path.get_base_dir().path_join("session.json")
	var user_directory := ProjectSettings.globalize_path("user://")
	var steam_session := false
	var capture_compatibility := false
	if FileAccess.file_exists(session_path):
		var session: Variant = JSON.parse_string(FileAccess.get_file_as_string(session_path))
		if not session is Dictionary or not user_directory.trim_suffix("/").ends_with("/ExplosiovaniaModLoader/Game"):
			push_error("[Mods] The Steam launch did not activate the isolated modded save directory. Close the game and relaunch from the manager.")
			tree.quit(1)
			return
		mods_dir = str(session.get("mods", ""))
		disabled = session.get("disabled", [])
		overrides = session.get("configs", {})
		steam_session = true
		capture_compatibility = bool(session.get("capture_compatibility", true))
	print("[Mods] Profile: ", user_directory)
	if mods_dir.is_empty() or not DirAccess.dir_exists_absolute(mods_dir):
		push_warning("[Mods] Mods directory unavailable.")
	else:
		_load_mods(mods_dir, disabled if disabled is Array else [], overrides if overrides is Dictionary else {})

	var scene := str(ProjectSettings.get_setting("application/run/main_scene", ""))
	var result := tree.change_scene_to_file(scene)
	if result != OK:
		push_error("[Mods] Could not open the game's start scene: %s (%s)" % [scene, error_string(result)])
		tree.quit(1)
		return

	await tree.scene_changed
	if steam_session:
		await tree.process_frame
		_apply_game_preferences(user_directory)
		if capture_compatibility:
			var prefs := get_node("/root/UserPrefs")
			prefs.connect("prefs_applied", _apply_capture_mode, CONNECT_DEFERRED)
			_apply_capture_mode()
	print("[Mods] Main scene ready: ", tree.current_scene.scene_file_path)

func _apply_game_preferences(user_directory: String) -> void:
	var prefs := get_node_or_null("/root/UserPrefs")
	if not prefs:
		return
	prefs.call("load_data")
	var data_root := user_directory.trim_suffix("/").get_base_dir().get_base_dir()
	var vanilla := _read_preferences(data_root.path_join("Godot/app_userdata/Explosiovania/prefs.save"))
	var baseline_path := "user://mod-loader-vanilla-graphics.dat"
	var baseline := _read_preferences(baseline_path)
	if not vanilla.is_empty():
		var snapshot := {}
		var changed: Dictionary = prefs.get("changed")
		var defaults: Dictionary = prefs.get("defaults")
		var imported := false
		for setting: String in GRAPHICS_PREFS:
			if not defaults.has(setting):
				continue
			var default: Variant = defaults[setting]
			var value: Variant = vanilla.get(setting, default)
			if typeof(value) != typeof(default) and not (value is float and default is int):
				continue
			snapshot[setting] = value
			if (not changed.has(setting) and not baseline.has(setting)) or (baseline.has(setting) and baseline[setting] != value):
				prefs.call("set_value", setting, value)
				imported = true
		if imported:
			prefs.call("save_data")
		if snapshot != baseline:
			var file := FileAccess.open(baseline_path, FileAccess.WRITE)
			if file:
				file.store_var(snapshot)
	prefs.call("apply_prefs")

func _read_preferences(path: String) -> Dictionary:
	var file := FileAccess.open(path, FileAccess.READ)
	if not file or file.get_length() < 8 or file.get_length() > 1024 * 1024:
		return {}
	var data: Variant = file.get_var()
	return data if data is Dictionary else {}

func _apply_capture_mode() -> void:
	var refresh := -1.0
	if DisplayServer.get_name() != "headless":
		if DisplayServer.window_get_mode() != DisplayServer.WINDOW_MODE_FULLSCREEN:
			DisplayServer.window_set_mode(DisplayServer.WINDOW_MODE_FULLSCREEN)
		refresh = DisplayServer.screen_get_refresh_rate(DisplayServer.window_get_current_screen())
	var target := _capture_fps_for_refresh(refresh)
	Engine.max_fps = mini(Engine.max_fps, target) if Engine.max_fps > 0 else target

func _capture_fps_for_refresh(refresh: float) -> int:
	if not is_finite(refresh) or refresh <= 0.0:
		return 60
	# Use whole refresh intervals, keeping the target at or above 60 when possible.
	# Round nominal rates first so a 59.94 Hz or 119.88 Hz display still targets 60.
	var nominal := roundi(refresh)
	var interval := maxi(1, floori(nominal / 60.0))
	return maxi(1, ceili(float(nominal) / interval))

func _load_mods(directory: String, disabled: Array, overrides: Dictionary) -> void:
	var entry_points: Dictionary[String, Dictionary] = {}
	var filenames := DirAccess.get_files_at(directory)
	filenames.sort()
	for filename in filenames:
		var extension := filename.get_extension().to_lower()
		if extension not in ["gd", "pck", "zip"]:
			continue
		if filename.to_lower() in disabled:
			print("[Mods] Skipped: ", filename)
			continue
		var mod_id := filename.get_basename()
		if not mod_id.is_valid_ascii_identifier():
			_mod_failed(filename, "The filename must be an ASCII identifier.")
			continue
		if entry_points.has(mod_id.to_lower()):
			_mod_failed(filename, "Duplicate mod ID.")
			continue

		var path := directory.path_join(filename)
		var entry: String
		if extension == "gd":
			entry = path
		elif ProjectSettings.load_resource_pack(path, false):
			entry = PACK_NAMESPACE.path_join(mod_id).path_join("main.gd")
		else:
			_mod_failed(filename, "Could not mount the pack.")
			continue
		entry_points[mod_id.to_lower()] = {"file": filename, "id": mod_id, "entry": entry}

	for mod: Dictionary in entry_points.values():
		var entry: String = mod.entry
		var filename: String = mod.file
		var mod_id: String = mod.id
		var config_path := directory.path_join(mod_id + ".json")
		var config: Variant = {}
		if overrides.has(mod_id.to_lower()):
			config = JSON.parse_string(overrides[mod_id.to_lower()])
		elif FileAccess.file_exists(config_path):
			config = JSON.parse_string(FileAccess.get_file_as_string(config_path))
		if not config is Dictionary:
			_mod_failed(filename, "The config must contain a JSON object.")
			continue
		if not ResourceLoader.exists(entry, "Script"):
			_mod_failed(filename, "Missing entry script: " + entry)
			continue

		var script := ResourceLoader.load(entry, "Script") as GDScript
		if script == null or not script.can_instantiate():
			_mod_failed(filename, "Invalid GDScript.")
			continue
		if not ClassDB.is_parent_class(script.get_instance_base_type(), "Node"):
			_mod_failed(filename, "The entry must extend Node.")
			continue

		var instance: Node = script.new()
		if instance == null:
			_mod_failed(filename, "The entry could not be instantiated.")
			continue
		instance.name = mod_id
		instance.set_meta("mod_config", config)
		add_child(instance)
		print("[Mods] Loaded: ", filename)


func _mod_failed(filename: String, reason: String) -> void:
	print("[Mods] Failed: ", filename)
	push_warning("[Mods] %s: %s" % [filename, reason])
