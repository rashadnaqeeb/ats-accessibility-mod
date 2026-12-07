using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ATSAccessibility.Settings
{
    /// <summary>
    /// The mod's settings tree + JSON persistence (ported from SayTheSpire2). Build the <see cref="Root"/>
    /// tree, then <see cref="Initialize"/> with a persistent directory: it loads <c>settings.json</c>
    /// (a flat <c>{ fullPath: value }</c> map), applies saved values over the in-code defaults, and
    /// saves back the normalized file. Every <c>Set</c> auto-saves (<see cref="MarkDirty"/>).
    ///
    /// Only settings that differ from their default are written (<see cref="Setting.IsDefault"/>), so
    /// a default changed in a later version reaches every player who never changed that setting. A
    /// file that still lists defaults loads normally and is trimmed by the next save. Saved keys with no
    /// setting yet are held until <see cref="ReapplyUnknown"/> (subtrees built after load) and kept
    /// across saves. A value that fails to load is logged and skipped; the rest still load.
    ///
    /// A file that is not valid JSON is copied to <c>settings.bad.json</c>, everything starts from
    /// defaults, and Initialize leaves the original in place (the first real change overwrites it).
    /// Writes go to a temporary file that then replaces the original, so a crash mid-write never leaves
    /// a truncated file. Stored in the directory the module passes (under BepInEx's config folder) so
    /// it survives a mod redeploy.
    ///
    /// No migrations: a file from another <see cref="SchemaVersion"/> is set aside as
    /// <c>settings.old.json</c> and everything starts from defaults. Bump the version whenever the
    /// schema changes in a way old values would break.
    /// </summary>
    public static class ModSettings
    {
        public static RootCategorySetting Root { get; } = new RootCategorySetting();

        private static bool _dirty;
        private static string _path;
        private static readonly Dictionary<string, Setting> _byPath = new Dictionary<string, Setting>();
        private static readonly Dictionary<string, JToken> _unknownKeys = new Dictionary<string, JToken>();

        /// <summary>The settings file format. A saved file with any other version is discarded.</summary>
        public const int SchemaVersion = 1;
        private const string VersionKey = "settings_version";

        public static void Initialize(string settingsDir)
        {
            try { Directory.CreateDirectory(settingsDir); }
            catch (Exception e) { Main.Log?.Error("[settings] could not create dir: " + e.Message); }
            _path = Path.Combine(settingsDir, "settings.json");
            Reindex();
            // Normalize the file (changed values and preserved unknown keys), unless it could not be
            // read: then the original stays as it is, beside its settings.bad.json copy.
            if (Load()) Save();
            Main.Log?.Log("[settings] initialized at " + _path);
        }

        /// <summary>Save pending changes, then forget the whole tree and the file path. Called from
        /// module Dispose, so the next Load builds the tree fresh instead of adding to it.</summary>
        public static void Reset()
        {
            SaveIfDirty();
            foreach (var child in new List<Setting>(Root.Children)) Root.Remove(child);
            _byPath.Clear();
            _unknownKeys.Clear();
            _path = null;
            _dirty = false;
            _batchDepth = 0;
        }

        public static void MarkDirty() { _dirty = true; SaveIfDirty(); }
        public static void SaveIfDirty() { if (_dirty) Save(); }

        public static T GetSetting<T>(string path) where T : Setting
            => (_byPath.TryGetValue(path, out var s) ? s : null) as T;

        /// <summary>Resolve a CATEGORY by dotted path, walking segment-wise from Root — the flat index
        /// holds leaves only, and category paths never contain dotted keys (unlike action-key leaves).</summary>
        public static CategorySetting GetCategory(string path)
        {
            CategorySetting cat = Root;
            foreach (var seg in path.Split('.'))
            {
                cat = cat != null ? cat.Get<CategorySetting>(seg) : null;
                if (cat == null) return null;
            }
            return cat;
        }

        /// <summary>Rebuild the flat FullPath → Setting index. Call after the tree is built or changes.</summary>
        public static void Reindex()
        {
            _byPath.Clear();
            Walk(Root);
        }

        private static void Walk(CategorySetting cat)
        {
            foreach (var c in cat.Children)
            {
                if (c is CategorySetting cc) Walk(cc);
                else _byPath[c.FullPath] = c; // flat: dotted keys (e.g. action keys) are stored verbatim
            }
        }

        /// <summary>Apply the saved file over the defaults. False when the file exists but could not
        /// be read or parsed: it is then copied to <c>settings.bad.json</c> and nothing is applied, and
        /// the caller should not overwrite it with a normalizing save.</summary>
        public static bool Load()
        {
            _unknownKeys.Clear();
            if (_path == null || !File.Exists(_path)) return true;
            Dictionary<string, JToken> doc;
            try
            {
                doc = JsonConvert.DeserializeObject<Dictionary<string, JToken>>(File.ReadAllText(_path));
            }
            catch (Exception e)
            {
                SetAside("settings.bad.json");
                Main.Log?.Error("[settings] could not read the file (using defaults; a copy is kept as settings.bad.json): " + e.Message);
                return false;
            }
            if (doc == null) return true; // an empty file

            int version = doc.TryGetValue(VersionKey, out var v) && v.Type == JTokenType.Integer ? v.ToObject<int>() : 0;
            if (version != SchemaVersion)
            {
                SetAside("settings.old.json");
                Main.Log?.Log("[settings] file is version " + version + ", not " + SchemaVersion
                    + ": starting from defaults (the old file is kept as settings.old.json)");
                return true;
            }
            foreach (var kv in doc)
            {
                if (kv.Key == VersionKey) continue;
                if (_byPath.TryGetValue(kv.Key, out var s)) LoadOne(kv.Key, s, kv.Value);
                else _unknownKeys[kv.Key] = kv.Value; // unknown (other version): keep it across saves
            }
            return true;
        }

        // One saved value onto its setting. A value that throws is skipped (the setting keeps its
        // default) so it cannot cost the values after it.
        private static void LoadOne(string path, Setting setting, JToken value)
        {
            try { setting.LoadValue(value); }
            catch (Exception e) { Main.Log?.Error("[settings] could not load " + path + " (keeping the default): " + e.Message); }
        }

        // Copy the settings file beside itself under another name, logging a failure.
        private static void SetAside(string name)
        {
            try { File.Copy(_path, Path.Combine(Path.GetDirectoryName(_path), name), overwrite: true); }
            catch (Exception e) { Main.Log?.Error("[settings] could not copy the file to " + name + ": " + e.Message); }
        }

        /// <summary>Apply previously-unknown saved keys to settings that now exist (subtrees created
        /// after the initial Load). Call after creating the new settings + Reindex.</summary>
        public static void ReapplyUnknown()
        {
            if (_unknownKeys.Count == 0) return;
            var applied = new List<string>();
            foreach (var kv in _unknownKeys)
                if (_byPath.TryGetValue(kv.Key, out var s)) { LoadOne(kv.Key, s, kv.Value); applied.Add(kv.Key); }
            foreach (var k in applied) _unknownKeys.Remove(k);
        }

        private static int _batchDepth;

        /// <summary>Suppress the per-change file writes while mutating MANY settings (the Reset
        /// buttons touch hundreds — a save each was a visible stall); one save when the batch ends.
        /// Direct Save() calls inside the batch defer too.</summary>
        public static void Batch(Action action)
        {
            _batchDepth++;
            try { action(); }
            finally { _batchDepth--; if (_batchDepth == 0) SaveIfDirty(); }
        }

        public static void Save()
        {
            if (_batchDepth > 0) { _dirty = true; return; } // deferred to the batch end
            _dirty = false;
            if (_path == null) return;
            try
            {
                var dict = new Dictionary<string, object> { [VersionKey] = SchemaVersion };
                foreach (var kv in _byPath)
                {
                    if (kv.Value.IsDefault) continue; // defaults are not persisted
                    dict[kv.Key] = kv.Value.BoxedValue ?? JValue.CreateNull(); // null = an inheriting override
                }
                foreach (var kv in _unknownKeys)
                    if (!dict.ContainsKey(kv.Key)) dict[kv.Key] = kv.Value;
                WriteAtomic(_path, JsonConvert.SerializeObject(dict, Formatting.Indented));
            }
            catch (Exception e) { Main.Log?.Error("[settings] save failed: " + e.Message); }
        }

        // Write the whole file to a temporary sibling, then swap it in, so a crash or a full disk
        // mid-write leaves the previous file whole.
        private static void WriteAtomic(string path, string text)
        {
            var tmp = path + ".tmp";
            File.WriteAllText(tmp, text);
            if (!File.Exists(path))
            {
                File.Move(tmp, path);
                return;
            }
            try
            {
                File.Replace(tmp, path, null);
            }
            catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
            {
                // Some runtimes and file systems cannot replace in place: overwrite, then clean up.
                File.Copy(tmp, path, overwrite: true);
                File.Delete(tmp);
            }
        }
    }
}
