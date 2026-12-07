using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from tests/scanner_snapshot_test.lua: building, sorting and pruning a snapshot.
    // Skipped: test_unresolved_plotindex_logged_and_dropped (a C# entry carries its position, so
    // there is no plot index to fail to resolve).
    public class ScannerSnapshotTests
    {
        private static readonly ScanTaxonomy Taxonomy = ScannerTestKit.Taxonomy();
        private static readonly SquareGeometry Geometry = new SquareGeometry(new ScanDirectionWords(new FakeScanText(), null));

        private static ScanSnapshot Build(params ScanEntry[] entries) => Build(null, entries);

        private static ScanSnapshot Build(List<string> warnings, params ScanEntry[] entries)
            => ScanSnap.Build(Taxonomy, entries, new ScanPos(0, 0), Geometry, null, warnings == null ? null : warnings.Add);

        private static ScanEntry Entry(string category, string sub, string name, int x, int y, string itemKey = null, double sortKey = 0)
            => ScannerTestKit.Entry(category, sub, name, x, y, itemKey: itemKey, sortKey: sortKey);

        private static int CategoryIndex(ScanSnapshot snapshot, string key) => snapshot.Categories.FindIndex(c => c.Key == key);

        [Fact]
        public void BuildProducesAllTaxonomyCategories()
        {
            Assert.Equal(Taxonomy.Categories.Count, Build().Categories.Count); // even when empty
        }

        [Fact]
        public void AllSubAtIndex1EveryCategory()
        {
            foreach (var category in Build().Categories)
                Assert.Equal(ScanTaxonomy.All, category.Subcategories[0].Key);
        }

        [Fact]
        public void ItemsWithinSubSortByNearestInstanceDistance()
        {
            var snapshot = Build(Entry("cities", "my", "Far", 5, 0), Entry("cities", "my", "Close", 0, 0));
            var sub = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "cities"), "my");
            Assert.Equal("Close", sub.Items[0].Name);
            Assert.Equal("Far", sub.Items[1].Name);
        }

        // The Lua broke a distance tie by plot index, which counts along a row and then up the
        // rows; the C# breaks it by position, row first and then column, which is the same order.
        // The Lua's two tied plots shared coordinates (a fake map); here they are (1,0) and (0,1),
        // both one step from the origin.
        [Fact]
        public void InstancesWithinItemSortByDistanceThenPlotindex()
        {
            var snapshot = Build(
                Entry("cities", "my", "Rome", 2, 0), // d=2
                Entry("cities", "my", "Rome", 0, 1), // d=1, the later row
                Entry("cities", "my", "Rome", 1, 0)); // d=1, the earlier row
            var item = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "cities"), "my").Items[0];
            Assert.Equal(3, item.Instances.Count);
            Assert.Equal(new ScanPos(1, 0), item.Instances[0].Position);
            Assert.Equal(new ScanPos(0, 1), item.Instances[1].Position);
            Assert.Equal(new ScanPos(2, 0), item.Instances[2].Position);
        }

        // Not in the Lua suite, which only states it in a comment: the sort key breaks a distance
        // tie before the position does.
        [Fact]
        public void InstancesSortKeyBreaksDistanceTieBeforePosition()
        {
            var snapshot = Build(
                Entry("cities", "my", "Rome", 1, 0, sortKey: 2),
                Entry("cities", "my", "Rome", 0, 1, sortKey: 1));
            var item = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "cities"), "my").Items[0];
            Assert.Equal(new ScanPos(0, 1), item.Instances[0].Position);
            Assert.Equal(new ScanPos(1, 0), item.Instances[1].Position);
        }

        [Fact]
        public void AllSubSharesItemRefWithNamedSub()
        {
            var category = ScannerTestKit.FindCategory(Build(Entry("cities", "my", "Rome", 0, 0)), "cities");
            Assert.Same(ScannerTestKit.FindSub(category, "my").Items[0], category.Subcategories[0].Items[0]);
        }

        [Fact]
        public void PruneInstanceRemovesItemFromBothSubsWhenEmpty()
        {
            var snapshot = Build(Entry("cities", "my", "Rome", 0, 0));
            int c = CategoryIndex(snapshot, "cities");
            var category = snapshot.Categories[c];
            int my = ScannerTestKit.SubIndex(category, "my");
            ScanSnap.PruneInstance(snapshot, -1, my, 0, 0); // a bad category: nothing happens
            Assert.Single(ScannerTestKit.FindSub(category, "my").Items);
            ScanSnap.PruneInstance(snapshot, c, my, 0, 0);
            Assert.Empty(ScannerTestKit.FindSub(category, "my").Items);
            Assert.Empty(category.Subcategories[0].Items); // the shared item left "all" too
        }

        [Fact]
        public void PruneInstanceKeepsItemWhenOtherInstancesRemain()
        {
            var snapshot = Build(Entry("cities", "my", "Rome", 0, 0), Entry("cities", "my", "Rome", 1, 0));
            int c = CategoryIndex(snapshot, "cities");
            var category = snapshot.Categories[c];
            ScanSnap.PruneInstance(snapshot, c, ScannerTestKit.SubIndex(category, "my"), 0, 0);
            Assert.Single(ScannerTestKit.FindSub(category, "my").Items[0].Instances);
            Assert.Single(category.Subcategories[0].Items);
        }

        [Fact]
        public void AllDirectCategoryLandsItemInAllOnce()
        {
            var category = ScannerTestKit.FindCategory(Build(Entry("recommendations", ScanTaxonomy.All, "City site", 0, 0)), "recommendations");
            Assert.NotNull(category);
            var all = category.Subcategories[0];
            Assert.Equal(ScanTaxonomy.All, all.Key);
            Assert.Single(all.Items); // not doubled by the share into "all"
            Assert.Equal("City site", all.Items[0].Name);
            Assert.Single(all.Items[0].Instances);
        }

        [Fact]
        public void AllDirectCategoryPruneRemovesFromAll()
        {
            var snapshot = Build(Entry("recommendations", ScanTaxonomy.All, "City site", 0, 0));
            int c = CategoryIndex(snapshot, "recommendations");
            ScanSnap.PruneInstance(snapshot, c, 0, 0, 0);
            Assert.Empty(snapshot.Categories[c].Subcategories[0].Items);
        }

        [Fact]
        public void ItemkeySeparatesSameNamedEntries()
        {
            var snapshot = Build(
                Entry("cities", "my", "Warrior", 0, 0, itemKey: "unit:5"),
                Entry("cities", "my", "Warrior", 1, 0, itemKey: "unit:6"));
            var sub = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "cities"), "my");
            Assert.Equal(2, sub.Items.Count);
            Assert.Equal("Warrior", sub.Items[0].Name);
            Assert.Equal("Warrior", sub.Items[1].Name);
            Assert.Single(sub.Items[0].Instances);
            Assert.Single(sub.Items[1].Instances);
        }

        [Fact]
        public void NoItemkeyStillGroupsByName()
        {
            var snapshot = Build(Entry("cities", "my", "Rome", 0, 0), Entry("cities", "my", "Rome", 1, 0));
            var sub = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "cities"), "my");
            Assert.Single(sub.Items);
            Assert.Equal(2, sub.Items[0].Instances.Count);
        }

        // ===== Resort categories (yields) =====

        [Fact]
        public void ResortCategoryRanksItemsBySortkeyDescending()
        {
            var snapshot = Build(
                Entry("yields", "production", "3 production", 0, 0, sortKey: 3),
                Entry("yields", "production", "5 production", 5, 0, sortKey: 5));
            var sub = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "yields"), "production");
            Assert.Equal("5 production", sub.Items[0].Name); // despite being further
            Assert.Equal("3 production", sub.Items[1].Name);
        }

        [Fact]
        public void ResortCategoryEqualYieldBreaksTiesByDistance()
        {
            var snapshot = Build(
                Entry("yields", "food", "2 food", 5, 0, sortKey: 2),
                Entry("yields", "food", "2 food, 1 gold", 0, 0, sortKey: 2));
            var sub = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "yields"), "food");
            Assert.Equal("2 food, 1 gold", sub.Items[0].Name);
            Assert.Equal("2 food", sub.Items[1].Name);
        }

        [Fact]
        public void ResortCategoryNamedSubNotSharedIntoAll()
        {
            var category = ScannerTestKit.FindCategory(Build(Entry("yields", "production", "5 production", 0, 0, sortKey: 5)), "yields");
            Assert.Single(ScannerTestKit.FindSub(category, "production").Items);
            Assert.Empty(category.Subcategories[0].Items);
        }

        [Fact]
        public void ResortCategoryAllSubRanksBySortkeyDescending()
        {
            var snapshot = Build(
                Entry("yields", ScanTaxonomy.All, "2 food", 0, 0, sortKey: 2),
                Entry("yields", ScanTaxonomy.All, "3 food, 4 production", 5, 0, sortKey: 7));
            var all = ScannerTestKit.FindCategory(snapshot, "yields").Subcategories[0];
            Assert.Equal(ScanTaxonomy.All, all.Key);
            Assert.Equal("3 food, 4 production", all.Items[0].Name);
            Assert.Equal("2 food", all.Items[1].Name);
        }

        [Fact]
        public void UnknownCategoryLoggedAndDropped()
        {
            var warnings = new List<string>();
            var snapshot = Build(warnings, Entry("not_a_real_cat", "my", "X", 0, 0));
            Assert.Single(warnings);
            foreach (var category in snapshot.Categories)
                Assert.Empty(category.Subcategories[0].Items);
        }
    }
}
