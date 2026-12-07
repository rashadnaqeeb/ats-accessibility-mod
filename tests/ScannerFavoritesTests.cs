using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from tests/scanner_favorites_test.lua: the player's own categories and their saved
    // form. The keys in the store are the Lua's. Skipped: the settings menu (settingsGroup,
    // openEditor), which the C# core does not have.
    public class ScannerFavoritesTests
    {
        private static readonly ScanTaxonomy Taxonomy = ScannerTestKit.Taxonomy();

        // The Lua test replaced Text.format with an echo of the key and the position.
        private static string DefaultName(int position) => "Custom " + position;

        private static ScanFavorites New(MemoryPrefs prefs) => new ScanFavorites(Taxonomy, prefs, DefaultName);

        private readonly MemoryPrefs _prefs = new MemoryPrefs();
        private readonly ScanFavorites _favorites;

        public ScannerFavoritesTests()
        {
            _favorites = New(_prefs);
        }

        private object Stored(string key) => _prefs.Store.TryGetValue(key, out var value) ? value : null;

        [Fact]
        public void AddAssignsSequentialIdsAndPersists()
        {
            int id1 = _favorites.Add();
            int id2 = _favorites.Add();
            Assert.Equal(1, id1);
            Assert.Equal(2, id2);
            Assert.Equal(3, Stored("ScnCustNextId"));
            Assert.Equal(true, Stored("ScnCustActive:1"));
            Assert.Equal(true, Stored("ScnCustActive:2"));
            Assert.Equal("Custom 1", Stored("ScnCustName:1")); // the default name, by position at creation
            Assert.Equal("Custom 2", Stored("ScnCustName:2"));
        }

        [Fact]
        public void SetAllSupersedesNamedSubs()
        {
            int id = _favorites.Add();
            _favorites.SetAll(id, "units_my", true);
            Assert.True(_favorites.IsAll(id, "units_my"));
            Assert.True(_favorites.IsSub(id, "units_my", "melee")); // reads checked while "all" is on
            Assert.Equal(true, Stored("ScnCustSel:1:units_my:all"));
        }

        [Fact]
        public void UncheckingASubWhileAllOnExpandsToNamedSet()
        {
            int id = _favorites.Add();
            _favorites.SetAll(id, "units_my", true);
            _favorites.SetSub(id, "units_my", "melee", false);
            Assert.False(_favorites.IsAll(id, "units_my"));
            Assert.False(_favorites.IsSub(id, "units_my", "melee"));
            Assert.True(_favorites.IsSub(id, "units_my", "ranged"));
            Assert.Equal(false, Stored("ScnCustSel:1:units_my:all"));
        }

        [Fact]
        public void ClearingLastNamedSubDropsTheCategory()
        {
            int id = _favorites.Add();
            _favorites.SetSub(id, "cities", "my", true);
            _favorites.SetSub(id, "cities", "my", false);
            Assert.False(_favorites.IsSub(id, "cities", "my"));
            Assert.False(_favorites.IsAll(id, "cities"));
            Assert.Empty(_favorites.Defs()[0].Selectors);
        }

        [Fact]
        public void DeleteKeepsSurvivorNameAndSelectors()
        {
            int id1 = _favorites.Add();
            int id2 = _favorites.Add();
            _favorites.SetSub(id2, "cities", "my", true);
            _favorites.Delete(id1);
            var defs = _favorites.Defs();
            Assert.Single(defs);
            Assert.Equal("Custom 2", defs[0].Name); // names do not renumber into the gap
            Assert.Equal("cities", defs[0].Selectors[0].Category);
            Assert.Equal("my", defs[0].Selectors[0].Subcategory);
            Assert.Equal(false, Stored("ScnCustActive:1"));
            Assert.Equal("", Stored("ScnCustName:1"));
        }

        [Fact]
        public void RenamePersistsAndResortsAlphabetically()
        {
            int id1 = _favorites.Add();
            int id2 = _favorites.Add();
            _favorites.Rename(id1, "Zulu raids");
            _favorites.Rename(id2, "aztec sites");
            var defs = _favorites.Defs();
            Assert.Equal("aztec sites", defs[0].Name); // case-blind: "aztec" before "Zulu"
            Assert.Equal("Zulu raids", defs[1].Name);
            Assert.Equal("Zulu raids", Stored("ScnCustName:1"));
            Assert.Equal("aztec sites", Stored("ScnCustName:2"));
        }

        // Not in the Lua suite: the Lua compares the lowercased names byte by byte, so "_" (between
        // "Z" and "a") sorts before every letter. A comparison that folds to upper case would put
        // it after them.
        [Fact]
        public void RenameSortsByTheLowercasedName()
        {
            int id1 = _favorites.Add();
            int id2 = _favorites.Add();
            _favorites.Rename(id1, "Aab");
            _favorites.Rename(id2, "a_b");
            var defs = _favorites.Defs();
            Assert.Equal("a_b", defs[0].Name);
            Assert.Equal("Aab", defs[1].Name);
        }

        [Fact]
        public void RenameRejectsEmpty()
        {
            int id = _favorites.Add();
            Assert.False(_favorites.Rename(id, ""));
            Assert.Equal("Custom 1", _favorites.Defs()[0].Name);
        }

        [Fact]
        public void RenameRejectsWhitespaceOnly()
        {
            int id = _favorites.Add();
            Assert.False(_favorites.Rename(id, "   "));
            Assert.Equal("Custom 1", _favorites.Defs()[0].Name);
        }

        [Fact]
        public void RenameTrimsSurroundingWhitespace()
        {
            int id = _favorites.Add();
            Assert.True(_favorites.Rename(id, "  Hunters  "));
            Assert.Equal("Hunters", _favorites.Defs()[0].Name);
            Assert.Equal("Hunters", Stored("ScnCustName:1"));
        }

        [Fact]
        public void CustomDefsFlattenAllAndNamedSelectors()
        {
            int id = _favorites.Add();
            _favorites.SetAll(id, "units_my", true);
            _favorites.SetSub(id, "cities", "my", true);
            _favorites.SetSub(id, "cities", "enemy", true);
            var selectors = _favorites.Defs()[0].Selectors;
            // Taxonomy order: cities before units_my; named subcategories in their declared order.
            Assert.Equal("cities", selectors[0].Category);
            Assert.Equal("my", selectors[0].Subcategory);
            Assert.Equal("cities", selectors[1].Category);
            Assert.Equal("enemy", selectors[1].Subcategory);
            Assert.Equal("units_my", selectors[2].Category);
            Assert.Equal(ScanTaxonomy.All, selectors[2].Subcategory); // the whole category is one selector
        }

        [Fact]
        public void AddKeywordPersistsAndAppearsInDefs()
        {
            int id = _favorites.Add();
            Assert.Equal(ScanFavorites.KeywordResult.Added, _favorites.AddKeyword(id, "warrior"));
            Assert.Equal(1, Stored("ScnCustKwCount:1"));
            Assert.Equal("warrior", Stored("ScnCustKw:1:1"));
            Assert.Equal("warrior", _favorites.Defs()[0].Keywords[0]);
        }

        [Fact]
        public void AddKeywordTrimsAndRejectsBlank()
        {
            int id = _favorites.Add();
            Assert.Equal(ScanFavorites.KeywordResult.Added, _favorites.AddKeyword(id, "  iron  "));
            Assert.Equal("iron", _favorites.Find(id).Keywords[0]);
            Assert.Equal(ScanFavorites.KeywordResult.Blank, _favorites.AddKeyword(id, "   "));
            Assert.Single(_favorites.Find(id).Keywords);
        }

        [Fact]
        public void AddKeywordRejectsCaseInsensitiveDuplicate()
        {
            int id = _favorites.Add();
            _favorites.AddKeyword(id, "Iron");
            Assert.Equal(ScanFavorites.KeywordResult.Duplicate, _favorites.AddKeyword(id, "iron"));
            Assert.Single(_favorites.Find(id).Keywords);
        }

        [Fact]
        public void RemoveKeywordCompactsAndClearsTrailingSlot()
        {
            int id = _favorites.Add();
            _favorites.AddKeyword(id, "warrior");
            _favorites.AddKeyword(id, "iron");
            Assert.True(_favorites.RemoveKeyword(id, "WARRIOR")); // case-blind
            var keywords = _favorites.Find(id).Keywords;
            Assert.Single(keywords);
            Assert.Equal("iron", keywords[0]);
            Assert.Equal(1, Stored("ScnCustKwCount:1"));
            Assert.Equal("iron", Stored("ScnCustKw:1:1"));
            Assert.Equal("", Stored("ScnCustKw:1:2"));
        }

        [Fact]
        public void RemoveKeywordReportsMiss()
        {
            int id = _favorites.Add();
            _favorites.AddKeyword(id, "iron");
            Assert.False(_favorites.RemoveKeyword(id, "gold"));
        }

        [Fact]
        public void DeleteClearsKeywordPrefs()
        {
            int id = _favorites.Add();
            _favorites.AddKeyword(id, "warrior");
            _favorites.Delete(id);
            Assert.Equal(0, Stored("ScnCustKwCount:1"));
            Assert.Equal("", Stored("ScnCustKw:1:1"));
        }

        // The two hydrate tests seed the store as a previous session left it and read it through a
        // fresh ScanFavorites (the Lua cleared its shared table to the same end).

        [Fact]
        public void HydrateRestoresKeywords()
        {
            _prefs.SetInt("ScnCustNextId", 2);
            _prefs.SetBool("ScnCustActive:1", true);
            _prefs.SetInt("ScnCustKwCount:1", 2);
            _prefs.SetString("ScnCustKw:1:1", "warrior");
            _prefs.SetString("ScnCustKw:1:2", "iron");
            var keywords = New(_prefs).Find(1).Keywords;
            Assert.Equal(2, keywords.Count);
            Assert.Equal("warrior", keywords[0]);
            Assert.Equal("iron", keywords[1]);
        }

        [Fact]
        public void HydrateReconstructsFromPrefs()
        {
            _prefs.SetInt("ScnCustNextId", 2);
            _prefs.SetBool("ScnCustActive:1", true);
            _prefs.SetBool("ScnCustSel:1:cities:my", true);
            var favorites = New(_prefs);
            Assert.Single(favorites.Defs());
            Assert.True(favorites.IsSub(1, "cities", "my"));
            Assert.False(favorites.IsAll(1, "cities")); // a named selector did not become "all"
        }

        // Not in the Lua suite: what one ScanFavorites writes, a second over the same store reads
        // back whole, in the same order.
        [Fact]
        public void HydrateRoundTripsEverythingWritten()
        {
            int a = _favorites.Add();
            int b = _favorites.Add();
            int gone = _favorites.Add();
            _favorites.Rename(a, "Zulu raids");
            _favorites.Rename(b, "aztec sites");
            _favorites.SetAll(a, "units_enemy", true);
            _favorites.SetSub(a, "cities", "enemy", true);
            _favorites.SetSub(b, "resources", "luxury", true);
            _favorites.AddKeyword(b, "wine");
            _favorites.AddKeyword(b, "silk");
            _favorites.Delete(gone);

            var expected = _favorites.Defs();
            var actual = New(_prefs).Defs();
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.Equal(expected[i].Key, actual[i].Key);
                Assert.Equal(expected[i].Name, actual[i].Name);
                Assert.Equal(expected[i].Keywords, actual[i].Keywords);
                Assert.Equal(expected[i].Selectors.Count, actual[i].Selectors.Count);
                for (int s = 0; s < expected[i].Selectors.Count; s++)
                {
                    Assert.Equal(expected[i].Selectors[s].Category, actual[i].Selectors[s].Category);
                    Assert.Equal(expected[i].Selectors[s].Subcategory, actual[i].Selectors[s].Subcategory);
                }
            }
            Assert.Equal("aztec sites", actual[0].Name);
            Assert.Equal(new[] { "wine", "silk" }, actual[0].Keywords);
            Assert.Equal("Zulu raids", actual[1].Name);
            // The next id is not reused after a delete.
            Assert.Equal(4, New(_prefs).Add());
        }
    }
}
