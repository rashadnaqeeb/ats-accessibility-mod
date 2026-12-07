using System;
using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;

namespace ATSAccessibility.Tests
{
    // Shared fakes for the scanner tests, ported from the Civ V mod's Lua test harness (the Cursor
    // stub, installStubBackend, the in-memory Prefs, ScannerCore.CATEGORIES). Positions replace the
    // Lua plotIndex: an entry carries its (x, y) directly.

    /// <summary>The mod's words, answered from a small English table that uses the Lua strings'
    /// texts, so assertions on spoken lines carry over. An unknown key comes back as itself, as the
    /// Lua harness did.</summary>
    public sealed class FakeScanText : IScanText
    {
        public readonly Dictionary<string, string> Table = new Dictionary<string, string>
        {
            ["scanner.here"] = "here",
            ["scanner.empty"] = "empty",
            ["scanner.count"] = "{index} of {total}",
            ["scanner.jump.no_return"] = "no jump to return from",
            ["scanner.direction.set"] = "scanning {direction}",
            ["scanner.direction.cleared"] = "direction cleared",
            ["scanner.search.results"] = "search results",
            ["scanner.search.no_match"] = "no match for {query}",
            ["scanner.custom.none"] = "no custom category {number}",
            ["scanner.sub.all"] = "All",
            ["scanner.dir.n"] = "n",
            ["scanner.dir.ne"] = "ne",
            ["scanner.dir.e"] = "e",
            ["scanner.dir.se"] = "se",
            ["scanner.dir.s"] = "s",
            ["scanner.dir.sw"] = "sw",
            ["scanner.dir.w"] = "w",
            ["scanner.dir.nw"] = "nw",
            ["scanner.dir.n.long"] = "north",
            ["scanner.dir.ne.long"] = "northeast",
            ["scanner.dir.e.long"] = "east",
            ["scanner.dir.se.long"] = "southeast",
            ["scanner.dir.s.long"] = "south",
            ["scanner.dir.sw.long"] = "southwest",
            ["scanner.dir.w.long"] = "west",
            ["scanner.dir.nw.long"] = "northwest",
            ["scanner.dir.step"] = "{count}{direction}",
            ["scanner.dir.step.long"] = "{count} {direction}",
        };

        public string Text(string textKey)
            => textKey != null && Table.TryGetValue(textKey, out var text) ? text : textKey;

        public string Text(string textKey, object args)
        {
            string text = Text(textKey);
            if (args == null) return text;
            foreach (var property in args.GetType().GetProperties())
                text = text.Replace("{" + property.Name + "}", property.GetValue(args)?.ToString() ?? "");
            return text;
        }
    }

    /// <summary>The map the navigator runs on. The cursor does not follow a jump unless
    /// <see cref="FollowJumps"/> is set: the Lua Cursor stub's jumpTo did not move it either.</summary>
    public sealed class FakeScanHost : IScanHost
    {
        public ScanPos? Cursor { get; set; } = new ScanPos(0, 0);
        public bool FollowJumps;
        public readonly List<ScanPos> Jumps = new List<ScanPos>();
        public readonly List<ScanPos> Moves = new List<ScanPos>();
        public readonly List<(ScanPos Origin, ScanPos Target)> Beeps = new List<(ScanPos, ScanPos)>();
        public readonly List<string> Errors = new List<string>();
        public List<ScanCustomDef> CustomDefs = new List<ScanCustomDef>();

        public bool AutoMove { get; set; }
        public bool CompassDirection { get; set; }
        public bool DirectionScope { get; set; }
        public bool Coordinates { get; set; }

        public string JumpTo(ScanPos position)
        {
            Jumps.Add(position);
            if (FollowJumps) Cursor = position;
            return "jumped to " + position.X + "," + position.Y;
        }

        public void MoveTo(ScanPos position)
        {
            Moves.Add(position);
            if (FollowJumps) Cursor = position;
        }

        public void Beep(ScanPos origin, ScanPos target) => Beeps.Add((origin, target));

        public IReadOnlyList<ScanCustomDef> CustomCategories() => CustomDefs;

        public void Error(string message) => Errors.Add(message);
    }

    /// <summary>The Lua installStubBackend: answers whatever <see cref="Entries"/> holds, validates
    /// and names through settable functions.</summary>
    public sealed class StubBackend : IScanBackend
    {
        public List<ScanEntry> Entries = new List<ScanEntry>();
        public Func<IEnumerable<ScanEntry>> ScanOverride;
        public Func<ScanEntry, ScanPos?, bool> Validator = (entry, cursor) => true;
        // The grouped-entry contract: the instance's own name when it has one.
        public Func<ScanEntry, string> Formatter = entry => entry.InstanceName ?? entry.ItemName;
        public int ScanCount;

