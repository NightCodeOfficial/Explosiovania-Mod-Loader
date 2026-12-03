using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ExplosiovaniaModManager
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                bool first;
                using (var session = new System.Threading.Mutex(false, "Local\\Explosiovania.ModManager", out first))
                {
                    if (!first)
                    {
                        MessageBox.Show("The mod manager is already open.", "Explosiovania Mod Manager");
                        return;
                    }
                    Application.Run(new MainForm(new Launcher(
                        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))));
                }
            }
            catch (Exception error)
            {
                MessageBox.Show(error.Message, "Explosiovania Mod Manager", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }

    internal sealed class LauncherSettings
    {
        public string GameDirectory { get; set; }
        public string[] DisabledMods { get; set; }
        public bool DisableCaptureCompatibility { get; set; }
    }

    internal sealed class Launcher
    {
        internal static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Regex SaveName = new Regex(@"^save[0-9]+\.save$", RegexOptions.IgnoreCase);
        private static readonly string[] ModExtensions = { ".gd", ".pck", ".zip" };
        private static readonly string SavePath = Path.Combine("Godot", "app_userdata", "Explosiovania", "saves");
        private const string ModdedUserDirectory = "ExplosiovaniaModLoader/Game";
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private readonly string vanillaAppData;
        internal readonly string Profile;
        internal string Mods { get { return Path.Combine(Profile, "mods"); } }
        internal string Log { get { return LogFor(Profiles.Active); } }
        internal string SettingsFile { get { return Path.Combine(Profile, "launcher.json"); } }
        internal readonly Profiles Profiles;
        internal string GameDirectory;
        internal bool CaptureCompatibility;

        internal Launcher(string localAppData, string roamingAppData)
        {
            vanillaAppData = roamingAppData;
            Profile = Path.Combine(localAppData, "ExplosiovaniaModLoader");
            Directory.CreateDirectory(Mods);
            var settings = File.Exists(SettingsFile)
                ? json.Deserialize<LauncherSettings>(File.ReadAllText(SettingsFile, Utf8))
                : new LauncherSettings();
            if (settings == null) throw new IOException("Launcher settings are empty: " + SettingsFile);
            GameDirectory = IsGameDirectory(settings.GameDirectory) ? settings.GameDirectory : FindGameDirectory();
            CaptureCompatibility = !settings.DisableCaptureCompatibility;
            Profiles = new Profiles(Path.Combine(Profile, "profiles.json"), settings.DisabledMods, Mods);
        }

        internal void SaveSettings()
        {
            WriteText(SettingsFile, json.Serialize(new LauncherSettings
            {
                GameDirectory = GameDirectory,
                DisableCaptureCompatibility = !CaptureCompatibility
            }));
        }

        internal static bool IsMod(string path)
        {
            return ModExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);
        }

        internal string[] ListMods()
        {
            Directory.CreateDirectory(Mods);
            return Directory.EnumerateFiles(Mods).Where(IsMod).Select(Path.GetFileName)
                .OrderBy(name => name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        internal string ModConfig(string filename)
        {
            return Path.Combine(Mods, Path.GetFileNameWithoutExtension(filename) + ".json");
        }

        internal string ConfigText(string filename)
        {
            string value;
            if (Profiles.Active.Configs.TryGetValue(Path.GetFileNameWithoutExtension(filename), out value)) return value;
            var path = ModConfig(filename);
            return File.Exists(path) ? Profiles.ReadBounded(path, 1024 * 1024) : "{}";
        }

        internal string LogFor(ModProfile profile)
        {
            return Path.Combine(Profile, profile.Id == Profiles.LegacyId ? "modded.log" : "modded-" + profile.Id + ".log");
        }

        internal static void WriteText(string path, string contents)
        {
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, contents, Utf8);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static void InstallResource(string resource, string destination)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            using (var reader = new StreamReader(stream, Utf8))
            {
                var text = reader.ReadToEnd();
                if (!File.Exists(destination) || File.ReadAllText(destination, Utf8) != text)
                    WriteText(destination, text);
            }
        }

        internal int SeedSteamSaves()
        {
            var gameData = Path.Combine(vanillaAppData, ModdedUserDirectory);
            var marker = Path.Combine(gameData, "save-migration-complete");
            if (File.Exists(marker)) return 0;
            var prior = Path.Combine(Profile, "Roaming", SavePath);
            var destination = Path.Combine(gameData, "saves");
            var count = CopySaveSlots(prior, destination);
            var migrated = File.Exists(Path.Combine(Profile, "vanilla-saves-imported"));
            if (!migrated) count += CopySaveSlots(Path.Combine(vanillaAppData, SavePath), destination);
            if (migrated || count != 0 || Directory.Exists(destination) && Directory.EnumerateFiles(destination).Any())
            {
                Directory.CreateDirectory(gameData);
                WriteText(marker, "");
            }
            return count;
        }

        private static int CopySaveSlots(string source, string destination)
        {
            if (!Directory.Exists(source)) return 0;
            var files = Directory.EnumerateFiles(source).Where(path => SaveName.IsMatch(Path.GetFileName(path))).ToArray();
            if (files.Length == 0) return 0;
            Directory.CreateDirectory(destination);
            var count = 0;
            foreach (var file in files)
            {
                var target = Path.Combine(destination, Path.GetFileName(file));
                if (File.Exists(target)) continue;
                var pending = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.Copy(file, pending);
                    File.Move(pending, target);
                    count++;
                }
                finally { if (File.Exists(pending)) File.Delete(pending); }
            }
            return count;
        }

        internal void StartModded()
        {
            EnsureGameClosed();
            var info = PrepareModdedLaunch();
            SeedSteamSaves();
            using (Process.Start(info)) { }
        }

        internal ProcessStartInfo PrepareModdedLaunch()
        {
            if (!IsGameDirectory(GameDirectory)) throw new IOException("Locate the folder containing Explosiovania.exe and Explosiovania.pck.");
            var steam = Path.Combine(FindSteamDirectory(), "steam.exe");
            if (!File.Exists(steam)) throw new IOException("Steam was not found. Install or repair Steam before starting modded.");
            var loader = Path.Combine(Profile, "bootstrap");
            var active = Profiles.Active;
            var log = LogFor(active);
            Directory.CreateDirectory(loader);
            Directory.CreateDirectory(Mods);
            var pack = StageModdedPack(loader);
            InstallResource("bootstrap.gd", Path.Combine(loader, "bootstrap.gd"));
            InstallResource("bootstrap.tscn", Path.Combine(loader, "bootstrap.tscn"));
            var snapshot = new Dictionary<string, string>(active.Configs, StringComparer.OrdinalIgnoreCase);
            foreach (var filename in ListMods())
            {
                if (!active.IsEnabled(filename)) continue;
                var mod = ModCatalog.Read(Mods, filename);
                if (mod.Manifest.Properties == null) continue;
                try
                {
                    snapshot[mod.Id.ToLowerInvariant()] = ModCatalog.ConfigWithDefaults(mod, ConfigText(filename));
                }
                catch (FormatException) { /* The bootstrap reports invalid source configs per mod. */ }
                catch (InvalidOperationException) { }
                catch (IOException) { }
            }
            WriteText(Path.Combine(loader, "session.json"), json.Serialize(new
            {
                mods = Mods.Replace('\\', '/'),
                disabled = active.Disabled.Select(name => name.ToLowerInvariant()).ToArray(),
                configs = snapshot,
                capture_compatibility = CaptureCompatibility
            }));
            if (File.Exists(log)) File.Delete(log);
            return new ProcessStartInfo
            {
                FileName = steam,
                WorkingDirectory = Path.GetDirectoryName(steam),
                UseShellExecute = false,
                Arguments = "-applaunch 3737610 --main-pack \"" + pack +
                    "\" --scene \"" + Path.Combine(loader, "bootstrap.tscn") + "\" --log-file \"" + log + "\""
            };
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
        private static extern bool CreateHardLink(string newPath, string existingPath, IntPtr flags);

        private string StageModdedPack(string loader)
        {
            var original = new FileInfo(Path.Combine(GameDirectory, "Explosiovania.pck"));
            var staged = Path.Combine(loader, "Explosiovania.pck");
            var stampPath = Path.Combine(loader, "pack-source.txt");
            var sourceStamp = original.FullName + "\n" + original.Length + "\n" + original.LastWriteTimeUtc.Ticks;
            if (!File.Exists(staged) || !File.Exists(stampPath) || File.ReadAllText(stampPath, Utf8) != sourceStamp)
            {
                var pending = Path.Combine(loader, Guid.NewGuid().ToString("N") + ".pck");
                try
                {
                    if (!CreateHardLink(pending, original.FullName, IntPtr.Zero)) File.Copy(original.FullName, pending);
                    if (File.Exists(staged)) File.Delete(staged);
                    File.Move(pending, staged);
                    WriteText(stampPath, sourceStamp);
                }
                finally { if (File.Exists(pending)) File.Delete(pending); }
            }
            WriteText(Path.Combine(loader, "override.cfg"), "[application]\nconfig/use_custom_user_dir=true\nconfig/custom_user_dir_name=\"" +
                ModdedUserDirectory + "\"\n");
            return staged;
        }

        internal static void StartVanilla()
        {
            EnsureGameClosed();
            using (Process.Start(new ProcessStartInfo("steam://run/3737610") { UseShellExecute = true })) { }
        }

        private static void EnsureGameClosed()
        {
            if (IsGameRunning()) throw new InvalidOperationException("Close Explosiovania before starting another session.");
        }

        internal static bool IsGameRunning()
        {
            var processes = Process.GetProcessesByName("Explosiovania");
            foreach (var process in processes) process.Dispose();
            return processes.Length != 0;
        }

        internal static bool IsGameDirectory(string directory)
        {
            return !String.IsNullOrWhiteSpace(directory) &&
                File.Exists(Path.Combine(directory, "Explosiovania.exe")) &&
                File.Exists(Path.Combine(directory, "Explosiovania.pck"));
        }

        private static string FindSteamDirectory()
        {
            string steam = null;
            try { steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string; }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            return steam ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        }

        private static string FindGameDirectory()
        {
            var steam = FindSteamDirectory();
            var libraries = new List<string> { steam };
            var index = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
            if (File.Exists(index))
                foreach (Match match in Regex.Matches(File.ReadAllText(index), "\"path\"\\s+\"([^\"]+)\""))
                    libraries.Add(match.Groups[1].Value.Replace(@"\\", @"\"));
            return libraries.Select(library => Path.Combine(library, "steamapps", "common", "Explosiovania"))
                .FirstOrDefault(IsGameDirectory);
        }
    }

    internal sealed class ConfigSyntax
    {
        private static readonly Regex Space = new Regex(@"\G[ \t\r\n]*");
        private static readonly Regex StringToken = new Regex("\\G\"(?:[^\"\\\\\\x00-\\x1f]|\\\\(?:[\"\\\\/bfnrt]|u[0-9a-fA-F]{4}))*\"");
        private static readonly Regex Atom = new Regex(@"\G(?:true|false|null|-?(?:0|[1-9][0-9]*)(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?)");
        private readonly string text;
        private int cursor;

        private ConfigSyntax(string text) { this.text = text; }

        internal static void Check(string text)
        {
            var parser = new ConfigSyntax(text);
            if (parser.Peek() != '{') parser.Error("Expected a JSON object");
            parser.Value(0);
            if (parser.Peek() != '\0' || parser.cursor < text.Length) parser.Error("Unexpected text after the JSON object");
        }

        private char Peek()
        {
            cursor += Space.Match(text, cursor).Length;
            return cursor < text.Length ? text[cursor] : '\0';
        }

        private bool Take(char expected)
        {
            if (Peek() != expected) return false;
            cursor++;
            return true;
        }

        private void Token(Regex pattern, string error)
        {
            Peek();
            var match = pattern.Match(text, cursor);
            if (!match.Success) Error(error);
            cursor += match.Length;
        }

        private void Value(int depth)
        {
            if (depth >= 64) Error("JSON is nested too deeply");
            var kind = Peek();
            if (kind == '{' || kind == '[')
            {
                cursor++;
                var end = kind == '{' ? '}' : ']';
                if (Take(end)) return;
                do
                {
                    if (kind == '{')
                    {
                        Token(StringToken, "Expected a quoted key");
                        if (!Take(':')) Error("Expected ':'");
                    }
                    Value(depth + 1);
                } while (Take(','));
                if (!Take(end)) Error("Expected ',' or '" + end + "'");
            }
            else if (kind == '"') Token(StringToken, "Invalid JSON string");
            else Token(Atom, "Expected a JSON value");
        }

        private void Error(string message)
        {
            var line = 1;
            var column = 1;
            for (var i = 0; i < cursor; i++)
            {
                if (text[i] == '\n') { line++; column = 1; }
                else column++;
            }
            throw new FormatException(message + " (line " + line + ", column " + column + ").");
        }
    }
}
