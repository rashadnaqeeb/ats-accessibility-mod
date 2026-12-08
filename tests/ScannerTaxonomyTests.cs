using System;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from tests/scanner_taxonomy_test.lua, as far as it tests the C# ScanTaxonomy and
    // ScanNav.AddBackend rather than Civ V's own category list. The checks of that list's contents
    // (test_unit_categories_share_role_subs, test_cities_subs, test_resources_subs_in_usage_order,
    // test_improvement_categories_share_the_owner_subs, test_special_subs, test_terrain_subs,
    // test_yields_subs_in_yield_order, test_recommendations_has_no_named_subs,
    // test_waypoints_has_no_named_subs, test_all_category_labels_resolve_to_text_keys) are skipped:
    // each map's taxonomy is data the module defines, not the core.
    public class ScannerTaxonomyTests
    {
        [Fact]
        public void CategoryOrderFixed()
        {
            // The categories keep the order they were added in; the test taxonomy is the Lua's.
            var expected = new[]
            {
                "cities", "improvements", "pillaged", "recommendations", "units_my", "units_teammate",
                "units_neutral", "units_enemy", "resources", "worked_tiles", "yields", "special",
                "terrain", "geography", "waypoints", "targets",
            };
            var taxonomy = ScannerTestKit.Taxonomy();
            Assert.Equal(expected, taxonomy.Categories.ConvertAll(c => c.Key));
        }

        [Fact]
        public void CategoriesByKeyMatchesList()
        {
            var taxonomy = ScannerTestKit.Taxonomy();
            foreach (var category in taxonomy.Categories)
                Assert.Same(category, taxonomy.Find(category.Key));
            Assert.Null(taxonomy.Find("not_a_real_cat"));
        }

        [Fact]
        public void AllSubNotListedInTaxonomy()
        {
            // "all" is the snapshot's own first subcategory; a taxonomy that listed it as well would
            // add a second one.
            foreach (var category in ScannerTestKit.Taxonomy().Categories)
                foreach (var sub in category.Subcategories)
                    Assert.NotEqual(ScanTaxonomy.All, sub.Key);
        }

        // The Lua rejected a table missing Scan, ValidateEntry or FormatName; IScanBackend makes those
        // a compile error, so what is left to reject is no backend at all.
        [Fact]
        public void RegisterBackendRejectsBadShape()
        {
            var rig = new ScanRig();
            Assert.Throws<ArgumentNullException>(() => rig.Nav.AddBackend(null));
        }
    }
}