        public string Name => "stub";

        public IEnumerable<ScanEntry> Scan()
        {
            ScanCount++;
            return ScanOverride != null ? ScanOverride() : Entries;
        }

        public bool Validate(ScanEntry entry, ScanPos? cursor) => Validator(entry, cursor);

        public string FormatName(ScanEntry entry) => Formatter(entry);
    }

    /// <summary>The Lua tests' prefsStore: one dictionary behind every getter and setter.</summary>
    public sealed class MemoryPrefs : IScanPrefs
    {
        public readonly Dictionary<string, object> Store = new Dictionary<string, object>();

        public bool GetBool(string key, bool fallback) => Store.TryGetValue(key, out var v) ? (bool)v : fallback;
        public void SetBool(string key, bool value) => Store[key] = value;
        public int GetInt(string key, int fallback) => Store.TryGetValue(key, out var v) ? (int)v : fallback;
        public void SetInt(string key, int value) => Store[key] = value;
        public string GetString(string key, string fallback) => Store.TryGetValue(key, out var v) ? (string)v : fallback;
        public void SetString(string key, string value) => Store[key] = value;
    }

    public static class ScannerTestKit
    {
        private static ScanCategoryDef Units(ScanTaxonomy taxonomy, string key, string label, bool barbarians = false)
        {
            var category = taxonomy.Add(new ScanCategoryDef(key, ScanLabel.Text(label)))
                .Sub("melee", ScanLabel.Text("Melee"))
                .Sub("ranged", ScanLabel.Text("Ranged"))
                .Sub("siege", ScanLabel.Text("Siege"))
                .Sub("mounted", ScanLabel.Text("Mounted"))
                .Sub("naval", ScanLabel.Text("Naval"))
                .Sub("air", ScanLabel.Text("Air"))
                .Sub("civilian", ScanLabel.Text("Civilian"))
                .Sub("great_people", ScanLabel.Text("Great people"));
            if (barbarians) category.Sub("barbarians", ScanLabel.Text("Barbarians"));
            return category;
        }

        /// <summary>The Lua ScannerCore.CATEGORIES, same keys and order, English labels.</summary>
        public static ScanTaxonomy Taxonomy()
        {
            var t = new ScanTaxonomy();
            t.Add(new ScanCategoryDef("cities", ScanLabel.Text("Cities")))
                .Sub("my", ScanLabel.Text("My cities"))
                .Sub("teammate", ScanLabel.Text("Teammate cities"))
                .Sub("city_states", ScanLabel.Text("City-states"))
                .Sub("neutral", ScanLabel.Text("Neutral cities"))
                .Sub("enemy", ScanLabel.Text("Enemy cities"))
                .Sub("barb", ScanLabel.Text("Barbarian camps"));
            foreach (var key in new[] { "improvements", "pillaged" })
            {
                t.Add(new ScanCategoryDef(key, ScanLabel.Text(key == "improvements" ? "Improvements" : "Pillaged")))
                    .Sub("my", ScanLabel.Text("My"))
                    .Sub("teammate", ScanLabel.Text("Teammate"))
                    .Sub("neutral", ScanLabel.Text("Neutral"))
                    .Sub("enemy", ScanLabel.Text("Enemy"));
            }
            t.Add(new ScanCategoryDef("recommendations", ScanLabel.Text("Recommendations")));
            Units(t, "units_my", "My units");
            Units(t, "units_teammate", "Teammate units");
            Units(t, "units_neutral", "Neutral units");
            Units(t, "units_enemy", "Enemy units", barbarians: true);
            t.Add(new ScanCategoryDef("resources", ScanLabel.Text("Resources")))
                .Sub("strategic", ScanLabel.Text("Strategic"))
                .Sub("luxury", ScanLabel.Text("Luxury"))
                .Sub("bonus", ScanLabel.Text("Bonus"));
            t.Add(new ScanCategoryDef("worked_tiles", ScanLabel.Text("Worked tiles")));
            var yields = t.Add(new ScanCategoryDef("yields", ScanLabel.Text("Yields")) { Resort = true });
            foreach (var y in new[] { "food", "production", "gold", "science", "culture", "faith" })
                yields.Sub(y, ScanLabel.Text(y));
            t.Add(new ScanCategoryDef("special", ScanLabel.Text("Special")))
                .Sub("natural_wonders", ScanLabel.Text("Natural wonders"))
                .Sub("ancient_ruins", ScanLabel.Text("Ancient ruins"));
            t.Add(new ScanCategoryDef("terrain", ScanLabel.Text("Terrain")))
                .Sub("base", ScanLabel.Text("Base terrain"))
                .Sub("features", ScanLabel.Text("Features"))
                .Sub("freshwater", ScanLabel.Text("Fresh water"))
                .Sub("elevation", ScanLabel.Text("Elevation"));
            t.Add(new ScanCategoryDef("geography", ScanLabel.Text("Geography")))
                .Sub("landmasses", ScanLabel.Text("Landmasses"))
                .Sub("oceans", ScanLabel.Text("Oceans"));
            t.Add(new ScanCategoryDef("waypoints", ScanLabel.Text("Waypoints")));
            t.Add(new ScanCategoryDef("targets", ScanLabel.Text("Targets")) { AutoMove = true })
                .Sub("units", ScanLabel.Text("Units"))
                .Sub("cities", ScanLabel.Text("Cities"));
            return t;
        }

