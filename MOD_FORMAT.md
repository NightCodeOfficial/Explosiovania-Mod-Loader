# Mod packages and configuration

Use an ASCII identifier for the mod ID. Start with a letter or underscore and use letters, digits, and underscores thereafter. IDs are compared without regard to case in the manager. Names and paths inside a Godot pack should use the exact filename stem.

## Installable layouts

- **Loose script** — a file such as **example_mod.gd** extending Godot Node or a Node subclass. Put optional **example_mod.manifest.json** and **example_mod.json** next to it.
- **Godot PCK or ZIP** — the entry script is **res://explosiovania_mods/example_mod/main.gd**. Keep ZIP resources inside that namespace. A Godot ZIP can contain **manifest.json** in the namespace. A PCK can use the external sidecar manifest.
- **Distribution ZIP** — a ZIP named **example_mod.zip** containing one **example_mod.gd**, **example_mod.pck**, or namespaced **example_mod.zip** at its root. It can also contain **example_mod.manifest.json**, **example_mod.json**, and the manifest's named icon. Import validates paths, sizes, content layout, and collisions before installing these files.

The launcher registers each enabled mod as a child of **/root/ExplosiovaniaMods**. Read the selected profile's settings in the entry node with **get_meta("mod_config", {})** in **_ready()**. Older mods can omit the manifest. Their same-name JSON files still supply defaults, and the graphical editor infers switches, numbers, and text inputs. Arrays, nested objects, and null values are available in Advanced JSON and are retained when editing other fields.

See [Make your first mod](MAKING_MODS.md) for a runnable example and the steps to package it for players.

## Optional manifest

The manifest is a JSON object. **id** matches the filename stem. **displayName**, **description**, **author**, **version**, **category**, and **icon** populate the installed card. **icon** is a local image filename, relative to the sidecar or namespaced manifest. When omitted, the manager uses a category-based symbol.

~~~json
{
  "id": "example_mod",
  "displayName": "Practice Timer",
  "description": "Display a timer during practice.",
  "author": "Example Author",
  "version": "1.0.0",
  "category": "Movement",
  "icon": "timer.png",
  "properties": {
    "enabled": {
      "type": "boolean",
      "label": "Show timer",
      "description": "Display elapsed time during a run.",
      "default": true
    },
    "scale": {
      "type": "slider",
      "label": "Timer size",
      "default": 1,
      "minimum": 0.5,
      "maximum": 2,
      "step": 0.1
    }
  }
}
~~~

| Type | Stored value | Constraints and editor |
| --- | --- | --- |
| boolean | Boolean | On/off switch |
| number | Number | Numeric input with optional minimum, maximum, and step |
| slider | Number | Slider with required minimum and maximum, plus optional step |
| dropdown | String | Choice from the string array in options |
| text | String | Text input with optional maxLength |
| color | String | Hex color in #RRGGBB format, with a picker |
| file | String | File path, with a browse button |
| keybind | String | Key or key combination, with a record button. The mod interprets the recorded string |

Properties can supply a human-readable **label**, **description**, **default**, and **required** flag. Numeric steps are measured from the minimum, or from zero when there is no minimum. File properties store a path. The manager does not copy the selected file into the mod. Missing manifest defaults are applied at launch. Restore Defaults resets declared fields and retains additional settings.

Mods execute with the game's process permissions. Package validation checks the file layout. Review executable mods and use trusted sources.
