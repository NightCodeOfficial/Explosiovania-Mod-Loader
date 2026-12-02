using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace ExplosiovaniaModManager
{
    internal sealed class ModProperty
    {
        public string Type { get; set; }
        public string Label { get; set; }
        public string Description { get; set; }
        public object Default { get; set; }
        public decimal? Minimum { get; set; }
        public decimal? Maximum { get; set; }
        public decimal? Step { get; set; }
        public string[] Options { get; set; }
        public int? MaxLength { get; set; }
        public bool Required { get; set; }
    }

    internal sealed class ModManifest
    {
        public string Id { get; set; }
        public string DisplayName { get; set; }
        public string Description { get; set; }
        public string Author { get; set; }
        public string Version { get; set; }
        public string Icon { get; set; }
        public string Category { get; set; }
        public Dictionary<string, ModProperty> Properties { get; set; }
    }

    internal sealed class InstalledMod
    {
        internal string Filename;
        internal string Path;
        internal string Id;
        internal ModManifest Manifest;
        internal string ManifestError;
        internal string PackPrefix;
        internal string Name { get { return String.IsNullOrWhiteSpace(Manifest.DisplayName) ? Words(Id) : Manifest.DisplayName; } }
        internal string Description { get { return String.IsNullOrWhiteSpace(Manifest.Description) ? "No description provided." : Manifest.Description; } }
        internal string Category { get { return String.IsNullOrWhiteSpace(Manifest.Category) ? "General" : Manifest.Category; } }
        public override string ToString() { return Name; }

        internal static string Words(string key)
        {
            var spaced = Regex.Replace(Regex.Replace(key, @"([a-z0-9])([A-Z])", "$1 $2"), @"[_-]+", " ").Trim();
            return spaced.Length == 0 ? "Mod" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(spaced);
        }

        internal Image ReadIcon()
        {
            var icon = Manifest.Icon;
            if (String.IsNullOrEmpty(icon) || !ModCatalog.SafeName(icon)) return null;
            try
            {
                if (PackPrefix != null)
                    using (var zip = ZipFile.OpenRead(Path))
                    {
                        var entry = zip.GetEntry(PackPrefix + icon);
                        if (entry == null || entry.Length > 1024 * 1024) return null;
                        using (var input = entry.Open()) return IconFrom(input);
                    }
                var localIcon = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Path), icon);
                if (!File.Exists(localIcon) || new FileInfo(localIcon).Length > 1024 * 1024) return null;
                using (var input = File.OpenRead(localIcon)) return IconFrom(input);
            }
            catch (IOException) { return null; }
            catch (ArgumentException) { return null; }
            catch (System.Runtime.InteropServices.ExternalException) { return null; }
        }

        private static Image IconFrom(Stream input)
        {
            using (var image = Image.FromStream(input, false, true))
                return image.Width > 512 || image.Height > 512 ? null : new Bitmap(image);
        }
    }

    internal static class ModCatalog
    {
        internal static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024, RecursionLimit = 80 };
        private static readonly Regex Identifier = new Regex(@"^[A-Za-z_][A-Za-z0-9_]{0,63}$");
        private static readonly Regex Name = new Regex(@"^[A-Za-z0-9_. -]{1,120}$");
        private static readonly Regex Reserved = new Regex(@"^(?:CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(?:\.|$)", RegexOptions.IgnoreCase);
        private const long MiB = 1024 * 1024;

        internal static bool SafeName(string name)
        {
            return Name.IsMatch(name) && !name.StartsWith(".") && !name.EndsWith(".") && name.Trim() == name && !Reserved.IsMatch(name);
        }

        private static bool ValidId(string id) { return Identifier.IsMatch(id) && !Reserved.IsMatch(id); }

        internal static InstalledMod Read(string directory, string filename)
        {
            var id = Path.GetFileNameWithoutExtension(filename);
            var mod = new InstalledMod { Id = id, Filename = filename, Path = Path.Combine(directory, filename), Manifest = new ModManifest() };
            try
            {
                var sidecar = Path.Combine(directory, id + ".manifest.json");
                if (File.Exists(sidecar))
                    mod.Manifest = ReadManifest(Profiles.ReadBounded(sidecar, (int)MiB), id);
                else if (Path.GetExtension(filename).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    using (var zip = ZipFile.OpenRead(mod.Path))
                    {
                        var prefix = "explosiovania_mods/" + id + "/";
                        var entry = zip.GetEntry(prefix + "manifest.json");
                        if (entry != null)
                        {
                            mod.Manifest = ReadManifest(ReadEntry(entry), id);
                            mod.PackPrefix = prefix;
                        }
                    }
            }
            catch (Exception error)
            {
                mod.ManifestError = error.Message;
            }
            return mod;
        }

        private static string ReadEntry(ZipArchiveEntry entry)
        {
            if (entry.Length > MiB) throw new IOException("The package manifest exceeds 1 MB.");
            using (var stream = entry.Open())
            using (var reader = new StreamReader(stream, Launcher.Utf8)) return reader.ReadToEnd();
        }

        private static ModManifest ReadManifest(string text, string id)
        {
            ConfigSyntax.Check(text);
            var result = Json.Deserialize<ModManifest>(text);
            if (result == null || !String.Equals(result.Id, id, StringComparison.Ordinal))
                throw new FormatException("Manifest ID must match " + id + ".");
            if (!String.IsNullOrEmpty(result.Icon) && !SafeName(result.Icon))
                throw new FormatException("Manifest icon must be a local filename.");
            if (result.Properties != null)
                foreach (var pair in result.Properties)
                {
                    var p = pair.Value;
                    if (p == null || !new[] { "boolean", "number", "slider", "dropdown", "text", "color", "file", "keybind" }.Contains(p.Type))
                        throw new FormatException("Unsupported property type for " + pair.Key + ".");
                    if (p.Minimum.HasValue && p.Maximum.HasValue && p.Minimum > p.Maximum ||
                        p.Step.HasValue && p.Step <= 0 || p.MaxLength.HasValue && p.MaxLength < 1 ||
                        p.Type == "slider" && (!p.Minimum.HasValue || !p.Maximum.HasValue || p.Minimum == p.Maximum) ||
                        p.Type == "dropdown" && (p.Options == null || p.Options.Length == 0 || p.Options.Any(String.IsNullOrEmpty)))
                        throw new FormatException("Invalid constraints for " + pair.Key + ".");
                    if (p.Default != null) CheckValue(pair.Key, p, p.Default);
                }
            return result;
        }

        internal static Dictionary<string, object> ReadConfig(string value)
        {
            ConfigSyntax.Check(value);
            var config = Json.DeserializeObject(value) as Dictionary<string, object>;
            if (config == null) throw new FormatException("The configuration must be a JSON object.");
            return config;
        }

        internal static string ConfigWithDefaults(InstalledMod mod, string text)
        {
            if (mod.Manifest.Properties == null) return text;
            Dictionary<string, object> values;
            try { values = ReadConfig(text); }
            catch (FormatException) { return text; } // Keep invalid JSON available for repair in the editor.
            catch (ArgumentException) { return text; }
            var added = false;
            foreach (var setting in mod.Manifest.Properties)
                if (!values.ContainsKey(setting.Key) && setting.Value.Default != null)
                {
                    values.Add(setting.Key, setting.Value.Default);
                    added = true;
                }
            return added ? Json.Serialize(values) : text;
        }

        internal static void CheckConfig(InstalledMod mod, Dictionary<string, object> values)
        {
            if (mod.Manifest.Properties == null) return;
            foreach (var pair in mod.Manifest.Properties)
            {
                object value;
                if (values.TryGetValue(pair.Key, out value)) CheckValue(pair.Key, pair.Value, value);
                else if (pair.Value.Required && pair.Value.Default == null) throw new FormatException("Enter " + PropertyLabel(pair.Key, pair.Value) + ".");
            }
        }

        internal static string PropertyLabel(string key, ModProperty property)
        {
            return String.IsNullOrWhiteSpace(property.Label) ? InstalledMod.Words(key) : property.Label;
        }

        internal static bool IsNumber(object value)
        {
            return value is int || value is long || value is decimal || value is double || value is float;
        }

        private static void CheckValue(string key, ModProperty p, object value)
        {
            var label = PropertyLabel(key, p);
            if (p.Type == "boolean")
            {
                if (!(value is bool)) throw new FormatException(label + " must be on or off.");
            }
            else if (p.Type == "number" || p.Type == "slider")
            {
                if (!IsNumber(value)) throw new FormatException(label + " must be a number.");
                var number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
                if (p.Minimum.HasValue && number < p.Minimum || p.Maximum.HasValue && number > p.Maximum)
                    throw new FormatException(label + " is outside its allowed range.");
                if (p.Step.HasValue && (number - (p.Minimum ?? 0)) % p.Step.Value != 0)
                    throw new FormatException(label + " must use increments of " + p.Step.Value.ToString(CultureInfo.InvariantCulture) + ".");
            }
            else
            {
                var text = value as string;
                if (text == null || p.Required && String.IsNullOrWhiteSpace(text))
                    throw new FormatException("Enter text for " + label + ".");
                if (p.MaxLength.HasValue && text.Length > p.MaxLength) throw new FormatException(label + " is too long.");
                if (p.Type == "dropdown" && !p.Options.Contains(text)) throw new FormatException("Choose a valid value for " + label + ".");
                if (p.Type == "color" && !Regex.IsMatch(text, "^#[0-9A-Fa-f]{6}$")) throw new FormatException(label + " must be a color like #9670CE.");
            }
        }

        internal static void Import(string source, string mods)
        {
            var filename = Path.GetFileName(source);
            var id = Path.GetFileNameWithoutExtension(source);
            var extension = Path.GetExtension(source).ToLowerInvariant();
            if (!Launcher.IsMod(filename) || !ValidId(id))
                throw new FormatException("Choose a .gd, .pck, or .zip with a mod ID using only letters, numbers, and underscores.");
            if (new FileInfo(source).Length > 256 * MiB) throw new IOException("Mod files must be smaller than 256 MB.");
            var stage = Path.Combine(mods, "_import_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            var moved = new List<string>();
            try
            {
                if (extension == ".zip")
                {
                    using (var zip = ZipFile.OpenRead(source))
                    {
                        CheckEntries(zip);
                        var prefix = "explosiovania_mods/" + id + "/";
                        if (zip.GetEntry(prefix + "main.gd") != null)
                        {
                            CheckPack(zip, id);
                            File.Copy(source, Path.Combine(stage, filename));
                        }
                        else ExtractBundle(zip, stage, id);
                    }
                }
                else
                {
                    if (extension == ".pck") CheckPck(source);
                    File.Copy(source, Path.Combine(stage, filename));
                    var manifest = Path.Combine(Path.GetDirectoryName(source), id + ".manifest.json");
                    if (File.Exists(manifest))
                    {
                        var specification = ReadManifest(Profiles.ReadBounded(manifest, (int)MiB), id);
                        foreach (var sidecar in Sidecars(id, specification.Icon))
                        {
                            var path = Path.Combine(Path.GetDirectoryName(source), sidecar);
                            if (File.Exists(path) && new FileInfo(path).Length <= MiB) File.Copy(path, Path.Combine(stage, sidecar));
                        }
                    }
                    var config = Path.Combine(Path.GetDirectoryName(source), id + ".json");
                    if (File.Exists(config) && !File.Exists(Path.Combine(stage, id + ".json")))
                        File.Copy(config, Path.Combine(stage, id + ".json"));
                }
                if (Directory.EnumerateFiles(mods).Any(file => Launcher.IsMod(file) &&
                    Path.GetFileNameWithoutExtension(file).Equals(id, StringComparison.OrdinalIgnoreCase)))
                    throw new IOException("A mod with ID " + id + " is already installed.");
                var stagedConfig = Path.Combine(stage, id + ".json");
                if (File.Exists(stagedConfig)) ReadConfig(Profiles.ReadBounded(stagedConfig, (int)MiB));
                var pending = Directory.GetFiles(stage);
                if (pending.Any(file => File.Exists(Path.Combine(mods, Path.GetFileName(file))) || Directory.Exists(Path.Combine(mods, Path.GetFileName(file)))))
                    throw new IOException("A file with the same name already exists in the mods folder.");
                foreach (var file in pending.OrderBy(Launcher.IsMod))
                {
                    var target = Path.Combine(mods, Path.GetFileName(file));
                    File.Move(file, target);
                    moved.Add(target);
                }
            }
            catch
            {
                foreach (var file in moved) File.Delete(file);
                throw;
            }
            finally
            {
                foreach (var file in Directory.EnumerateFiles(stage)) File.Delete(file);
                Directory.Delete(stage);
            }
        }

        internal static void Delete(string mods, string filename)
        {
            if (String.IsNullOrEmpty(filename) || filename != Path.GetFileName(filename) || !Launcher.IsMod(filename))
                throw new IOException("Choose a mod installed in the mods folder.");
            var path = Path.Combine(mods, filename);
            if (!File.Exists(path)) return;

            var id = Path.GetFileNameWithoutExtension(filename);
            var files = new List<string> { path };
            var sharedSidecars = Directory.EnumerateFiles(mods).Any(other => Launcher.IsMod(other) &&
                !Path.GetFileName(other).Equals(filename, StringComparison.OrdinalIgnoreCase) &&
                Path.GetFileNameWithoutExtension(other).Equals(id, StringComparison.OrdinalIgnoreCase));
            if (!sharedSidecars)
                files.AddRange(Sidecars(id, null).Select(name => Path.Combine(mods, name)).Where(File.Exists));

            var staging = Path.Combine(mods, "_delete_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(staging);
            var moved = new List<string>();
            try
            {
                foreach (var file in files)
                {
                    File.Move(file, Path.Combine(staging, Path.GetFileName(file)));
                    moved.Add(file);
                }
            }
            catch
            {
                foreach (var file in moved.AsEnumerable().Reverse())
                    File.Move(Path.Combine(staging, Path.GetFileName(file)), file);
                Directory.Delete(staging);
                throw;
            }
            foreach (var file in moved) File.Delete(Path.Combine(staging, Path.GetFileName(file)));
            Directory.Delete(staging);
        }

        private static IEnumerable<string> Sidecars(string id, string icon)
        {
            yield return id + ".manifest.json";
            yield return id + ".json";
            if (!String.IsNullOrEmpty(icon) && new[] { ".png", ".jpg", ".jpeg", ".ico" }.Contains(Path.GetExtension(icon).ToLowerInvariant()))
                yield return icon;
        }

        private static void CheckEntries(ZipArchive zip)
        {
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            if (zip.Entries.Count > 4096) throw new IOException("The archive contains too many files.");
            foreach (var entry in zip.Entries)
            {
                var name = entry.FullName.TrimEnd('/');
                if (name.Split('/').Any(part => !SafeName(part)) || !names.Add(name) ||
                    ((entry.ExternalAttributes >> 16) & 0xF000) == 0xA000)
                    throw new IOException("Unsafe or duplicate archive path: " + entry.FullName);
                total += entry.Length;
                if (entry.Length < 0 || entry.Length > 256 * MiB || total > 256 * MiB)
                    throw new IOException("The expanded archive exceeds the 256 MB limit.");
            }
        }

        private static void CheckPack(ZipArchive zip, string id)
        {
            var prefix = "explosiovania_mods/" + id + "/";
            if (zip.GetEntry(prefix + "main.gd") == null ||
                zip.Entries.Any(entry => !entry.FullName.StartsWith(prefix, StringComparison.Ordinal) &&
                    entry.FullName != "explosiovania_mods/"))
                throw new IOException("The Godot ZIP must keep its files under " + prefix + ".");
            var manifest = zip.GetEntry(prefix + "manifest.json");
            if (manifest != null) ReadManifest(ReadEntry(manifest), id);
        }

        private static void ExtractBundle(ZipArchive zip, string stage, string id)
        {
            var payloads = zip.Entries.Where(entry => entry.FullName == id + ".gd" ||
                entry.FullName == id + ".pck" || entry.FullName == id + ".zip").ToArray();
            if (payloads.Length != 1) throw new IOException("The ZIP must contain one mod file named " + id + ".gd, .pck, or .zip.");
            var manifest = zip.GetEntry(id + ".manifest.json");
            var icon = manifest == null ? null : ReadManifest(ReadEntry(manifest), id).Icon;
            var allowed = Sidecars(id, icon).Concat(new[] { payloads[0].FullName });
            if (zip.Entries.Any(entry => !allowed.Contains(entry.FullName)))
                throw new IOException("The ZIP contains unexpected files. Include only the mod, its manifest, config, and icon.");
            foreach (var entry in zip.Entries)
            {
                using (var input = entry.Open())
                using (var output = File.Open(Path.Combine(stage, entry.FullName), FileMode.CreateNew))
                {
                    var buffer = new byte[64 * 1024];
                    long written = 0;
                    int count;
                    while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                    {
                        written += count;
                        if (written > entry.Length) throw new IOException("Archive entry exceeds its declared size: " + entry.FullName);
                        output.Write(buffer, 0, count);
                    }
                    if (written != entry.Length) throw new IOException("Incomplete archive entry: " + entry.FullName);
                }
            }
            var payload = Path.Combine(stage, payloads[0].FullName);
            if (Path.GetExtension(payload) == ".pck") CheckPck(payload);
            if (Path.GetExtension(payload) == ".zip")
                using (var pack = ZipFile.OpenRead(payload)) { CheckEntries(pack); CheckPack(pack, id); }
        }

        private static void CheckPck(string file)
        {
            using (var stream = File.OpenRead(file))
            {
                if (stream.Length < 32 || stream.ReadByte() != 'G' || stream.ReadByte() != 'D' ||
                    stream.ReadByte() != 'P' || stream.ReadByte() != 'C')
                    throw new IOException("The file is not a Godot resource pack.");
            }
        }
    }
}
