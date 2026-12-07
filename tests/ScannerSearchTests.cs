using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from tests/scanner_search_filter_test.lua: the search result's shape and order.
    public class ScannerSearchTests
    {
        private static readonly ScanTaxonomy Taxonomy = ScannerTestKit.Taxonomy();
        private static readonly SquareGeometry Geometry = new SquareGeometry(new ScanDirectionWords(new FakeScanText(), null));

        private static ScanSnapshot Search(string query, params ScanEntry[] entries)
            => ScanSearch.Build(Taxonomy, entries, query, new ScanPos(0, 0), Geometry);

        private static ScanEntry Entry(string category, string sub, string name, int x, string itemKey = null, string instanceName = null)
            => ScannerTestKit.Entry(category, sub, name, x, 0, itemKey: itemKey, instanceName: instanceName);

        // Every subcategory but "all".
        private static List<SnapSubcategory> NamedSubs(ScanSnapshot snapshot)
            => snapshot.Categories[0].Subcategories.GetRange(1, snapshot.Categories[0].Subcategories.Count - 1);

        [Fact]
        public void EmptyQueryReturnsNil()
        {
            Assert.Null(Search(""));
            Assert.Null(Search("   "));
            Assert.Null(Search(null));
        }

        [Fact]
        public void NoMatchReturnsNil()
        {
            Assert.Null(Search("zzzz", Entry("cities", "my", "Rome", 0))); // no snapshot, not an empty one
        }

        [Fact]
        public void SingleMatchProducesSearchCategory()
        {
            var snapshot = Search("rome", Entry("cities", "my", "Rome", 0));
            Assert.NotNull(snapshot);
            Assert.True(snapshot.IsSearch);
            Assert.Single(snapshot.Categories);
            Assert.Equal(ScanSearch.CategoryKey, snapshot.Categories[0].Key);
        }

        [Fact]
        public void MatchTierOrdersItemsWithinSub()
        {
            var snapshot = Search("iron",
                Entry("cities", "my", "Stone and Iron", 0), // a whole word inside the name
                Entry("cities", "my", "Iron Fist", 0)); // a whole word at the start
            var subs = NamedSubs(snapshot);
            Assert.Single(subs);
            Assert.Equal("Iron Fist", subs[0].Items[0].Name);
            Assert.Equal("Stone and Iron", subs[0].Items[1].Name);
        }

        [Fact]
        public void SubsOrderedByTaxonomyNotMatchOrder()
        {
            var subs = NamedSubs(Search("iron",
                Entry("resources", "strategic", "Iron", 0),
                Entry("cities", "my", "Iron", 0)));
            Assert.Equal("cities", subs[0].Key);
            Assert.Equal("resources", subs[1].Key);
        }

        [Fact]
        public void AllSubFirstAndAggregatesEverything()
        {
            var category = Search("iron",
                Entry("cities", "my", "Iron Fist", 0),
                Entry("resources", "strategic", "Iron", 0)).Categories[0];
            Assert.Equal(ScanTaxonomy.All, category.Subcategories[0].Key);
            int named = 0;
            for (int i = 1; i < category.Subcategories.Count; i++) named += category.Subcategories[i].Items.Count;
            Assert.Equal(named, category.Subcategories[0].Items.Count);
        }

        [Fact]
        public void AllSubSharesItemRefsWithNamedSubs()
        {
            var category = Search("rome", Entry("cities", "my", "Rome", 0)).Categories[0];
            Assert.Same(category.Subcategories[0].Items[0], category.Subcategories[1].Items[0]);
        }

        [Fact]
        public void EntriesWithUnknownCategoryDropped()
        {
            Assert.Null(Search("iron", Entry("not_a_real_cat", "my", "Iron", 0)));
        }

        [Fact]
        public void SameNameSharedAcrossSubsProducesSeparateItems()
        {
            var subs = NamedSubs(Search("iron",
                Entry("cities", "my", "Iron", 0),
                Entry("resources", "strategic", "Iron", 0)));
            Assert.Single(subs[0].Items);
            Assert.Single(subs[1].Items);
        }

        [Fact]
        public void InstanceNameAliasMatchesQuery()
        {
            var snapshot = Search("antium", Entry("cities", "my", "Rome", 0, itemKey: "civ:1", instanceName: "Antium"));
            Assert.NotNull(snapshot);
            Assert.Equal("Rome", NamedSubs(snapshot)[0].Items[0].Name); // keeps the grouping name
        }

        [Fact]
        public void ItemKeyGroupsMatchesIntoOneItem()
        {
            var subs = NamedSubs(Search("rome",
                Entry("cities", "my", "Rome", 0, itemKey: "civ:1", instanceName: "Antium"),
                Entry("cities", "my", "Rome", 1, itemKey: "civ:1", instanceName: "Cumae")));
            Assert.Single(subs[0].Items);
            Assert.Equal(2, subs[0].Items[0].Instances.Count);
        }

        [Fact]
        public void MultipleInstancesOfSameNameCollapseIntoOneItem()
        {
            var subs = NamedSubs(Search("iron",
                Entry("cities", "my", "Iron", 0),
                Entry("cities", "my", "Iron", 1),
                Entry("cities", "my", "Iron", 2)));
            Assert.Single(subs[0].Items);
            Assert.Equal(3, subs[0].Items[0].Instances.Count);
        }
    }
}
