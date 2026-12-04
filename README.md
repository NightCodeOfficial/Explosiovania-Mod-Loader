# Explosiovania Mod Manager

## Install and play with mods

You don't need to write code or install the Godot editor. You need Windows, Steam, and Explosiovania installed through Steam.

1. Open [the latest GitHub release](https://github.com/NightCodeOfficial/Explosiovania-Mod-Loader/releases/latest). Under **Assets**, download `Explosiovania-Mod-Manager.exe` and open it. The **Source code** archives are not the Windows app.
2. If the manager can't find the game, open **Settings → Locate Game**. In Steam, use **Manage → Browse local files** to find the folder containing `Explosiovania.exe` and `Explosiovania.pck`, then select that folder in the manager.
3. Download a mod ZIP from a source you've checked and trust. For a first test, download `hello_mod.zip` from the same release page.
4. In the manager, open **Installed Mods → Import Mod**. Select the mod ZIP without extracting it and make sure its card shows **Enabled**. For Hello Mod, choose **Configure**, type a greeting, and click **Save Settings**.
5. Close the game if it's already running, then click **Start Modded**. Hello Mod should show your greeting in the upper-left corner. If it doesn't, check **Diagnostics → Open Game Log**.

To play without mods, close the game and choose **Start Vanilla**. To turn off just one mod, disable it in **Installed Mods** and relaunch with **Start Modded**.

> **Mod safety and compatibility:** I don't guarantee that any mod will work properly or be safe to install. This manager loads mods; it doesn't verify that their code is safe. Mods run code on your computer. You're responsible for verifying any mod before you install it. If you can't verify it or don't trust its source, don't install it.

## Launch and manage mods

- **Start Modded** asks Steam to start Explosiovania with the active profile's enabled mods. Each card shows what the game reported on that profile's last launch.
- **Start Vanilla** opens the regular Steam launch with your Steam save profile.
- **Installed Mods** has search, sorting, filtering, enable toggles, and local mod import. **Open Mods Folder** opens the shared mod files directory. Imported and drop-in mods contain executable code. Use files from developers you trust.
- To uninstall a mod, select **Manage** and click its card, or open its **…** menu. Choose **Delete** and confirm. This removes the mod from the shared folder across all profiles. Saved profile settings are kept for reinstalls.
- **Configuration** shows graphical settings for the selected mod. **Advanced JSON** is available for direct edits and nested settings. **Validate** checks syntax and manifest constraints. Use **Save Settings** or **Ctrl+S** to save for the next modded launch.
- **Profiles** can create, rename, duplicate, import, and export profiles. Switch profiles in the sidebar. Unsaved editor drafts persist while navigating the manager during the current session.
- **Diagnostics** shows per-mod launch results for the active profile. **Open Game Log** opens the technical output.
- Modded sessions use **OBS compatibility** by default. It uses borderless fullscreen and chooses a frame cap from your display's refresh rate, falling back to 60 FPS if the rate is unavailable. A lower in-game cap takes priority. To use your saved window mode and frame limit directly, turn it off in **Settings**.

On the first modded launch, the manager copies existing saves into empty modded slots. If you used an older manager, its modded saves take priority. Profiles share installed mods and modded save slots. Enabled states, settings, and launch logs are separate for each profile. Profile exports contain settings and enabled states for use with the same installed mods.

Modded launches reapply saved game preferences after startup. Unset display settings inherit the vanilla values, and later changes to those settings in vanilla carry over on the next modded launch. Changes made in modded play are saved separately from vanilla.

Steam launches the installed executable. The manager stages the game pack outside the installation so Godot can use a separate modded save folder. It uses a hard link where available and a cached copy otherwise.

## Make your first mod

Start with [Make your first mod](MAKING_MODS.md) and the [Hello Mod example](examples/hello_mod/). The [mod format reference](MOD_FORMAT.md) covers all settings types and packaging layouts. [Speed HUD](examples/speed_hud/) is an optional example with controls for text size, color, and speed readouts.

## Build the manager

Run **Build-ModManager.ps1** from PowerShell in this directory. It uses the Windows .NET Framework compiler and produces a standalone executable. Publish the executable as a GitHub release asset. Keep the repository for source, examples, and documentation.
