using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace ExplosiovaniaModManager
{
    internal sealed partial class MainForm : Form
    {
        private readonly Launcher launcher;
        private readonly Dictionary<string, ThemedButton> navigation = new Dictionary<string, ThemedButton>();
        private readonly Dictionary<string, string> drafts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Timer monitor = new Timer { Interval = 700 };
        private readonly ToolTip tips = new ToolTip();
        private TableLayoutPanel shell;
        private Panel body;
        private Label status;
        private ComboBox activeProfile;
        private ThemedButton startModded;
        private ThemedButton startVanilla;
        private string page = "Installed Mods";
        private string statusText = "";
        private bool statusError;
        private string configFilename;
        private bool advanced;
        private bool syncingProfiles;
        private float scale = 1F;
        private string runningProfile;
        private DateTime launchDeadline;
        private bool reportedReady;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hwnd);

        internal MainForm(Launcher launcher)
        {
            this.launcher = launcher;
            Text = "Explosiovania Mod Manager";
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10F);
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(1080, 710);
            MinimumSize = new Size(820, 590);
            StartPosition = FormStartPosition.CenterScreen;
            KeyPreview = true;
            Icon = Icon.ExtractAssociatedIcon(typeof(MainForm).Assembly.Location) ?? SystemIcons.Application;
            statusText = Launcher.IsGameDirectory(launcher.GameDirectory) ? "Ready to launch." : "Locate the game in Settings to start modded.";
            monitor.Tick += (sender, args) => Try(PollGame);
            FormClosing += (sender, args) => {
                if (drafts.Count != 0)
                    args.Cancel = MessageBox.Show(this, "Close and discard unsaved settings?", Text,
                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes;
            };
            FormClosed += (sender, args) => { monitor.Dispose(); tips.Dispose(); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDarkChrome();
            try { scale = Math.Max(96, GetDpiForWindow(Handle)) / 96F; }
            catch (EntryPointNotFoundException) { using (var graphics = CreateGraphics()) scale = graphics.DpiX / 96F; }
            MinimumSize = new Size(U(820), U(590));
            if (shell == null)
            {
                ClientSize = new Size(U(1080), U(710));
                BuildShell();
            }
        }

        private void ApplyDarkChrome()
        {
            int dark = 1;
            if (DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0)
                DwmSetWindowAttribute(Handle, 19, ref dark, 4);
            int caption = ColorTranslator.ToWin32(Theme.Sidebar);
            int captionText = ColorTranslator.ToWin32(Theme.Text);
            DwmSetWindowAttribute(Handle, 35, ref caption, 4);
            DwmSetWindowAttribute(Handle, 36, ref captionText, 4);
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            if (message.Msg != 0x02E0 || shell == null) return;
            scale = (message.WParam.ToInt64() & 0xffff) / 96F;
            var suggested = (NativeRect)Marshal.PtrToStructure(message.LParam, typeof(NativeRect));
            if (WindowState == FormWindowState.Normal)
                Bounds = Rectangle.FromLTRB(suggested.Left, suggested.Top, suggested.Right, suggested.Bottom);
            MinimumSize = new Size(U(820), U(590));
            BuildShell();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct NativeRect { internal int Left, Top, Right, Bottom; }

        private int U(int logical) { return (int)Math.Round(logical * scale); }

        private void BuildShell()
        {
            SuspendLayout();
            try
            {
                if (shell != null) shell.Dispose();
                navigation.Clear();
                shell = Table(2, 1, Theme.Background);
                shell.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(218)));
                shell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                shell.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                Controls.Add(shell);

                var sidebar = Table(1, 1, Theme.Sidebar);
                sidebar.Padding = new Padding(U(16), U(19), U(16), U(16));
                sidebar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                shell.Controls.Add(sidebar, 0, 0);
                var brand = Table(2, 1, Theme.Sidebar);
                brand.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(44)));
                brand.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                var emblem = new PictureBox { Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom, Image = Icon.ToBitmap(),
                    Margin = new Padding(0, U(3), U(9), U(6)), TabStop = false };
                emblem.Disposed += (sender, args) => emblem.Image.Dispose();
                brand.Controls.Add(emblem, 0, 0);
                brand.Controls.Add(Label("Explosiovania\nMod Manager", 11F, Theme.Text, true), 1, 0);
                SidebarRow(sidebar, brand, 56);
                startModded = Button("Start Modded", RunModded, true);
                SidebarRow(sidebar, startModded, 43);
                startVanilla = Button("Start Vanilla", () => {
                    Launcher.StartVanilla();
                    Status("Steam received the vanilla launch request.");
                });
                SidebarRow(sidebar, startVanilla, 43);
                SidebarRow(sidebar, Label("Active profile", 9F, Theme.Muted, true), 31);
                activeProfile = Combo("Active profile");
                activeProfile.SelectedIndexChanged += (sender, args) => {
                    if (syncingProfiles || activeProfile.SelectedItem == null) return;
                    Try(() => {
                        SwitchProfile(((ModProfile)activeProfile.SelectedItem).Id);
                    });
                };
                SidebarRow(sidebar, activeProfile, 41);
                SidebarRow(sidebar, Rule(), 13);
                foreach (var name in new[] { "Installed Mods", "Configuration", "Profiles", "Settings", "Diagnostics" })
                {
                    var target = name;
                    var button = Button(name, () => ShowPage(target));
                    button.Navigation = true;
                    navigation.Add(name, button);
                    SidebarRow(sidebar, button, 42);
                }
                sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                sidebar.RowCount++;
                var detection = Label(Launcher.IsGameDirectory(launcher.GameDirectory) ? "Game detected" : "Game folder needed", 9F,
                    Launcher.IsGameDirectory(launcher.GameDirectory) ? Theme.Success : Theme.Amber);
                SidebarRow(sidebar, detection, 25);

                var main = Table(1, 2, Theme.Background);
                main.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                main.RowStyles.Add(new RowStyle(SizeType.Absolute, U(39)));
                shell.Controls.Add(main, 1, 0);
                body = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, BackColor = Theme.Background };
                main.Controls.Add(body, 0, 0);
                status = Label(statusText, 9F, statusError ? Theme.Error : Theme.Muted);
                status.AccessibleName = "Launcher status";
                status.Padding = new Padding(U(25), 0, U(24), 0);
                status.BackColor = Theme.Sidebar;
                main.Controls.Add(status, 0, 1);
                SyncProfileSelector();
                UpdateLaunchButtons();
                ShowPage(page);
            }
            finally { ResumeLayout(true); }
        }

        private void SidebarRow(TableLayoutPanel sidebar, Control control, int height)
        {
            var row = sidebar.RowStyles.Count;
            sidebar.RowCount = row + 1;
            sidebar.RowStyles.Add(new RowStyle(SizeType.Absolute, U(height)));
            control.Margin = new Padding(0, U(2), 0, U(2));
            control.Dock = DockStyle.Fill;
            sidebar.Controls.Add(control, 0, row);
        }

        private Panel Rule()
        {
            var area = new Panel { BackColor = Theme.Sidebar };
            area.Paint += (sender, e) => {
                using (var pen = new Pen(Theme.Border)) e.Graphics.DrawLine(pen, 0, area.Height / 2, area.Width, area.Height / 2);
            };
            return area;
        }

        private void SyncProfileSelector()
        {
            syncingProfiles = true;
            try
            {
                activeProfile.Items.Clear();
                activeProfile.Items.AddRange(launcher.Profiles.Items.Cast<object>().ToArray());
                activeProfile.SelectedIndex = launcher.Profiles.Items.ToList().FindIndex(item => item.Id == launcher.Profiles.Active.Id);
            }
            finally { syncingProfiles = false; }
        }

        private void SwitchProfile(string id)
        {
            launcher.Profiles.Switch(id);
            ProfileChanged();
        }

        private void ProfileChanged()
        {
            SyncProfileSelector();
            ShowPage(page);
            Status("Active profile is " + launcher.Profiles.Active.Name + ".");
        }

        private void ShowPage(string target)
        {
            page = target;
            foreach (var item in navigation)
            {
                item.Value.Active = item.Key == page;
                item.Value.Invalidate();
            }
            body.SuspendLayout();
            try
            {
                while (body.Controls.Count != 0) body.Controls[0].Dispose();
                if (page == "Installed Mods") BuildInstalled();
                else if (page == "Configuration") BuildConfiguration();
                else if (page == "Profiles") BuildProfiles();
                else if (page == "Settings") BuildSettings();
                else BuildDiagnostics();
            }
            finally { body.ResumeLayout(true); }
        }

        private TableLayoutPanel Page(string title, string description, params Control[] extras)
        {
            var layout = Table(1, 2, Theme.Background);
            layout.Padding = new Padding(U(26), U(21), U(26), U(16));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(76)));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            body.Controls.Add(layout);
            var heading = Table(2, 2, Theme.Background);
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            heading.RowStyles.Add(new RowStyle(SizeType.Absolute, U(40)));
            heading.RowStyles.Add(new RowStyle(SizeType.Absolute, U(26)));
            heading.Controls.Add(Label(title, 22F, Theme.Text, true), 0, 0);
            heading.Controls.Add(Label(description, 10F, Theme.Muted), 0, 1);
            if (extras.Length != 0)
            {
                var actions = Actions(extras);
                actions.AutoSize = true;
                heading.Controls.Add(actions, 1, 0);
                heading.SetRowSpan(actions, 2);
            }
            layout.Controls.Add(heading, 0, 0);
            return layout;
        }

        private static TableLayoutPanel Table(int columns, int rows, Color background)
        {
            return new TableLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, ColumnCount = columns, RowCount = rows, BackColor = background };
        }

        private Label Label(string text, float size, Color color, bool bold = false)
        {
            var label = new Label { Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true, Margin = Padding.Empty, Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular), ForeColor = color };
            label.Disposed += (sender, args) => label.Font.Dispose();
            return label;
        }

        private ThemedButton Button(string text, Action action, bool primary = false, int width = 110)
        {
            var button = new ThemedButton { Text = text, Width = U(width), Height = U(37), Primary = primary,
                Font = new Font("Segoe UI Semibold", 9F), Radius = U(8), Margin = new Padding(0, 0, U(7), 0) };
            button.Click += (sender, args) => Try(action);
            button.Disposed += (sender, args) => button.Font.Dispose();
            return button;
        }

        private static FlowLayoutPanel Actions(params Control[] items)
        {
            var row = new FlowLayoutPanel { Dock = DockStyle.Fill, Margin = Padding.Empty, WrapContents = false,
                FlowDirection = FlowDirection.LeftToRight };
            row.Controls.AddRange(items);
            return row;
        }

        private ComboBox Combo(string label, params object[] values)
        {
            var combo = new DarkCombo { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Surface, ForeColor = Theme.Text, AccessibleName = label, Margin = Padding.Empty,
                DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = U(23) };
            combo.DrawItem += (sender, e) => {
                if (e.Index < 0) return;
                var selected = (e.State & DrawItemState.Selected) != 0;
                using (var brush = new SolidBrush(selected ? Theme.Selected : Theme.Surface)) e.Graphics.FillRectangle(brush, e.Bounds);
                var safe = Rectangle.Inflate(e.Bounds, -U(5), 0);
                TextRenderer.DrawText(e.Graphics, combo.Items[e.Index].ToString(), combo.Font, safe, Theme.Text,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                if ((e.State & DrawItemState.Focus) != 0) e.DrawFocusRectangle();
            };
            combo.Items.AddRange(values);
            if (values.Length > 0) combo.SelectedIndex = 0;
            return combo;
        }

        private TextBox Input(string accessibleName, string value = "")
        {
            return new TextBox { BackColor = Theme.Surface, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
                Text = value, AccessibleName = accessibleName, Margin = new Padding(0, U(4), 0, U(3)) };
        }

        private FlowLayoutPanel Stack(int gap = 9)
        {
            var stack = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Background, AutoScroll = true,
                FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty };
            Action resize = () => {
                var width = Math.Max(20, stack.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - U(2));
                foreach (Control control in stack.Controls) control.Width = width;
            };
            stack.SizeChanged += (sender, args) => resize();
            stack.ControlAdded += (sender, args) => {
                args.Control.Margin = new Padding(0, 0, 0, U(gap));
                resize();
            };
            return stack;
        }

        private Card MakeCard(int height, int padding = 15)
        {
            return new Card { Height = U(height), Radius = U(12), Padding = new Padding(U(padding)) };
        }

        private void Try(Action command)
        {
            try { command(); }
            catch (Exception error) { Status(error.Message, true); }
        }

        private void Status(string message, bool error = false)
        {
            statusText = message;
            statusError = error;
            if (status == null) return;
            status.Text = message;
            status.ForeColor = error ? Theme.Error : Theme.Muted;
            tips.SetToolTip(status, message);
        }

        private static void Open(string path)
        {
            using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })) { }
        }

        private void RunModded()
        {
            if (drafts.Keys.Any(key => key.StartsWith(launcher.Profiles.Active.Id + "/", StringComparison.Ordinal)) &&
                MessageBox.Show(this, "Start with this profile's saved settings?", Text,
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            launcher.StartModded();
            runningProfile = launcher.Profiles.Active.Id;
            launchDeadline = DateTime.UtcNow.AddSeconds(90);
            reportedReady = false;
            monitor.Start();
            UpdateLaunchButtons();
            Status("Waiting for Steam to start " + launcher.Profiles.Active.Name + "...");
            RefreshLaunchPage();
        }

        private void UpdateLaunchButtons()
        {
            startModded.Enabled = runningProfile == null && Launcher.IsGameDirectory(launcher.GameDirectory);
            startVanilla.Enabled = runningProfile == null;
        }

        private void PollGame()
        {
            if (runningProfile == null) { monitor.Stop(); return; }
            var profile = launcher.Profiles.Items.First(p => p.Id == runningProfile);
            var report = ReadReport(launcher.LogFor(profile));
            if (report.Ready && !reportedReady)
            {
                reportedReady = true;
                Status("Started " + profile.Name + ". " + report.Count("Loaded") + " mods loaded.");
                if (launcher.Profiles.Active.Id == runningProfile) RefreshLaunchPage();
            }
            var running = Launcher.IsGameRunning();
            if (running && (report.Ready || DateTime.UtcNow < launchDeadline)) return;
            if (!running && !report.Ready && DateTime.UtcNow < launchDeadline) return;
            var failed = !report.Ready;
            var finishedProfile = runningProfile;
            runningProfile = null;
            monitor.Stop();
            UpdateLaunchButtons();
            Status(failed ? "Steam did not finish the modded startup. Check Steam for a prompt and see Diagnostics for any game log." : "Modded session ended.", failed);
            if (launcher.Profiles.Active.Id == finishedProfile) RefreshLaunchPage();
        }

        private void RefreshLaunchPage()
        {
            if (page == "Installed Mods" && installedList != null) RenderInstalled();
            else if (page == "Diagnostics") ShowPage(page);
        }

        protected override bool ProcessCmdKey(ref Message message, Keys keyData)
        {
            if (page == "Configuration" && keyData == (Keys.Control | Keys.S))
            {
                Try(SaveConfiguration);
                return true;
            }
            return base.ProcessCmdKey(ref message, keyData);
        }
    }
}
