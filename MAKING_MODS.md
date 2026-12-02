# Make your first Explosiovania mod

You need the Mod Manager, Explosiovania on Steam, and a text editor. A small mod can be a plain GDScript file.

## 1. Run the example

1. Download the **hello_mod.zip** release asset, or open the [Hello Mod example folder](examples/hello_mod/).
2. In **Installed Mods**, select **Import Mod** and choose the ZIP or **hello_mod.gd**. When importing the script, keep its two JSON files beside it so the manager can pick them up.
3. Select **Configure** on the **Hello Mod** card. Enter a greeting and select **Save Settings**.
4. Select **Start Modded**. The greeting appears in the upper-left corner. If it does not appear, check **Diagnostics → Open Game Log** for a script or configuration error.

## 2. Make it yours

Copy the three files in the example folder. Rename them using one shared ID, such as **my_greeting**. Change the manifest's **id** to match and give the card a display name. In the GDScript, **_ready()** runs when the loader adds your node. The dictionary returned by **get_meta("mod_config", {})** holds the active profile's settings. Keep a fallback when reading a value so the script can also run with minimal configuration.

Start with one change, such as the label position or its message, then import the new ID and test it. Use the manager's mods folder to update an installed mod you are developing. Keep a copy of your source in your own project.

## 3. Share it

Put the script, manifest, and default JSON at the root of a ZIP named after the same ID. For **my_greeting.zip**, the files would be **my_greeting.gd**, **my_greeting.manifest.json**, and **my_greeting.json**. Publish that ZIP for players to import. The [mod format reference](MOD_FORMAT.md) covers additional assets and Godot packs. [Speed HUD](examples/speed_hud/) is a more advanced example.
