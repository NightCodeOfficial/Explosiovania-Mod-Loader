# Explosiovania Mod Manager

Download **Explosiovania-Mod-Manager.exe** and open it on Windows with Steam and Explosiovania installed. [v0.1.0 release and downloads](https://github.com/NightCodeOfficial/Explosiovania-Mod-Loader/releases/tag/v0.1.0)

The manager starts with an empty mod list. Use **Settings → Locate Game** if Steam's game folder needs to be selected manually.

## Launch and manage mods

- **Start Modded** asks Steam to start Explosiovania with the active profile's enabled mods. Each card shows what the game reported on that profile's last launch.
- **Start Vanilla** opens the regular Steam launch with your Steam save profile.
- **Installed Mods** has search, sorting, filtering, enable toggles, and local mod import. **Open Mods Folder** opens the shared mod files directory. Imported and drop-in mods contain executable code. Use files from developers you trust.
- **Configuration** shows graphical settings for the selected mod. **Advanced JSON** is available for direct edits and nested settings. **Validate** checks syntax and manifest constraints. Use **Save Settings** or **Ctrl+S** to save for the next modded launch.
- **Profiles** can create, rename, duplicate, import, and export profiles. Switch profiles in the sidebar. Unsaved editor drafts persist while navigating the manager during the current session.
- **Diagnostics** shows per-mod launch results for the active profile. **Open Game Log** opens the technical output.

On the first modded launch, the manager copies existing saves into empty modded slots. If you used an older manager, its modded saves take priority. Profiles share installed mods and modded save slots. Enabled states, settings, and launch logs are separate for each profile. Profile exports contain settings and enabled states for use with the same installed mods.

Steam launches the installed executable. The manager stages the game pack outside the installation so Godot can use a separate modded save folder. It uses a hard link where available and a cached copy otherwise.

## Make your first mod

Start with [Make your first mod](MAKING_MODS.md) and the [Hello Mod example](examples/hello_mod/). The [mod format reference](MOD_FORMAT.md) covers all settings types and packaging layouts. [Speed HUD](examples/speed_hud/) is an optional example with controls for text size, color, and speed readouts.

## Build the manager

Run **Build-ModManager.ps1** from PowerShell in this directory. It uses the Windows .NET Framework compiler and produces a standalone executable. Publish the executable as a GitHub release asset. Keep the repository for source, examples, and documentation.

## Publish on GitHub

Use this folder as the source for the mod manager repository. Include **.gitignore**, **README.md**, **MAKING_MODS.md**, **MOD_FORMAT.md**, **Build-ModManager.ps1**, both bootstrap files, **desktop/**, and **examples/**. The built executable, release ZIPs, screenshots, legacy launcher, and local mods are ignored by Git.

Attach **Explosiovania-Mod-Loader.zip**, **hello_mod.zip**, and **speed_hud.zip** to a GitHub release. The two mods are optional downloads.
