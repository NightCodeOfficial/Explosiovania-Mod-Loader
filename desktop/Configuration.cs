using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace ExplosiovaniaModManager
{
    internal sealed partial class MainForm
    {
        private InstalledMod configMod;
        private ThemedButton saveConfigButton;
        private Label draftStatus;

        private string DraftKey { get { return launcher.Profiles.Active.Id + "/" + configMod.Id; } }

        private string EditableJson()
        {
            string text;
            return drafts.TryGetValue(DraftKey, out text) ? text : SavedConfig();
        }

        private string SavedConfig()
        {
            return ModCatalog.ConfigWithDefaults(configMod, launcher.ConfigText(configMod.Filename));
        }

        private void SetDraft(string text)
        {
            if (text.Trim() == SavedConfig().Trim()) drafts.Remove(DraftKey);
            else drafts[DraftKey] = text;
            UpdateDraftStatus();
        }

        private void UpdateDraftStatus()
        {
            var dirty = configMod != null && drafts.ContainsKey(DraftKey);
            draftStatus.Text = dirty ? "Unsaved changes" : "Saved changes apply on the next launch";
            draftStatus.ForeColor = dirty ? Theme.Amber : Theme.Muted;
            saveConfigButton.Enabled = dirty;
        }

        private void BuildConfiguration()
        {
            var mods = Inventory();
            var layout = Page("Configuration", "Adjust mod settings for " + launcher.Profiles.Active.Name + ".");
            configMod = mods.FirstOrDefault(mod => mod.Filename == configFilename) ?? mods.FirstOrDefault();
            if (configMod == null)
            {
                var empty = MakeCard(83);
                empty.Dock = DockStyle.Top;
                empty.Controls.Add(Label("Install a mod to configure it here.", 11F, Theme.Muted));
                layout.Controls.Add(empty, 0, 1);
                return;
            }
            configFilename = configMod.Filename;
            var configLayout = Table(1, 4, Theme.Background);
            configLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(54)));
            configLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(46)));
            configLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            configLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, U(48)));
            layout.Controls.Add(configLayout, 0, 1);
            var selector = Combo("Mod to configure", mods.Cast<object>().ToArray());
            selector.Width = U(295);
            selector.SelectedItem = configMod;
            selector.SelectedIndexChanged += (sender, args) => {
                configFilename = ((InstalledMod)selector.SelectedItem).Filename;
                advanced = false;
                BeginInvoke(new Action(() => ShowPage("Configuration")));
            };
            var selectRow = Table(1, 2, Theme.Background);
            selectRow.RowStyles.Add(new RowStyle(SizeType.Absolute, U(21)));
            selectRow.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            selectRow.Controls.Add(Label("Mod", 9F, Theme.Muted), 0, 0);
            selectRow.Controls.Add(selector, 0, 1);
            configLayout.Controls.Add(selectRow, 0, 0);

            var graphical = Button("Settings", () => { advanced = false; ShowPage(page); });
            graphical.Active = !advanced;
            var json = Button("Advanced JSON", () => { advanced = true; ShowPage(page); }, false, 142);
            json.Active = advanced;
            configLayout.Controls.Add(Actions(graphical, json), 0, 1);
            var controls = Table(2, 1, Theme.Background);
            controls.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            controls.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            draftStatus = Label("", 9F, Theme.Muted);
            controls.Controls.Add(draftStatus, 0, 0);
            var reset = Button("Restore Defaults", RestoreDefaults, false, 142);
            reset.Enabled = configMod.Manifest.Properties != null || File.Exists(launcher.ModConfig(configMod.Filename));
            saveConfigButton = Button("Save Settings", SaveConfiguration, true, 115);
            var actionRow = Actions(reset, Button("Validate", ValidateConfiguration, false, 82), saveConfigButton);
            actionRow.AutoSize = true;
            actionRow.Padding = new Padding(0, U(6), 0, 0);
            controls.Controls.Add(actionRow, 1, 0);
            configLayout.Controls.Add(controls, 0, 3);
            UpdateDraftStatus();

            if (advanced)
            {
                var rich = new RichTextBox { Dock = DockStyle.Fill, BackColor = Theme.Surface, ForeColor = Theme.Text,
                    BorderStyle = BorderStyle.FixedSingle, Font = new Font("Consolas", 11F),
                    WordWrap = false, AcceptsTab = true, MaxLength = 1024 * 1024, AccessibleName = "Advanced JSON editor",
                    Text = FormatConfig(EditableJson()) };
                rich.TextChanged += (sender, args) => Try(() => SetDraft(rich.Text));
                rich.Disposed += (sender, args) => rich.Font.Dispose();
                configLayout.Controls.Add(rich, 0, 2);
                return;
            }
            var stack = Stack(8);
            configLayout.Controls.Add(stack, 0, 2);
            if (configMod.ManifestError != null)
                stack.Controls.Add(ConfigMessage("Manifest issue. " + configMod.ManifestError, Theme.Error));
            Dictionary<string, object> values;
            try { values = ModCatalog.ReadConfig(EditableJson()); }
            catch (Exception error)
            {
                stack.Controls.Add(ConfigMessage(error.Message + " Correct the file in Advanced JSON.", Theme.Error));
                return;
            }
            var schema = configMod.Manifest.Properties ?? new Dictionary<string, ModProperty>();
            foreach (var setting in schema)
            {
                object value;
                if (!values.TryGetValue(setting.Key, out value)) value = setting.Value.Default;
                stack.Controls.Add(ConfigCard(setting.Key, setting.Value, value, values));
            }
            var nested = 0;
            foreach (var item in values.Where(pair => !schema.ContainsKey(pair.Key)).ToArray())
            {
                string type = item.Value is bool ? "boolean" : item.Value is string ? "text" : ModCatalog.IsNumber(item.Value) ? "number" : null;
                if (type == null) { nested++; continue; }
                stack.Controls.Add(ConfigCard(item.Key, new ModProperty { Type = type }, item.Value, values));
            }
            if (nested != 0) stack.Controls.Add(ConfigMessage(nested + " nested or null settings are available in Advanced JSON.", Theme.Muted));
            if (stack.Controls.Count == 0)
                stack.Controls.Add(ConfigMessage("This mod has no configuration options yet. Add custom settings in Advanced JSON.", Theme.Muted));
        }

        private Card ConfigMessage(string message, Color color)
        {
            var card = MakeCard(68);
            var label = Label(message, 10F, color);
            tips.SetToolTip(label, message);
            card.Controls.Add(label);
            return card;
        }

        private Control ConfigCard(string key, ModProperty schema, object value, Dictionary<string, object> values)
        {
            var label = ModCatalog.PropertyLabel(key, schema);
            var card = MakeCard(73, 12);
            var row = Table(2, 1, Theme.Surface);
            row.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(243)));
            card.Controls.Add(row);
            var words = Table(1, 2, Theme.Surface);
            words.RowStyles.Add(new RowStyle(SizeType.Percent, 53));
            words.RowStyles.Add(new RowStyle(SizeType.Percent, 47));
            var title = Label(label, 11F, Theme.Text, true);
            words.Controls.Add(title, 0, 0);
            if (!String.IsNullOrEmpty(schema.Description))
            {
                var description = Label(schema.Description, 9F, Theme.Muted);
                words.Controls.Add(description, 0, 1);
                tips.SetToolTip(description, schema.Description);
            }
            else words.SetRowSpan(title, 2);
            row.Controls.Add(words, 0, 0);
            Action<object> changed = newValue => {
                values[key] = newValue;
                SetDraft(ModCatalog.Json.Serialize(values));
            };
            row.Controls.Add(SettingInput(label, schema, value, changed), 1, 0);
            return card;
        }

        private Control SettingInput(string label, ModProperty property, object value, Action<object> changed)
        {
            if (property.Type == "boolean")
            {
                var toggle = new Toggle { AccessibleName = label, Size = new Size(U(52), U(30)), Anchor = AnchorStyles.Right,
                    Checked = value is bool && (bool)value, Margin = new Padding(0, 0, U(3), 0) };
                toggle.CheckedChanged += (sender, args) => Try(() => changed(toggle.Checked));
                return toggle;
            }
            if (property.Type == "dropdown")
            {
                var combo = Combo(label, property.Options.Cast<object>().ToArray());
                combo.SelectedIndex = Array.IndexOf(property.Options, value as string);
                combo.Anchor = AnchorStyles.Left | AnchorStyles.Right;
                combo.SelectedIndexChanged += (sender, args) => Try(() => changed(combo.SelectedItem));
                return combo;
            }
            if (property.Type == "number" || property.Type == "slider")
                return NumericSetting(label, property, value, changed);
            var text = Input(label, value as string ?? "");
            text.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            text.MaxLength = property.MaxLength ?? 32767;
            text.TextChanged += (sender, args) => Try(() => changed(text.Text));
            if (property.Type == "text") return text;
            var group = Table(2, 1, Theme.Surface);
            group.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            group.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            group.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(75)));
            group.Controls.Add(text, 0, 0);
            if (property.Type == "file")
            {
                group.Controls.Add(Center(Button("Browse", () => {
                    using (var browse = new OpenFileDialog { Title = "Choose " + label })
                        if (browse.ShowDialog(this) == DialogResult.OK) text.Text = browse.FileName;
                }, false, 73)), 1, 0);
            }
            else if (property.Type == "color")
            {
                group.Controls.Add(Center(Button("Choose", () => {
                    using (var picker = new ColorDialog { FullOpen = true })
                    {
                        try { picker.Color = ColorTranslator.FromHtml(text.Text); }
                        catch (ArgumentException) { picker.Color = Theme.Accent; }
                        if (picker.ShowDialog(this) == DialogResult.OK)
                            text.Text = String.Format("#{0:X2}{1:X2}{2:X2}", picker.Color.R, picker.Color.G, picker.Color.B);
                    }
                }, false, 73)), 1, 0);
            }
            else
            {
                var record = Button("Record", () => {
                    text.ReadOnly = true;
                    text.Focus();
                    Status("Press a key or key combination. Escape cancels.");
                }, false, 73);
                text.PreviewKeyDown += (sender, args) => {
                    if (text.ReadOnly && args.KeyCode != Keys.Tab) args.IsInputKey = true;
                };
                text.KeyDown += (sender, args) => {
                    if (!text.ReadOnly) return;
                    args.SuppressKeyPress = true;
                    if (args.KeyCode == Keys.ShiftKey || args.KeyCode == Keys.ControlKey || args.KeyCode == Keys.Menu) return;
                    text.ReadOnly = false;
                    if (args.KeyCode != Keys.Escape)
                        text.Text = new KeysConverter().ConvertToInvariantString(args.KeyData);
                    Status(args.KeyCode == Keys.Escape ? "Key recording canceled." : "Key binding updated.");
                };
                text.LostFocus += (sender, args) => text.ReadOnly = false;
                group.Controls.Add(Center(record), 1, 0);
            }
            return group;
        }

        private static Control Center(Control control)
        {
            control.Anchor = AnchorStyles.Right;
            control.Margin = Padding.Empty;
            return control;
        }

        private Control NumericSetting(string label, ModProperty property, object value, Action<object> changed)
        {
            var min = property.Minimum ?? -1000000000000M;
            var max = property.Maximum ?? 1000000000000M;
            decimal number = 0;
            try { if (ModCatalog.IsNumber(value)) number = Convert.ToDecimal(value, CultureInfo.InvariantCulture); }
            catch (OverflowException) { }
            if (!property.Minimum.HasValue) min = Math.Min(min, number);
            if (!property.Maximum.HasValue) max = Math.Max(max, number);
            var step = property.Step ?? (number % 1 == 0 ? 1M : 0.01M);
            var clamped = Math.Max(min, Math.Min(max, number));
            if (property.Type == "slider" && (max - min) / step <= 10000 && max - min >= step)
            {
                var track = new DarkSlider { Maximum = (int)((max - min) / step), Offset = min, Increment = step,
                    Height = U(30), BackColor = Theme.Surface, AccessibleName = label, Anchor = AnchorStyles.Left | AnchorStyles.Right };
                track.Value = Math.Min(track.Maximum, (int)Math.Round((clamped - min) / step));
                var figure = Label(clamped.ToString("0.###", CultureInfo.InvariantCulture), 10F, Theme.Text, true);
                track.AccessibleDescription = figure.Text;
                figure.TextAlign = ContentAlignment.MiddleRight;
                track.ValueChanged += (sender, args) => Try(() => {
                    var updated = min + track.Value * step;
                    figure.Text = updated.ToString("0.###", CultureInfo.InvariantCulture);
                    track.AccessibleDescription = figure.Text;
                    changed(updated);
                });
                var slider = Table(2, 1, Theme.Surface);
                slider.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                slider.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
                slider.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, U(43)));
                slider.Controls.Add(track, 0, 0);
                slider.Controls.Add(figure, 1, 0);
                return slider;
            }
            var digits = Math.Max((decimal.GetBits(step)[3] >> 16) & 0x7f, (decimal.GetBits(clamped)[3] >> 16) & 0x7f);
            var spin = new NumericUpDown { Minimum = min, Maximum = max, Increment = step, Value = clamped,
                DecimalPlaces = Math.Min(12, digits), AccessibleName = label, TextAlign = HorizontalAlignment.Right,
                BackColor = Theme.Background, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
                Width = U(133), Anchor = AnchorStyles.Right };
            spin.ValueChanged += (sender, args) => Try(() => changed(spin.Value));
            return spin;
        }

        private void ValidateConfiguration()
        {
            if (configMod == null) return;
            ModCatalog.CheckConfig(configMod, ModCatalog.ReadConfig(EditableJson()));
            Status("Settings are valid.");
        }

        private void SaveConfiguration()
        {
            if (configMod == null || !drafts.ContainsKey(DraftKey)) return;
            ValidateConfiguration();
            launcher.Profiles.SaveConfig(configMod.Id, ModCatalog.ConfigWithDefaults(configMod, EditableJson()));
            drafts.Remove(DraftKey);
            UpdateDraftStatus();
            Status("Saved " + configMod.Name + " settings for " + launcher.Profiles.Active.Name + ".");
        }

        private void RestoreDefaults()
        {
            if (configMod == null) return;
            var values = ModCatalog.ReadConfig(EditableJson());
            if (configMod.Manifest.Properties != null)
            {
                foreach (var pair in configMod.Manifest.Properties)
                {
                    if (pair.Value.Default != null) values[pair.Key] = pair.Value.Default;
                    else values.Remove(pair.Key);
                }
            }
            else
                foreach (var pair in ModCatalog.ReadConfig(Profiles.ReadBounded(launcher.ModConfig(configMod.Filename), 1024 * 1024)))
                    values[pair.Key] = pair.Value;
            SetDraft(ModCatalog.Json.Serialize(values));
            ShowPage(page);
            Status("Default settings restored in the editor. Save Settings to apply.");
        }

        private static string FormatConfig(string text)
        {
            try { ConfigSyntax.Check(text); }
            catch (FormatException) { return text; }
            var result = new StringBuilder();
            var depth = 0;
            var quoted = false;
            var escape = false;
            Action line = () => { result.AppendLine(); result.Append(' ', depth * 2); };
            foreach (var character in text)
            {
                if (quoted)
                {
                    result.Append(character);
                    if (escape) escape = false;
                    else if (character == '\\') escape = true;
                    else if (character == '"') quoted = false;
                }
                else if (character == '"') { quoted = true; result.Append(character); }
                else if (character == '{' || character == '[') { result.Append(character); depth++; line(); }
                else if (character == '}' || character == ']') { depth--; line(); result.Append(character); }
                else if (character == ',') { result.Append(character); line(); }
                else if (character == ':') result.Append(": ");
                else if (!Char.IsWhiteSpace(character)) result.Append(character);
            }
            return result.ToString();
        }
    }
}