        /// <summary>The Lua T.mkEntry. The default key mirrors its "test:plotIndex:name".</summary>
        public static ScanEntry Entry(string category, string sub, string name, int x, int y, string key = null,
            string itemKey = null, string instanceName = null, double sortKey = 0, IScanBackend backend = null)
            => new ScanEntry
            {
                Position = new ScanPos(x, y),
                Backend = backend,
                Category = category,
                Subcategory = sub,
                ItemName = name,
                ItemKey = itemKey,
                InstanceName = instanceName,
                Key = key ?? "test:" + x + "," + y + ":" + name,
                SortKey = sortKey,
            };

        public static int CategoryIndex(ScanTaxonomy taxonomy, string key)
            => taxonomy.Categories.FindIndex(c => c.Key == key);

        public static SnapCategory FindCategory(ScanSnapshot snapshot, string key)
            => snapshot.Categories.Find(c => c.Key == key);

        public static SnapSubcategory FindSub(SnapCategory category, string key)
            => category.Subcategories.Find(s => s.Key == key);

        public static int SubIndex(SnapCategory category, string key)
            => category.Subcategories.FindIndex(s => s.Key == key);

        public static ScanCustomDef CustomDef(string key, string name, IEnumerable<(string Category, string Sub, string Label)> selectors = null,
            IEnumerable<string> keywords = null)
        {
            var def = new ScanCustomDef { Key = key, Name = name };
            if (selectors != null)
                foreach (var (category, sub, label) in selectors)
                    def.Selectors.Add(new ScanSelector { Category = category, Subcategory = sub, Label = ScanLabel.Text(label) });
            if (keywords != null) def.Keywords.AddRange(keywords);
            return def;
        }
    }

    /// <summary>A navigator on the test taxonomy and the square grid, with every fake wired in:
    /// the Lua navigation suite's setup().</summary>
    public sealed class ScanRig
    {
        public readonly FakeScanText Text = new FakeScanText();
        public readonly FakeScanHost Host = new FakeScanHost();
        public readonly StubBackend Backend = new StubBackend();
        public readonly ScanTaxonomy Taxonomy = ScannerTestKit.Taxonomy();
        public readonly SquareGeometry Geometry;
        public readonly ScanNav Nav;
        public bool LongForm;

        public ScanRig()
        {
            Geometry = new SquareGeometry(new ScanDirectionWords(Text, () => LongForm));
            Nav = new ScanNav(Taxonomy, Geometry, Host, Text);
            Nav.AddBackend(Backend);
        }

        public List<ScanEntry> Entries
        {
            get => Backend.Entries;
            set => Backend.Entries = value;
        }

        public ScanEntry Entry(string category, string sub, string name, int x, int y, string key = null,
            string itemKey = null, string instanceName = null, double sortKey = 0)
            => ScannerTestKit.Entry(category, sub, name, x, y, key, itemKey, instanceName, sortKey, Backend);

        public int CategoryIndex(string key) => ScannerTestKit.CategoryIndex(Taxonomy, key);

        public SnapCategory CurrentCategory => Nav.Snapshot.Categories[Nav.CategoryIndex];
        public SnapSubcategory CurrentSub => CurrentCategory.Subcategories[Nav.SubcategoryIndex];
        public SnapItem CurrentItem => CurrentSub.Items[Nav.ItemIndex];
        public SnapInstance CurrentInstance => CurrentItem.Instances[Nav.InstanceIndex];

        /// <summary>The "all" subcategory of the snapshot's first category (cities, with no
        /// custom categories).</summary>
        public List<SnapItem> CitiesAllItems => Nav.Snapshot.Categories[0].Subcategories[0].Items;
    }
}
