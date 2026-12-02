using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace ExplosiovaniaModManager
{
    internal sealed class ModProfile
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public List<string> Disabled { get; set; }
        public Dictionary<string, string> Configs { get; set; }
        public override string ToString() { return Name; }

        internal bool IsEnabled(string filename)
        {
            return !Disabled.Contains(filename, StringComparer.OrdinalIgnoreCase);
        }

        internal ModProfile Copy()
        {
            return new ModProfile { Id = Id, Name = Name, Disabled = new List<string>(Disabled),
                Configs = new Dictionary<string, string>(Configs, StringComparer.OrdinalIgnoreCase) };
        }
    }

    internal sealed class ProfileIndex
    {
        public string ActiveId { get; set; }
        public List<ModProfile> Items { get; set; }
    }

    internal sealed class ProfileExport
    {
        public int Version { get; set; }
        public ModProfile Profile { get; set; }
    }

    internal sealed class Profiles
    {
        internal const string LegacyId = "default";
        private readonly string path;
        private readonly string modsDirectory;
        private ProfileIndex index;
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 8 * 1024 * 1024, RecursionLimit = 80 };
        internal IEnumerable<ModProfile> Items { get { return index.Items; } }
        internal ModProfile Active { get { return Items.Single(item => item.Id == index.ActiveId); } }

        internal Profiles(string path, string[] legacyDisabled, string modsDirectory)
        {
            this.path = path;
            this.modsDirectory = modsDirectory;
            if (File.Exists(path))
            {
                index = Json.Deserialize<ProfileIndex>(ReadBounded(path, 8 * 1024 * 1024));
                if (index == null || index.Items == null || index.Items.Count == 0 ||
                    index.Items.Any(p => p == null || p.Id == null || (p.Id != LegacyId && !IsGeneratedId(p.Id))) ||
                    index.Items.Select(p => p.Id).Distinct().Count() != index.Items.Count ||
                    !index.Items.Any(p => p.Id == index.ActiveId))
                    throw new IOException("The profile index is invalid. See " + path);
                foreach (var item in index.Items) Normalize(item);
                return;
            }
            var initial = Fresh("Default");
            initial.Id = LegacyId;
            initial.Disabled.AddRange(legacyDisabled ?? new string[0]);
            CopyDefaultConfigs(initial);
            index = new ProfileIndex { ActiveId = initial.Id, Items = new List<ModProfile> { initial } };
            Write(index);
        }

        private void CopyDefaultConfigs(ModProfile profile)
        {
            foreach (var mod in Directory.EnumerateFiles(modsDirectory).Where(Launcher.IsMod))
            {
                var key = Path.GetFileNameWithoutExtension(mod).ToLowerInvariant();
                var config = Path.Combine(modsDirectory, key + ".json");
                if (!File.Exists(config)) continue;
                try
                {
                    var text = ReadBounded(config, 1024 * 1024);
                    ConfigSyntax.Check(text);
                    profile.Configs[key] = text;
                }
                catch (FormatException) { /* Keep invalid legacy JSON visible for repair from the shared file. */ }
                catch (IOException) { /* Leave oversized or unavailable legacy files in place. */ }
            }
        }

        internal static string ReadBounded(string path, int bytes)
        {
            if (new FileInfo(path).Length > bytes) throw new IOException("File is too large: " + Path.GetFileName(path));
            return File.ReadAllText(path, Launcher.Utf8);
        }

        private static bool IsGeneratedId(string value)
        {
            Guid parsed;
            return Guid.TryParseExact(value, "N", out parsed);
        }

        private static ModProfile Fresh(string name)
        {
            return new ModProfile { Id = Guid.NewGuid().ToString("N"), Name = name,
                Disabled = new List<string>(), Configs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) };
        }

        private static void Normalize(ModProfile item)
        {
            item.Name = CheckName(item.Name);
            if (item.Disabled == null || item.Configs == null) throw new IOException("The profile is missing its mod settings.");
            item.Disabled = item.Disabled.Where(name => name != null && name == Path.GetFileName(name) && Launcher.IsMod(name))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var clean = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in item.Configs)
            {
                if (pair.Key.Length == 0 || pair.Key != Path.GetFileName(pair.Key) || pair.Value == null || pair.Value.Length > 1024 * 1024)
                    throw new IOException("The profile contains an invalid mod configuration.");
                ConfigSyntax.Check(pair.Value);
                clean.Add(pair.Key.ToLowerInvariant(), pair.Value);
            }
            item.Configs = clean;
        }

        private static string CheckName(string name)
        {
            name = (name ?? "").Trim();
            if (name.Length == 0 || name.Length > 48 || name.Any(Char.IsControl))
                throw new FormatException("Enter a profile name between 1 and 48 characters.");
            return name;
        }

        private void Write(ProfileIndex value)
        {
            Launcher.WriteText(path, Json.Serialize(value));
        }

        private void Change(Action<ProfileIndex> edit)
        {
            var draft = new ProfileIndex { ActiveId = index.ActiveId, Items = index.Items.Select(item => item.Copy()).ToList() };
            edit(draft);
            Write(draft);
            index = draft;
        }

        private static string UniqueName(ProfileIndex value, string name, string id)
        {
            name = CheckName(name);
            if (value.Items.Any(p => p.Id != id && String.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
                throw new FormatException("A profile with that name already exists.");
            return name;
        }

        internal void Switch(string id)
        {
            if (Active.Id != id) Change(value => value.ActiveId = value.Items.Single(p => p.Id == id).Id);
        }

        internal void Create(string name, string sourceId = null)
        {
            Change(value => {
                var profile = sourceId == null ? Fresh(name) : value.Items.Single(p => p.Id == sourceId).Copy();
                if (sourceId == null) CopyDefaultConfigs(profile);
                profile.Id = Guid.NewGuid().ToString("N");
                profile.Name = UniqueName(value, name, null);
                value.Items.Add(profile);
                value.ActiveId = profile.Id;
            });
        }

        internal void Rename(string id, string name)
        {
            Change(value => value.Items.Single(p => p.Id == id).Name = UniqueName(value, name, id));
        }

        internal void Enable(string filename, bool enabled)
        {
            Change(value => {
                var disabled = value.Items.Single(p => p.Id == value.ActiveId).Disabled;
                disabled.RemoveAll(name => name.Equals(filename, StringComparison.OrdinalIgnoreCase));
                if (!enabled) disabled.Add(filename);
            });
        }

        internal void SaveConfig(string id, string text)
        {
            ConfigSyntax.Check(text);
            Change(value => value.Items.Single(p => p.Id == value.ActiveId).Configs[id.ToLowerInvariant()] = text);
        }

        internal void Export(string id, string destination)
        {
            Launcher.WriteText(destination, Json.Serialize(new ProfileExport { Version = 1, Profile = Items.Single(p => p.Id == id) }));
        }

        internal void Import(string source)
        {
            var text = ReadBounded(source, 8 * 1024 * 1024);
            ConfigSyntax.Check(text);
            var bundle = Json.Deserialize<ProfileExport>(text);
            if (bundle == null || bundle.Version != 1 || bundle.Profile == null)
                throw new FormatException("Select an Explosiovania profile exported by the manager.");
            Normalize(bundle.Profile);
            Change(value => {
                var profile = bundle.Profile;
                profile.Id = Guid.NewGuid().ToString("N");
                var original = profile.Name;
                var suffix = 2;
                while (value.Items.Any(p => p.Name.Equals(profile.Name, StringComparison.OrdinalIgnoreCase)))
                {
                    var tail = " (" + suffix++ + ")";
                    profile.Name = original.Substring(0, Math.Min(original.Length, 48 - tail.Length)) + tail;
                }
                value.Items.Add(profile);
                value.ActiveId = profile.Id;
            });
        }
    }
}
