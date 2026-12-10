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

        private static ScanEntry Entry(string category, string sub, string name, int x, int y)
            => ScannerTestKit.Entry(category, sub, name, x, y);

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

        [Fact]
        public void AllSubSharesItemRefWithNamedSub()
        {
            var category = ScannerTestKit.FindCategory(Build(Entry("cities", "my", "Rome", 0, 0)), "cities");
            Assert.Same(ScannerTestKit.FindSub(category, "my").Items[0], category.Subcategories[0].Items[0]);
        }

        // A building with two problems: one line in "all" naming both, a line under each problem.
        [Fact]
        public void SubcategoryOnlyEntryStaysOutOfAll()
        {
            var one = Entry("cities", "my", "Rome, Idle", 0, 0);
            one.SubcategoryOnly = true;
            var category = ScannerTestKit.FindCategory(Build(one, Entry("cities", ScanTaxonomy.All, "Rome, Idle, Paused", 0, 0)), "cities");
            Assert.Equal("Rome, Idle", Assert.Single(ScannerTestKit.FindSub(category, "my").Items).Name);
            Assert.Equal("Rome, Idle, Paused", Assert.Single(category.Subcategories[0].Items).Name);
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
        public void SameNameIsOneItem()
        {
            var snapshot = Build(Entry("cities", "my", "Rome", 0, 0), Entry("cities", "my", "Rome", 1, 0));
            var sub = ScannerTestKit.FindSub(ScannerTestKit.FindCategory(snapshot, "cities"), "my");
            Assert.Single(sub.Items);
            Assert.Equal(2, sub.Items[0].Instances.Count);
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
