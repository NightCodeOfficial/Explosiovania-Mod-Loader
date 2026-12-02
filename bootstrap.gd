extends Node

const MOD_DIRECTORY_ENV = "EXPLOSIOVANIA_MODS"
const PACK_NAMESPACE = "res://explosiovania_mods"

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
	if FileAccess.file_exists(session_path):
		var session: Variant = JSON.parse_string(FileAccess.get_file_as_string(session_path))
		if not session is Dictionary or not user_directory.trim_suffix("/").ends_with("/ExplosiovaniaModLoader/Game"):
			push_error("[Mods] The Steam launch did not activate the isolated modded save directory. Close the game and relaunch from the manager.")
			tree.quit(1)
			return
		mods_dir = str(session.get("mods", ""))
		disabled = session.get("disabled", [])
		overrides = session.get("configs", {})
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
	print("[Mods] Main scene ready: ", tree.current_scene.scene_file_path)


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
