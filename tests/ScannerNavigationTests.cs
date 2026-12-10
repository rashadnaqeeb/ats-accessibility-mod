using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from the Civ V mod's tests/scanner_navigation_test.lua. Lua indices are 1-based with 0
    // for "before the first"; here they are 0-based with -1. The cursor starts at (0, 0) and, as in
    // the Lua stub, does not follow a jump. Skipped: test_mapscope_filters_entries_outside_the_scope
    // and test_direction_and_mapscope_both_filter (the C# core has no map scope).
    public class ScannerNavigationTests
    {
        // ===== Wrapping (the wrap sound) =====

        [Fact]
        public void ItemsWrapOnlyWhenGoingRoundTheEnd()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> {
                rig.Entry("cities", "my", "Athens", 1, 0),
                rig.Entry("cities", "my", "Rome", 2, 0),
            };
            rig.Nav.Wrapped = false;
            rig.Nav.CycleItem(1); // from none: the first, no wrap
            Assert.False(rig.Nav.Wrapped);
            rig.Nav.CycleItem(1);
            Assert.False(rig.Nav.Wrapped);
            rig.Nav.CycleItem(1); // past the last: round to the first
            Assert.True(rig.Nav.Wrapped);
            rig.Nav.Wrapped = false;
            rig.Nav.CycleItem(-1); // before the first: round to the last
            Assert.True(rig.Nav.Wrapped);
        }

        // ===== JumpCursorTo (shared cursor-jump primitive) =====

        [Fact]
        public void JumpCursorToSpeaksHereWhenAlreadyAtTarget()
        {
            var rig = new ScanRig();
            rig.Host.Cursor = new ScanPos(5, 5);
            Assert.Equal("here", rig.Nav.JumpCursorTo(new ScanPos(5, 5)));
            Assert.Empty(rig.Host.Jumps); // the host's jump must not run on a no-op press
            // And no Backspace anchor was set by it.
            Assert.Equal("no jump to return from", rig.Nav.ReturnToPreJump());
        }

        [Fact]
        public void JumpCursorToMarksPrejumpAndJumpsWhenTargetDiffers()
        {
            var rig = new ScanRig();
            rig.Host.Cursor = new ScanPos(3, 3);
            Assert.Equal("jumped to 10,10", rig.Nav.JumpCursorTo(new ScanPos(10, 10)));
            Assert.Equal("jumped to 3,3", rig.Nav.ReturnToPreJump());
        }

        [Fact]
        public void JumpCursorToSkipsPrejumpWhenCursorUninit()
        {
            var rig = new ScanRig();
            rig.Host.Cursor = null;
            Assert.Equal("jumped to 7,7", rig.Nav.JumpCursorTo(new ScanPos(7, 7)));
            Assert.Equal("no jump to return from", rig.Nav.ReturnToPreJump());
        }

        // Not in the Lua suite: Home jumps to the entry and Backspace comes back; a second Home on
        // the entry says "here" and keeps the way back.
        [Fact]
        public void JumpToEntryJumpsAndRemembersTheWayBack()
        {
            var rig = new ScanRig();
            rig.Host.FollowJumps = true;
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 4, 0) };
            rig.Nav.CycleItem(1);
            Assert.Equal("jumped to 4,0", rig.Nav.JumpToEntry());
            Assert.Equal(new ScanPos(0, 0), rig.Nav.PreJump);
            Assert.Equal("here", rig.Nav.JumpToEntry());
            Assert.Equal(new ScanPos(0, 0), rig.Nav.PreJump);
            Assert.Equal("jumped to 0,0", rig.Nav.ReturnToPreJump());
            Assert.Null(rig.Nav.PreJump);
        }

        // ===== Item and instance wrap =====

        [Fact]
        public void CycleItemWrapsForwardAndBack()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 0, 0),
                rig.Entry("cities", "my", "B", 1, 0),
                rig.Entry("cities", "my", "C", 2, 0),
            };
            rig.Nav.CycleCategory(0); // build, land on cities
            rig.Nav.CycleSubcategory(1); // "my", on A
            rig.Nav.CycleItem(1); // B
            rig.Nav.CycleItem(1); // C
            rig.Nav.CycleItem(1); // wraps to A
            Assert.Equal(0, rig.Nav.ItemIndex);
            rig.Nav.CycleItem(-1); // previous from the first wraps to the last
            Assert.Equal(2, rig.Nav.ItemIndex);
        }

        [Fact]
        public void CycleInstanceWraps()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 0, 0, key: "stub:rome-a"),
                rig.Entry("cities", "my", "Rome", 1, 0, key: "stub:rome-b"),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            rig.Nav.CycleInstance(1);
            Assert.Equal(1, rig.Nav.InstanceIndex);
            rig.Nav.CycleInstance(1);
            Assert.Equal(0, rig.Nav.InstanceIndex);
        }

        // ===== Rebuilds =====

        [Fact]
        public void CycleCategoryRebuildsSnapshot()
        {
            var rig = new ScanRig();
            rig.Backend.ScanOverride = () => new[] { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Nav.CycleCategory(1);
            int firstScans = rig.Backend.ScanCount;
            rig.Nav.CycleCategory(1);
            Assert.True(rig.Backend.ScanCount > firstScans, "each category cycle must run every backend's Scan again");
        }

        [Fact]
        public void CycleItemRebuildsAndPreservesIdentity()
        {
            // The player is on B. A rebuild re-sorts; the next step must follow B in the new order,
            // not use B's old index.
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 0, 0, key: "stub:A"),
                rig.Entry("cities", "my", "B", 5, 0, key: "stub:B"),
                rig.Entry("cities", "my", "C", 10, 0, key: "stub:C"),
            };
            rig.Nav.CycleCategory(0); // origin (0,0): A 0, B 5, C 10
            rig.Nav.CycleSubcategory(1);
            rig.Nav.CycleItem(1); // B
            Assert.Equal(1, rig.Nav.ItemIndex);
            // B moves onto A's tile. A and B tie at distance 0; A arrived first and stays first.
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 0, 0, key: "stub:A"),
                rig.Entry("cities", "my", "B", 0, 0, key: "stub:B"),
                rig.Entry("cities", "my", "C", 10, 0, key: "stub:C"),
            };
            rig.Nav.CycleItem(1); // next after B is C
            Assert.Equal(2, rig.Nav.ItemIndex);
            Assert.Equal("C", rig.CurrentItem.Name);
        }

        [Fact]
        public void NewEntryAppearingDoesNotMoveCursor()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 0, 0, key: "stub:A"),
                rig.Entry("cities", "my", "B", 5, 0, key: "stub:B"),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            rig.Nav.CycleItem(1); // B
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 0, 0, key: "stub:A"),
                rig.Entry("cities", "my", "B", 5, 0, key: "stub:B"),
                rig.Entry("cities", "my", "New", 2, 0, key: "stub:New"),
            };
            rig.Nav.CycleItem(0);
            // A (0), New (2), B (5): the scanner stays on B, now the third item.
            Assert.Equal(2, rig.Nav.ItemIndex);
            Assert.Equal("B", rig.CurrentItem.Name);
        }

        [Fact]
        public void LastItemGoneWrapsToTheFirst()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 0, 0, key: "stub:A"),
                rig.Entry("cities", "my", "B", 5, 0, key: "stub:B"),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            rig.Nav.CycleItem(1); // B
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "A", 0, 0, key: "stub:A") };
            rig.Nav.CycleItem(1); // B is gone, and nothing follows it: the step wraps to A
            Assert.Equal(0, rig.Nav.ItemIndex);
        }

        [Fact]
        public void RebuildPreservesOriginAcrossIdentityCycles()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 3, 0, key: "stub:A"),
                rig.Entry("cities", "my", "B", 7, 0, key: "stub:B"),
            };
            rig.Nav.CycleCategory(0); // origin = cursor (0,0)
            Assert.Equal(new ScanPos(0, 0), rig.Nav.Snapshot.Origin);
            rig.Host.Cursor = new ScanPos(42, 42);
            rig.Nav.CycleItem(1);
            Assert.Equal(new ScanPos(0, 0), rig.Nav.Snapshot.Origin); // not the live cursor
        }

        [Fact]
        public void ExplicitReorientRefreshesOrigin()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "A", 3, 0, key: "stub:A") };
            rig.Nav.CycleCategory(0);
            rig.Host.Cursor = new ScanPos(9, 9);
            rig.Nav.CycleCategory(1);
            Assert.Equal(new ScanPos(9, 9), rig.Nav.Snapshot.Origin);
        }

        // ===== Validation-driven pruning =====

        [Fact]
        public void ValidateReturningFalsePrunesOnNextNavRead()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 0, 0, key: "stub:rome-0"),
                rig.Entry("cities", "my", "Rome", 1, 0, key: "stub:rome-1"),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            int my = ScannerTestKit.SubIndex(rig.Nav.Snapshot.Categories[0], "my");
            Assert.Equal(2, rig.Nav.Snapshot.Categories[0].Subcategories[my].Items[0].Instances.Count);
            rig.Backend.Validator = (entry, cursor) => entry.Position != new ScanPos(0, 0);
            rig.Nav.CycleItem(0);
            // The invalid current instance is pruned before it is announced.
            Assert.Single(rig.Nav.Snapshot.Categories[0].Subcategories[my].Items[0].Instances);
        }

        [Fact]
        public void ValidateFalseOnAllInstancesWrapsUpToEmpty()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 0, 0, key: "stub:rome-0"),
                rig.Entry("cities", "my", "Rome", 1, 0, key: "stub:rome-1"),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            rig.Backend.Validator = (entry, cursor) => false;
            Assert.Equal("empty", rig.Nav.CycleItem(0));
            int my = ScannerTestKit.SubIndex(rig.Nav.Snapshot.Categories[0], "my");
            Assert.Empty(rig.Nav.Snapshot.Categories[0].Subcategories[my].Items);
        }

        [Fact]
        public void FormatNameDispatchedThroughBackend()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Backend.Formatter = entry => "LiveName";
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            Assert.Contains("LiveName", rig.Nav.CycleItem(0));
        }

        [Fact]
        public void EmptySnapshotSpeaksEmptyToken()
        {
            var rig = new ScanRig();
            Assert.Equal("empty", rig.Nav.CycleItem(1));
        }

        // ===== Skip empty categories and subcategories =====

        [Fact]
        public void InitialBuildSkipsEmptyCategoryOnFirstPlainCycle()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("units_my", "melee", "Warrior", 0, 0) };
            Assert.Contains("Warrior", rig.Nav.CycleItem(1));
            Assert.Equal(rig.CategoryIndex("units_my"), rig.Nav.CategoryIndex);
        }

        [Fact]
        public void InitialBuildStaysWhenStartingCategoryHasItems()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Nav.CycleItem(1);
            Assert.Equal(rig.CategoryIndex("cities"), rig.Nav.CategoryIndex);
        }

        [Fact]
        public void RebuildPreservesEmptyCategoryChoice()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 0, 0) };
            rig.Nav.CycleCategory(1);
            Assert.Equal(rig.CategoryIndex("resources"), rig.Nav.CategoryIndex);
            rig.Entries = new List<ScanEntry>();
            string spoken = rig.Nav.CycleItem(1);
            Assert.Equal(rig.CategoryIndex("resources"), rig.Nav.CategoryIndex); // the chosen category is kept
            Assert.Equal("empty", spoken);
        }

        [Fact]
        public void CycleCategorySkipsEmptyForward()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 0, 0) };
            rig.Nav.CycleCategory(1);
            Assert.Equal(rig.CategoryIndex("resources"), rig.Nav.CategoryIndex);
        }

        [Fact]
        public void CycleCategorySkipsEmptyBackward()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 0, 0) };
            rig.Nav.CycleCategory(-1);
            Assert.Equal(rig.CategoryIndex("resources"), rig.Nav.CategoryIndex);
        }

        [Fact]
        public void CycleCategoryAllEmptySpeaksEmpty()
        {
            var rig = new ScanRig();
            Assert.Equal("empty", rig.Nav.CycleCategory(1));
        }

        [Fact]
        public void CycleSubcategorySkipsEmpty()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "barb", "BarbCamp", 0, 0) };
            rig.Nav.CycleCategory(1); // cities, the only category with anything
            rig.Nav.CycleSubcategory(1); // from "all", past the empty ones, to "barb"
            Assert.Equal("barb", rig.Nav.Snapshot.Categories[0].Subcategories[rig.Nav.SubcategoryIndex].Key);
        }

        [Fact]
        public void CycleSubcategoryAllEmptyInCatSpeaksEmpty()
        {
            var rig = new ScanRig();
            rig.Nav.CycleCategory(0); // builds the snapshot, says "empty", stays on cities
            Assert.Equal("empty", rig.Nav.CycleSubcategory(1));
        }

        // ===== Search entry and exit =====

        [Fact]
        public void ApplySearchBuildsSearchSnapshot()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Nav.CycleCategory(0);
            rig.Nav.ApplySearch("rom");
            Assert.True(rig.Nav.Snapshot.IsSearch);
            Assert.Equal("cities", rig.Nav.PreSearchCategory);
        }

        [Fact]
        public void ApplySearchNoMatchKeepsExistingSnapshot()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Nav.CycleCategory(0);
            var before = rig.Nav.Snapshot;
            Assert.Equal("no match for zzzz", rig.Nav.ApplySearch("zzzz"));
            Assert.Same(before, rig.Nav.Snapshot);
            Assert.False(rig.Nav.Snapshot.IsSearch);
        }

        [Fact]
        public void CycleCategoryExitsSearchSnapshot()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Nav.CycleCategory(0);
            rig.Nav.ApplySearch("rom");
            Assert.True(rig.Nav.Snapshot.IsSearch);
            rig.Nav.CycleCategory(1);
            Assert.False(rig.Nav.Snapshot.IsSearch);
        }

        // The Lua test re-opened the search box (openSearch) while in a search. The C# core has no
        // search box; the same anchor is at stake when a second query is committed from inside a
        // search, so that is what is tested.
        [Fact]
        public void OpenSearchDuringSearchPreservesPreSearchCatidx()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 0, 0) };
            rig.Nav.CycleCategory(0); // cities, empty
            rig.Nav.CycleCategory(1);
            rig.Nav.CycleCategory(1);
            rig.Nav.CycleCategory(1);
            rig.Nav.CycleCategory(1); // resources
            Assert.Equal("resources", rig.CurrentCategory.Key);
            rig.Nav.ApplySearch("iron");
            rig.Nav.ApplySearch("iron"); // again, from inside the search
            Assert.Equal("resources", rig.Nav.PreSearchCategory);
        }

        // New in the C# port: a search result is frozen, so stepping its subcategories steps the
        // result's own subcategories (the categories the matches came from) without rebuilding. The
        // Lua rebuilt here and so silently dropped the search.
        [Fact]
        public void CycleSubcategoryInsideSearchStepsSearchSubsWithoutRebuilding()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("resources", "strategic", "Iron", 1, 0),
                rig.Entry("cities", "my", "Iron Hill", 2, 0),
            };
            rig.Nav.ApplySearch("iron");
            var search = rig.Nav.Snapshot;
            int scans = rig.Backend.ScanCount;

            // The subcategories are "all", then the source categories in taxonomy order.
            Assert.Equal("Cities. Iron Hill. 2 e. 1 of 1", rig.Nav.CycleSubcategory(1));
            Assert.Equal("cities", rig.CurrentSub.Key);
            Assert.Equal("Resources. Iron. 1 e. 1 of 1", rig.Nav.CycleSubcategory(1));
            Assert.Equal("resources", rig.CurrentSub.Key);
            Assert.Equal("All. Iron. 1 e. 1 of 1", rig.Nav.CycleSubcategory(1)); // wraps to "all"
            Assert.Equal("Resources. Iron. 1 e. 1 of 1", rig.Nav.CycleSubcategory(-1));

            Assert.True(rig.Nav.Snapshot.IsSearch);
            Assert.Same(search, rig.Nav.Snapshot);
            Assert.Equal(scans, rig.Backend.ScanCount); // no backend was asked again
        }

        // ===== Category anchoring across a layout shift =====

        private static ScanCustomDef StrategicResourceDef()
            => ScannerTestKit.CustomDef("custom:1", "Custom 1", new[] { ("resources", "strategic", "Strategic") });

        [Fact]
        public void LocateStaysOnRealCategoryWhenCustomAddedMidsession()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 3, 0) };
            rig.Nav.CycleItem(1); // the first build lands on resources
            Assert.Equal("resources", rig.CurrentCategory.Key);
            // A custom category added from the settings mirrors Iron and comes first.
            rig.Host.CustomDefs = new List<ScanCustomDef> { StrategicResourceDef() };
            rig.Nav.CycleItem(1);
            Assert.Equal("custom:1", rig.Nav.Snapshot.Categories[0].Key);
            Assert.Equal("resources", rig.CurrentCategory.Key); // not the custom mirror
        }

        [Fact]
        public void CategoryCycleAnchorsAfterCustomAddedMidsession()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 3, 0) };
            rig.Nav.CycleItem(1);
            rig.Host.CustomDefs = new List<ScanCustomDef> { StrategicResourceDef() };
            // The next category from resources must leave it; a stale index would land on it again.
            rig.Nav.CycleCategory(1);
            Assert.Equal("custom:1", rig.CurrentCategory.Key);
        }

        // Adding a category while a search is up renumbers the rest: leaving the search goes on from
        // the category it began in.
        [Fact]
        public void LeavingASearchAnchorsAfterCustomAddedMidsession()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 1, 0),
                rig.Entry("resources", "strategic", "Iron", 2, 0),
                rig.Entry("special", "ancient_ruins", "Ruins", 3, 0),
            };
            rig.Nav.CycleCategory(1); // cities
            rig.Nav.CycleCategory(1); // resources
            rig.Nav.ApplySearch("rome");
            rig.Host.CustomDefs = new List<ScanCustomDef> { StrategicResourceDef() };
            rig.Nav.CycleCategory(1);
            Assert.Equal("special", rig.CurrentCategory.Key);
        }

        // The same with nothing under the scanner: the chosen category is kept, not its number.
        [Fact]
        public void EmptiedCategoryIsKeptAfterCustomAddedMidsession()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("resources", "strategic", "Iron", 3, 0) };
            rig.Nav.CycleItem(1);
            rig.Entries = new List<ScanEntry>();
            rig.Nav.CycleItem(1);
            rig.Host.CustomDefs = new List<ScanCustomDef> { StrategicResourceDef() };
            rig.Nav.CycleItem(1);
            Assert.Equal("resources", rig.CurrentCategory.Key);
        }

        // ===== The thing the scanner was on is gone =====

        // Four camps, the scanner on the one at 2 (the second), which then goes.
        private static ScanRig OnACampThatGoes()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Camp", 1, 0),
                rig.Entry("cities", "my", "Camp", 2, 0),
                rig.Entry("cities", "my", "Camp", 3, 0),
                rig.Entry("cities", "my", "Camp", 4, 0),
            };
            rig.Nav.CycleItem(1);
            Assert.Equal("Camp. 2 e. 2 of 4", rig.Nav.CycleInstance(1));
            rig.Entries.RemoveAt(1);
            return rig;
        }

        [Fact]
        public void NextInstanceGoesOnFromAThingThatIsGone()
            => Assert.Equal("Camp. 3 e. 2 of 3", OnACampThatGoes().Nav.CycleInstance(1));

        [Fact]
        public void PreviousInstanceGoesOnFromAThingThatIsGone()
            => Assert.Equal("Camp. 1 e. 1 of 3", OnACampThatGoes().Nav.CycleInstance(-1));

        [Fact]
        public void HomeAndEndSayTheThingIsGoneAndKeepItsPlace()
        {
            var rig = OnACampThatGoes();
            Assert.Equal("no longer there", rig.Nav.JumpToEntry());
            Assert.Equal("no longer there", rig.Nav.DistanceFromCursor());
            Assert.Empty(rig.Host.Jumps);
            Assert.Equal("Camp. 3 e. 2 of 3", rig.Nav.CycleInstance(1));
        }

        // A site that was finished: gone from its list, still on the map.
        [Fact]
        public void HomeAndEndStillReachAThingThatLeftTheListButNotTheMap()
        {
            var rig = OnACampThatGoes();
            rig.Backend.StillAtOverride = entry => entry.Position;
            Assert.Equal("jumped to 2,0", rig.Nav.JumpToEntry());
            Assert.Equal("Camp. 3 e. 2 of 3", rig.Nav.CycleInstance(1));
        }

        [Theory]
        [InlineData(1, "C. 3 e. 1 of 1")]
        [InlineData(-1, "A. 1 e. 1 of 1")]
        public void NextItemGoesOnFromAnItemThatIsGone(int direction, string expected)
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "A", 1, 0),
                rig.Entry("cities", "my", "B", 2, 0),
                rig.Entry("cities", "my", "C", 3, 0),
                rig.Entry("cities", "my", "D", 4, 0),
            };
            rig.Nav.CycleItem(1);
            rig.Nav.CycleItem(1); // B
            rig.Entries.RemoveAt(1);
            Assert.Equal("no longer there", rig.Nav.CycleInstance(1)); // B has no instances left
            Assert.Equal(expected, rig.Nav.CycleItem(direction));
        }

        // A site that is finished turns up in another category under the same key. The scanner stays
        // in the category the player chose.
        [Fact]
        public void AThingThatChangedCategoryDoesNotTakeTheScannerAlong()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("improvements", "my", "Farm", 1, 0, key: "building:1"),
                rig.Entry("improvements", "my", "Mine", 2, 0, key: "building:2"),
            };
            rig.Nav.CycleItem(1); // Farm
            rig.Entries[0] = rig.Entry("cities", "my", "Farm", 1, 0, key: "building:1");
            Assert.Equal("Mine. 2 e. 1 of 1", rig.Nav.CycleItem(1));
            Assert.Equal("improvements", rig.CurrentCategory.Key);
        }

        // ===== Things that cover several places =====

        // Two glades. From (0, 0) the long one is nearer; from the far end it is not. Moving the
        // cursor there must not change the order.
        [Fact]
        public void AMovedCursorDoesNotReorderThingsOfSeveralPlaces()
        {
            var rig = new ScanRig();
            ScanEntry Glade(string key, int from, int to)
            {
                var entry = rig.Entry("cities", "my", "Glade", from, 0, key: key);
                entry.NearestTo = p => new ScanPos(System.Math.Max(from, System.Math.Min(to, p.X)), 0);
                return entry;
            }
            rig.Backend.ScanOverride = () => new[] { Glade("short", 5, 5), Glade("long", 2, 20) };
            rig.Nav.CycleItem(1);
            Assert.Equal("long", rig.CurrentInstance.Key);
            Assert.Equal(new ScanPos(2, 0), rig.CurrentInstance.Position);
            rig.Host.Cursor = new ScanPos(20, 0);
            rig.Nav.CycleInstance(1);
            Assert.Equal("short", rig.CurrentInstance.Key);
            Assert.Equal(1, rig.Nav.InstanceIndex);
        }
    }
}
