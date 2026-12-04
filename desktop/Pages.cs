using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace ExplosiovaniaModManager
{
    internal sealed partial class MainForm
    {
        private FlowLayoutPanel installedList;
        private Label installedCount;
        private string search = "";
        private int filter;
        private int sort;
        private bool managingMods;

        private InstalledMod[] Inventory()
        {
            return launcher.ListMods().Select(file => ModCatalog.Read(launcher.Mods, file))
                .OrderBy(mod => mod.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        private void BuildInstalled()
        {
            var pageLayout = Page("Installed Mods", "Manage the mods available to this profile.",
                Button("Open Mods Folder", () => Open(launcher.Mods), false, 145),
                Button("Import Mod", ImportMod, true, 110));
            var content = Table(1, 4, Theme.Background);
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, U(63)));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, U(43)));
            content.RowStyles.Add(new RowStyle(SizeType.Absolute, U(31)));
            content.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            pageLayout.Controls.Add(content, 0, 1);
            var tools = Table(4, 2, Theme.Background);
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(140)));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(138)));
            tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(88)));
            tools.RowStyles.Add(new RowStyle(SizeType.Absolute, U(22)));
            tools.RowStyles.Add(new RowStyle(SizeType.Absolute, U(36)));
            content.Controls.Add(tools, 0, 0);
            tools.Controls.Add(Label("Search", 9F, Theme.Muted), 0, 0);
            tools.Controls.Add(Label("Sort by", 9F, Theme.Muted), 1, 0);
            tools.Controls.Add(Label("Show", 9F, Theme.Muted), 2, 0);
            var query = Input("Search installed mods", search);
            query.Dock = DockStyle.Top;
            query.Margin = new Padding(0, 0, U(12), 0);
            tools.Controls.Add(query, 0, 1);
            var ordering = Combo("Sort installed mods", "Name A–Z", "Name Z–A", "Newest installed");
            ordering.SelectedIndex = sort;
            ordering.Dock = DockStyle.Top;
            ordering.Margin = new Padding(0, 0, U(10), 0);
            tools.Controls.Add(ordering, 1, 1);
            var enabled = Combo("Filter installed mods", "All mods", "Enabled", "Disabled");
            enabled.SelectedIndex = filter;
            enabled.Dock = DockStyle.Top;
            enabled.Margin = new Padding(0, 0, U(10), 0);
            tools.Controls.Add(enabled, 2, 1);
            var refresh = Button("Refresh", () => { RenderInstalled(); Status("Mod folder refreshed."); }, false, 87);
            refresh.Height = U(29);
            tools.Controls.Add(refresh, 3, 1);
            ThemedButton manage = null;
            manage = Button(managingMods ? "Done" : "Manage", () => {
                managingMods = !managingMods;
                manage.Text = managingMods ? "Done" : "Manage";
                manage.Active = managingMods;
                manage.Invalidate();
                RenderInstalled();
            }, false, 105);
            manage.Active = managingMods;
            tips.SetToolTip(manage, "Select a mod to show its delete action.");
            content.Controls.Add(Actions(manage), 0, 1);
            installedCount = Label("", 9F, Theme.Muted, true);
            installedCount.AccessibleName = "Installed mod count";
            content.Controls.Add(installedCount, 0, 2);
            installedList = Stack(11);
            content.Controls.Add(installedList, 0, 3);
            query.TextChanged += (sender, args) => { search = query.Text; Try(RenderInstalled); };
            ordering.SelectedIndexChanged += (sender, args) => { sort = ordering.SelectedIndex; Try(RenderInstalled); };
            enabled.SelectedIndexChanged += (sender, args) => { filter = enabled.SelectedIndex; Try(RenderInstalled); };
            RenderInstalled();
        }

        private void RenderInstalled()
        {
            if (installedList == null || installedList.IsDisposed) return;
            var mods = Inventory();
            var profile = launcher.Profiles.Active;
            var report = ReadReport(launcher.Log);
            var visible = mods.Where(mod => (filter == 0 || profile.IsEnabled(mod.Filename) == (filter == 1)) &&
                (String.IsNullOrWhiteSpace(search) || String.Join(" ", mod.Name, mod.Category, mod.Description, mod.Manifest.Author)
                .IndexOf(search.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0));
            if (sort == 1) visible = visible.Reverse();
            if (sort == 2) visible = visible.OrderByDescending(mod => File.GetCreationTimeUtc(mod.Path));
            var items = visible.ToArray();
            installedCount.Text = mods.Length + " installed    •    " + mods.Count(mod => profile.IsEnabled(mod.Filename)) + " enabled" +
                (items.Length != mods.Length ? "    •    " + items.Length + " shown" : "");
            installedList.SuspendLayout();
            try
            {
                while (installedList.Controls.Count != 0) installedList.Controls[0].Dispose();
                foreach (var mod in items) installedList.Controls.Add(BuildModCard(mod, profile, report));
                if (!items.Any())
                {
                    var empty = MakeCard(88);
                    empty.Controls.Add(Label(mods.Length == 0 ? "Import a mod or drop one into the mods folder." : "No mods match these filters.", 11F, Theme.Muted));
                    installedList.Controls.Add(empty);
                }
            }
            finally { installedList.ResumeLayout(true); }
        }

        private Control BuildModCard(InstalledMod mod, ModProfile profile, LaunchReport report)
        {
            var card = MakeCard(136, 12);
            var row = Table(3, 4, Theme.Surface);
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(67)));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(161)));
            foreach (var height in new[] { 26, 23, 24, 38 }) row.RowStyles.Add(new RowStyle(SizeType.Absolute, U(height)));
            card.Controls.Add(row);

            var image = mod.ReadIcon();
            Control icon;
            if (image != null)
            {
                icon = new PictureBox { Image = image, SizeMode = PictureBoxSizeMode.Zoom };
                icon.Disposed += (sender, args) => image.Dispose();
            }
            else icon = new FallbackMark { Category = mod.Category };
            icon.Size = new Size(U(50), U(50));
            icon.Margin = new Padding(0, U(4), U(12), 0);
            row.Controls.Add(icon, 0, 0);
            row.SetRowSpan(icon, 3);
            row.Controls.Add(Label(mod.Name, 14F, Theme.Text, true), 1, 0);
            var meta = new[] { mod.Category, mod.Manifest.Author, mod.Manifest.Version == null ? null : "v" + mod.Manifest.Version };
            var metadata = String.Join("  ·  ", meta.Where(value => !String.IsNullOrWhiteSpace(value)));
            var metadataLabel = Label(metadata, 9F, Theme.Amber);
            tips.SetToolTip(metadataLabel, metadata);
            row.Controls.Add(metadataLabel, 1, 1);
            var description = Label(mod.Description, 9F, Theme.Muted);
            tips.SetToolTip(description, mod.Description);
            row.Controls.Add(description, 1, 2);
            row.SetColumnSpan(description, 2);
            var result = report.Find(mod.Filename);
            var headline = result == null ? "No launch result yet" : result.State == "Skipped" ? "Disabled at last launch" : result.State;
            if (mod.ManifestError != null) headline = "Manifest needs attention";
            var launchState = Label(headline, 9F, mod.ManifestError != null || result != null && result.State == "Failed" ?
                Theme.Error : result != null && result.State == "Loaded" ? Theme.Success : Theme.Muted);
            tips.SetToolTip(launchState, mod.ManifestError ?? (result == null ? "" : result.Detail));
            row.Controls.Add(launchState, 1, 3);
            var menu = new ContextMenuStrip { BackColor = Theme.Surface, ForeColor = Theme.Text };
            card.ContextMenuStrip = menu;
            var delete = new ToolStripMenuItem("Delete…") { ForeColor = Theme.Error };
            delete.Click += (sender, args) => BeginInvoke(new Action(() => Try(() => DeleteMod(mod))));
            card.Disposed += (sender, args) => menu.Dispose();
            if (managingMods)
            {
                menu.Items.Add(delete);
                ThemedButton manage = null;
                manage = Button("Actions", () => menu.Show(manage, 0, manage.Height), false, 102);
                manage.AccessibleName = "Manage " + mod.Name;
                MakeModCardClickable(card, menu);
                row.Controls.Add(Actions(manage), 2, 3);
                return card;
            }

            var toggle = new Toggle { Checked = profile.IsEnabled(mod.Filename), AccessibleName = "Enable " + mod.Name,
                Size = new Size(U(47), U(26)), Anchor = AnchorStyles.Right, Margin = Padding.Empty };
            var toggleLabel = Label(toggle.Checked ? "Enabled" : "Disabled", 9F, Theme.Muted);
            toggleLabel.TextAlign = ContentAlignment.MiddleRight;
            var toggles = Table(2, 1, Theme.Surface);
            toggles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toggles.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(52)));
            toggleLabel.Padding = new Padding(0, 0, U(7), 0);
            toggles.Controls.Add(toggleLabel, 0, 0);
            toggles.Controls.Add(toggle, 1, 0);
            row.Controls.Add(toggles, 2, 0);
            row.SetRowSpan(toggles, 2);
            toggle.CheckedChanged += (sender, args) => {
                Try(() => {
                    launcher.Profiles.Enable(mod.Filename, toggle.Checked);
                    toggleLabel.Text = toggle.Checked ? "Enabled" : "Disabled";
                    Status(mod.Name + (toggle.Checked ? " enabled." : " disabled.") + " Applies at the next launch.");
                    if (filter != 0) BeginInvoke(new Action(RenderInstalled));
                    else
                    {
                        var current = launcher.ListMods();
                        installedCount.Text = current.Length + " installed    •    " +
                            current.Count(file => launcher.Profiles.Active.IsEnabled(file)) + " enabled";
                    }
                });
            };
            var configure = Button("Configure", () => { configFilename = mod.Filename; advanced = false; ShowPage("Configuration"); }, false, 102);
            var actions = Actions(configure);
            menu.Items.Add("Open mods folder", null, (sender, args) => Try(() => Open(launcher.Mods)));
            menu.Items.Add("Copy mod ID", null, (sender, args) => Try(() => { Clipboard.SetText(mod.Id); Status("Mod ID copied."); }));
            menu.Items.Add("View diagnostics", null, (sender, args) => ShowPage("Diagnostics"));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(delete);
            ThemedButton more = null;
            more = Button("…", () => menu.Show(more, 0, more.Height), false, 43);
            more.AccessibleName = "More actions for " + mod.Name;
            actions.Controls.Add(more);
            row.Controls.Add(actions, 2, 3);
            return card;
        }

        private static void MakeModCardClickable(Control control, ContextMenuStrip menu)
        {
            control.Cursor = Cursors.Hand;
            control.MouseClick += (sender, args) => {
                if (args.Button == MouseButtons.Left) menu.Show(control, args.Location);
            };
            foreach (Control child in control.Controls) MakeModCardClickable(child, menu);
        }

        private void DeleteMod(InstalledMod mod)
        {
            if (runningProfile != null)
            {
                Status("Close the modded game before deleting a mod.", true);
                return;
            }
            if (MessageBox.Show(this, "Delete " + mod.Name + " from the shared mod folder?\n\n" +
                "This removes the mod from all profiles. Saved profile settings are kept.", "Delete mod",
                MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            try { ModCatalog.Delete(launcher.Mods, mod.Filename); }
            finally { RenderInstalled(); }
            Status("Deleted " + mod.Name + ".");
        }

        private void ImportMod()
        {
            using (var picker = new OpenFileDialog { Title = "Import a local mod", Filter = "Explosiovania mods (*.gd;*.pck;*.zip)|*.gd;*.pck;*.zip" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (MessageBox.Show(this, "Mods contain executable code. Import this file only if you trust its author.\n\n" +
                    Path.GetFileName(picker.FileName), "Trust this mod?", MessageBoxButtons.OKCancel, MessageBoxIcon.Warning) != DialogResult.OK) return;
                ModCatalog.Import(picker.FileName, launcher.Mods);
                RenderInstalled();
                Status("Installed " + InstalledMod.Words(Path.GetFileNameWithoutExtension(picker.FileName)) + ".");
            }
        }

        private void BuildProfiles()
        {
            var layout = Page("Profiles", "Keep different enabled mods and settings for each setup.",
                Button("Import Profile", ImportProfile, false, 120),
                Button("New Profile", () => NameProfile("Create profile", "", name => launcher.Profiles.Create(name)), true, 120));
            var stack = Stack();
            layout.Controls.Add(stack, 0, 1);
            foreach (var item in launcher.Profiles.Items)
            {
                var id = item.Id;
                var current = id == launcher.Profiles.Active.Id;
                var card = MakeCard(116);
                var grid = Table(1, 3, Theme.Surface);
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, U(25)));
                grid.RowStyles.Add(new RowStyle(SizeType.Absolute, U(22)));
                grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                card.Controls.Add(grid);
                grid.Controls.Add(Label(item.Name, 13F, Theme.Text, true), 0, 0);
                var enabled = launcher.ListMods().Count(item.IsEnabled);
                grid.Controls.Add(Label((current ? "Active profile  ·  " : "") + enabled + (enabled == 1 ? " mod enabled" : " mods enabled"),
                    9F, current ? Theme.Success : Theme.Muted), 0, 1);
                var use = Button("Activate", () => SwitchProfile(id), true, 93);
                use.Enabled = !current;
                grid.Controls.Add(Actions(use,
                    Button("Rename", () => NameProfile("Rename profile", item.Name, name => launcher.Profiles.Rename(id, name)), false, 91),
                    Button("Duplicate", () => NameProfile("Duplicate profile", item.Name.Substring(0, Math.Min(item.Name.Length, 43)) + " copy",
                        name => launcher.Profiles.Create(name, id)), false, 103),
                    Button("Export", () => ExportProfile(id, item.Name), false, 85)), 0, 2);
                stack.Controls.Add(card);
            }
        }

        private void NameProfile(string title, string initial, Action<string> action)
        {
            using (var dialog = new Form { Text = title, Font = Font, Icon = Icon, BackColor = Theme.Sidebar, ForeColor = Theme.Text,
                StartPosition = FormStartPosition.CenterParent, FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false,
                MaximizeBox = false, ShowInTaskbar = false, ClientSize = new Size(U(380), U(174)) })
            {
                var layout = Table(1, 4, Theme.Sidebar);
                layout.Padding = new Padding(U(15));
                dialog.Controls.Add(layout);
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(25)));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(41)));
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(26)));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.Controls.Add(Label("Profile name", 10F, Theme.Text, true), 0, 0);
                var name = Input("Profile name", initial);
                name.MaxLength = 48;
                name.Dock = DockStyle.Top;
                layout.Controls.Add(name, 0, 1);
                var validation = Label("", 9F, Theme.Error);
                layout.Controls.Add(validation, 0, 2);
                var save = Button("Save", () => {
                    try { action(name.Text); dialog.DialogResult = DialogResult.OK; }
                    catch (Exception error) { validation.Text = error.Message; }
                }, true, 94);
                var cancel = Button("Cancel", () => dialog.DialogResult = DialogResult.Cancel, false, 94);
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.Shown += (sender, args) => {
                    int flag = 1;
                    DwmSetWindowAttribute(dialog.Handle, 20, ref flag, 4);
                    name.Focus();
                    name.SelectAll();
                };
                layout.Controls.Add(Actions(save, cancel), 0, 3);
                if (dialog.ShowDialog(this) == DialogResult.OK) ProfileChanged();
            }
        }

        private void ImportProfile()
        {
            using (var picker = new OpenFileDialog { Filter = "Explosiovania profile (*.json)|*.json" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                launcher.Profiles.Import(picker.FileName);
                ProfileChanged();
                Status("Profile imported. Shared mod files stay in the mods folder.");
            }
        }

        private void ExportProfile(string id, string name)
        {
            var safe = String.Concat(name.Select(letter => Path.GetInvalidFileNameChars().Contains(letter) ? '_' : letter));
            using (var picker = new SaveFileDialog { Filter = "Explosiovania profile (*.json)|*.json", FileName = safe + ".json" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                launcher.Profiles.Export(id, picker.FileName);
                Status("Exported " + name + ".");
            }
        }

        private void BuildSettings()
        {
            var layout = Page("Settings", "Game installation and launcher files.");
            var stack = Stack(12);
            layout.Controls.Add(stack, 0, 1);
            stack.Controls.Add(SettingCard("Game installation", launcher.GameDirectory ?? "No game installation detected.",
                Button("Locate Game", LocateGame, true, 115),
                Button("Open Game Folder", () => { if (launcher.GameDirectory == null) throw new IOException("Locate the game first."); Open(launcher.GameDirectory); }, false, 144)));
            stack.Controls.Add(SettingCard("Mod files", launcher.Mods,
                Button("Open Mods Folder", () => Open(launcher.Mods), false, 145)));
            stack.Controls.Add(SettingCard("Launcher data", "Profiles, logs and a separate modded save folder.",
                Button("Open Data Folder", () => Open(launcher.Profile), false, 145)));
            var capture = new Toggle { Checked = launcher.CaptureCompatibility, AccessibleName = "OBS compatibility",
                Size = new Size(U(47), U(26)), Margin = new Padding(0, U(5), U(8), 0) };
            var captureStatus = Label(capture.Checked ? "Enabled" : "Disabled", 9F, Theme.Muted);
            captureStatus.Size = new Size(U(100), U(37));
            capture.CheckedChanged += (sender, args) => Try(() => {
                launcher.CaptureCompatibility = capture.Checked;
                launcher.SaveSettings();
                captureStatus.Text = capture.Checked ? "Enabled" : "Disabled";
                Status("OBS compatibility applies on the next modded launch.");
            });
            stack.Controls.Add(SettingCard("OBS compatibility", "Use borderless fullscreen and pace frames for the current display.",
                capture, captureStatus));
        }

        private Control SettingCard(string title, string detail, params Control[] controls)
        {
            var card = MakeCard(119);
            var layout = Table(1, 3, Theme.Surface);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(25)));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(25)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            card.Controls.Add(layout);
            layout.Controls.Add(Label(title, 13F, Theme.Text, true), 0, 0);
            var subtitle = Label(detail, 9F, Theme.Muted);
            tips.SetToolTip(subtitle, detail);
            layout.Controls.Add(subtitle, 0, 1);
            layout.Controls.Add(Actions(controls), 0, 2);
            return card;
        }

        private void LocateGame()
        {
            using (var picker = new FolderBrowserDialog { Description = "Choose the folder with Explosiovania.exe and Explosiovania.pck.", ShowNewFolderButton = false })
            {
                if (launcher.GameDirectory != null) picker.SelectedPath = launcher.GameDirectory;
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                if (!Launcher.IsGameDirectory(picker.SelectedPath))
                    throw new IOException("That folder needs both Explosiovania.exe and Explosiovania.pck.");
                launcher.GameDirectory = picker.SelectedPath;
                launcher.SaveSettings();
                BuildShell();
                Status("Game installation saved.");
            }
        }

        private sealed class ModResult
        {
            internal string File, State, Detail;
        }

        private sealed class LaunchReport
        {
            internal bool Ready;
            internal readonly List<ModResult> Results = new List<ModResult>();
            internal ModResult Find(string file) { return Results.LastOrDefault(item => item.File.Equals(file, StringComparison.OrdinalIgnoreCase)); }
            internal int Count(string state) { return Results.Count(item => item.State == state); }
        }

        private LaunchReport ReadReport(string log)
        {
            var report = new LaunchReport();
            if (!File.Exists(log)) return report;
            var details = new List<string>();
            using (var file = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(file))
            {
                for (int i = 0; i < 8000; i++)
                {
                    var line = reader.ReadLine();
                    if (line == null) break;
                    if (line.StartsWith("[Mods] Main scene ready:", StringComparison.Ordinal)) { report.Ready = true; break; }
                    if (line.StartsWith("WARNING: [Mods] ", StringComparison.Ordinal)) details.Add(line.Substring(16));
                    foreach (var state in new[] { "Loaded", "Skipped", "Failed" })
                    {
                        var prefix = "[Mods] " + state + ": ";
                        if (line.StartsWith(prefix, StringComparison.Ordinal))
                            report.Results.Add(new ModResult { File = line.Substring(prefix.Length), State = state });
                    }
                }
            }
            foreach (var item in report.Results)
            {
                var prefix = item.File + ": ";
                var line = details.FirstOrDefault(text => text.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
                item.Detail = line != null ? line.Substring(prefix.Length) : item.State == "Skipped" ? "Disabled in this profile." :
                    item.State == "Loaded" ? "The game registered this mod." : "Open the technical log for the error.";
            }
            return report;
        }

        private void BuildDiagnostics()
        {
            var report = ReadReport(launcher.Log);
            var openLog = Button("Open Game Log", () => Open(launcher.Log), true, 137);
            openLog.Enabled = File.Exists(launcher.Log);
            var layout = Page("Diagnostics", "Launch results for " + launcher.Profiles.Active.Name + ".",
                Button("Refresh", () => ShowPage(page), false, 91), openLog);
            var stack = Stack();
            layout.Controls.Add(stack, 0, 1);
            var summary = MakeCard(78);
            summary.Controls.Add(Label(File.Exists(launcher.Log) ?
                (report.Ready ? "Game reached its startup scene." : "The game has not reported a ready startup scene.") :
                "Start a modded session to see loading results here.", 12F, report.Ready ? Theme.Success : Theme.Muted, true));
            stack.Controls.Add(summary);
            var mods = Inventory();
            foreach (var result in report.Results)
            {
                var mod = mods.FirstOrDefault(item => item.Filename.Equals(result.File, StringComparison.OrdinalIgnoreCase));
                var card = MakeCard(77);
                var details = Table(1, 2, Theme.Surface);
                card.Controls.Add(details);
                var name = mod == null ? InstalledMod.Words(Path.GetFileNameWithoutExtension(result.File)) : mod.Name;
                details.Controls.Add(Label(name + "  ·  " + result.State, 11F,
                    result.State == "Failed" ? Theme.Error : result.State == "Loaded" ? Theme.Success : Theme.Muted, true), 0, 0);
                var message = Label(result.Detail, 9F, Theme.Muted);
                tips.SetToolTip(message, result.Detail);
                details.Controls.Add(message, 0, 1);
                stack.Controls.Add(card);
            }
        }
    }
}
