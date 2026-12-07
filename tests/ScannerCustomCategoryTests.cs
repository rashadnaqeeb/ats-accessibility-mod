using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from tests/scanner_custom_category_test.lua: the player's own categories as the
    // snapshot builds them from their definitions.
    public class ScannerCustomCategoryTests
    {
        private static readonly ScanTaxonomy Taxonomy = ScannerTestKit.Taxonomy();
        private static readonly FakeScanText Text = new FakeScanText();
        private static readonly SquareGeometry Geometry = new SquareGeometry(new ScanDirectionWords(Text, null));

        private static ScanSnapshot Build(ScanCustomDef def, params ScanEntry[] entries)
            => ScanSnap.Build(Taxonomy, entries, new ScanPos(0, 0), Geometry, new List<ScanCustomDef> { def });

        private static ScanEntry Entry(string category, string sub, string name, int x, string itemKey = null, string instanceName = null)
            => ScannerTestKit.Entry(category, sub, name, x, 0, itemKey: itemKey, instanceName: instanceName);

        private static ScanCustomDef UnitsAllDef()
            => ScannerTestKit.CustomDef("custom:1", "Custom 1", new[] { ("units_my", ScanTaxonomy.All, "My Units") });

        private static ScanCustomDef KeywordDef(string[] keywords, params (string, string, string)[] selectors)
            => ScannerTestKit.CustomDef("custom:1", "Custom 1", selectors, keywords);

        private static SnapCategory Custom(ScanSnapshot snapshot) => ScannerTestKit.FindCategory(snapshot, "custom:1");

        [Fact]
        public void CustomCategorySortsToFront()
        {
            var snapshot = Build(UnitsAllDef(), Entry("units_my", "melee", "Warrior", 0));
            Assert.Equal("custom:1", snapshot.Categories[0].Key);
            Assert.Equal("Custom 1", snapshot.Categories[0].Label.Resolve(Text));
        }

        [Fact]
        public void AllSelectorGathersAcrossNamedSubs()
        {
            var snapshot = Build(UnitsAllDef(), Entry("units_my", "melee", "Warrior", 0), Entry("units_my", "ranged", "Archer", 1));
            Assert.Equal(2, ScannerTestKit.FindSub(Custom(snapshot), "units_my:all").Items.Count);
        }

        [Fact]
        public void NamedSelectorFiltersToItsSub()
        {
            var def = ScannerTestKit.CustomDef("custom:1", "Custom 1", new[] { ("cities", "my", "My Cities") });
            var snapshot = Build(def, Entry("cities", "my", "Rome", 0), Entry("cities", "enemy", "Babylon", 2));
            var custom = Custom(snapshot);
            var sub = ScannerTestKit.FindSub(custom, "cities:my");
            Assert.Single(sub.Items);
            Assert.Equal("Rome", sub.Items[0].Name);
            Assert.Single(custom.Subcategories[0].Items);
        }

        [Fact]
        public void CustomItemsIndependentFromRealCategory()
        {
            var snapshot = Build(UnitsAllDef(), Entry("units_my", "melee", "Warrior", 0));
            var real = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "units_my"), "melee").Items[0];
            var custom = ScannerTestKit.FindSub(Custom(snapshot), "units_my:all").Items[0];
            Assert.NotSame(real, custom); // pruning one view never disturbs the other
        }

        [Fact]
        public void CustomAllSharesInstanceWithinCustomCategory()
        {
            var custom = Custom(Build(UnitsAllDef(), Entry("units_my", "melee", "Warrior", 0)));
            var selectorItem = ScannerTestKit.FindSub(custom, "units_my:all").Items[0];
            var allItem = custom.Subcategories[0].Items[0];
            Assert.NotSame(selectorItem, allItem);
            Assert.Same(selectorItem.Instances[0], allItem.Instances[0]);
        }

        [Fact]
        public void EmptyCustomCategoryHasNoItems()
        {
            var custom = Custom(Build(ScannerTestKit.CustomDef("custom:1", "Custom 1"), Entry("units_my", "melee", "Warrior", 0)));
            Assert.NotNull(custom); // still present
            Assert.Empty(custom.Subcategories[0].Items);
        }

        // ===== Keyword subcategories =====

        [Fact]
        public void KeywordMatchesItemNameAndExcludesOthers()
        {
            var snapshot = Build(KeywordDef(new[] { "warrior" }), Entry("units_my", "melee", "Warrior", 0), Entry("units_my", "melee", "Archer", 1));
            var sub = ScannerTestKit.FindSub(Custom(snapshot), "kw:warrior");
            Assert.NotNull(sub);
            Assert.Single(sub.Items);
            Assert.Equal("Warrior", sub.Items[0].Name);
        }

        [Fact]
        public void KeywordMatchesInstanceNameAlias()
        {
            var snapshot = Build(KeywordDef(new[] { "antium" }),
                Entry("cities", "my", "Rome", 0, itemKey: "civ:1", instanceName: "Antium"),
                Entry("cities", "my", "Rome", 1, itemKey: "civ:1", instanceName: "Cumae"));
            var sub = ScannerTestKit.FindSub(Custom(snapshot), "kw:antium");
            Assert.Single(sub.Items);
            Assert.Single(sub.Items[0].Instances); // not its grouped sibling
        }

        [Fact]
        public void KeywordSubLabelIsTheKeywordText()
        {
            var snapshot = Build(KeywordDef(new[] { "warrior" }), Entry("units_my", "melee", "Warrior", 0));
            Assert.Equal("warrior", ScannerTestKit.FindSub(Custom(snapshot), "kw:warrior").Label.Resolve(Text));
        }

        [Fact]
        public void KeywordMatchIsCaseInsensitive()
        {
            var snapshot = Build(KeywordDef(new[] { "WARRIOR" }), Entry("units_my", "melee", "Warrior", 0));
            Assert.Single(ScannerTestKit.FindSub(Custom(snapshot), "kw:WARRIOR").Items);
        }

        [Fact]
        public void KeywordAndSelectorOverlapDedupsInAll()
        {
            var def = KeywordDef(new[] { "warrior" }, ("units_my", ScanTaxonomy.All, "My Units"));
            var custom = Custom(Build(def, Entry("units_my", "melee", "Warrior", 0)));
            var selectorItem = ScannerTestKit.FindSub(custom, "units_my:all").Items[0];
            var keywordItem = ScannerTestKit.FindSub(custom, "kw:warrior").Items[0];
            Assert.NotSame(selectorItem, keywordItem);
            Assert.Same(selectorItem.Instances[0], keywordItem.Instances[0]);
            Assert.Single(custom.Subcategories[0].Items); // listed once in "all"
            Assert.Single(custom.Subcategories[0].Items[0].Instances); // with the one shared instance
        }

        [Fact]
        public void SameNameInTwoSubsDoesNotContaminate()
        {
            var def = ScannerTestKit.CustomDef("custom:1", "Custom 1", new[]
            {
                ("units_my", "melee", "My Melee"),
                ("units_neutral", "melee", "Neutral Melee"),
            });
            var custom = Custom(Build(def, Entry("units_my", "melee", "Warrior", 0), Entry("units_neutral", "melee", "Warrior", 3)));
            var mine = ScannerTestKit.FindSub(custom, "units_my:melee");
            Assert.Single(mine.Items);
            Assert.Single(mine.Items[0].Instances); // only my Warrior
            Assert.Equal(0, mine.Items[0].Instances[0].Position.X);
            Assert.Single(custom.Subcategories[0].Items); // "all" lists the name once
            Assert.Equal(2, custom.Subcategories[0].Items[0].Instances.Count); // with both warriors
        }

        [Fact]
        public void KeywordPruneIsPerSub()
        {
            var def = KeywordDef(new[] { "warrior" }, ("units_my", ScanTaxonomy.All, "My Units"));
            var snapshot = Build(def, Entry("units_my", "melee", "Warrior", 0));
            var custom = snapshot.Categories[0];
            ScanSnap.PruneInstance(snapshot, 0, ScannerTestKit.SubIndex(custom, "kw:warrior"), 0, 0);
            Assert.Empty(ScannerTestKit.FindSub(custom, "kw:warrior").Items);
            Assert.Single(ScannerTestKit.FindSub(custom, "units_my:all").Items); // untouched until its own validation
            Assert.Single(custom.Subcategories[0].Items);
        }

        [Fact]
        public void EachKeywordGetsItsOwnSub()
        {
            var snapshot = Build(KeywordDef(new[] { "warrior", "iron" }),
                Entry("units_my", "melee", "Warrior", 0),
                Entry("resources", "strategic", "Iron", 1));
            var custom = Custom(snapshot);
            Assert.Single(ScannerTestKit.FindSub(custom, "kw:warrior").Items);
            Assert.Single(ScannerTestKit.FindSub(custom, "kw:iron").Items);
            Assert.Equal(2, custom.Subcategories[0].Items.Count);
        }
    }
}
