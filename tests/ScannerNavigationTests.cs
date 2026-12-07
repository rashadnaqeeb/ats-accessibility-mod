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

        // Not in the Lua suite: a category marked AutoMove (targets) moves the cursor on every
        // landing although the setting is off, and reads distances from the snapshot's origin.
        [Fact]
        public void AutoMoveCategoryMovesTheCursorWithTheSettingOff()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 2, 0),
                rig.Entry("targets", "units", "Wolf", 3, 0),
            };
            rig.Nav.CycleCategory(0); // cities
            Assert.Empty(rig.Host.Moves);
            Assert.Equal("Targets. Wolf. 3e. 1 of 1", rig.Nav.CycleCategory(1));
            Assert.Equal(new[] { new ScanPos(3, 0) }, rig.Host.Moves);
            Assert.Equal(new ScanPos(0, 0), rig.Nav.PreJump);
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
            rig.Nav.Refresh();
            // A (0), New (2), B (5): the scanner stays on B, now the third item.
            Assert.Equal(2, rig.Nav.ItemIndex);
            Assert.Equal("B", rig.CurrentItem.Name);
        }

        [Fact]
        public void IdentityLostResetsToSentinel()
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
            rig.Nav.CycleItem(1); // B is gone: the step starts from "before the first" and lands on A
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
            rig.Nav.Refresh();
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
            Assert.Equal("empty", rig.Nav.Refresh());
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
            Assert.Contains("LiveName", rig.Nav.Refresh());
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
            int before = rig.Nav.CategoryIndex;
            rig.Nav.ApplySearch("rom");
            Assert.True(rig.Nav.Snapshot.IsSearch);
            Assert.Equal(before, rig.Nav.PreSearchCategory);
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
            int before = rig.Nav.CategoryIndex;
            Assert.Equal(rig.CategoryIndex("resources"), before);
            rig.Nav.ApplySearch("iron");
            rig.Nav.ApplySearch("iron"); // again, from inside the search
            Assert.Equal(before, rig.Nav.PreSearchCategory);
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
            Assert.Equal("Cities. Iron Hill. 2e. 1 of 1", rig.Nav.CycleSubcategory(1));
            Assert.Equal("cities", rig.CurrentSub.Key);
            Assert.Equal("Resources. Iron. 1e. 1 of 1", rig.Nav.CycleSubcategory(1));
            Assert.Equal("resources", rig.CurrentSub.Key);
            Assert.Equal("All. Iron. 1e. 1 of 1", rig.Nav.CycleSubcategory(1)); // wraps to "all"
            Assert.Equal("Resources. Iron. 1e. 1 of 1", rig.Nav.CycleSubcategory(-1));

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

        // ===== Directional scope =====

        private static ScanRig DirectionRig()
        {
            var rig = new ScanRig();
            rig.Host.DirectionScope = true;
            return rig;
        }

        private static List<ScanEntry> WestAndEast(ScanRig rig) => new List<ScanEntry>
        {
            rig.Entry("cities", "my", "West", -5, 0, key: "stub:west"),
            rig.Entry("cities", "my", "East", 5, 0, key: "stub:east"),
        };

        [Fact]
        public void SetDirectionScopesToInArcEntries()
        {
            var rig = DirectionRig();
            rig.Entries = WestAndEast(rig);
            string spoken = rig.Nav.SetDirection(ScanDirection.West);
            Assert.Equal("scanning w. West. 5w. 1 of 1", spoken);
            Assert.DoesNotContain("East", spoken);
            Assert.Single(rig.CitiesAllItems);
            Assert.Equal("West", rig.CitiesAllItems[0].Name);
        }

        [Fact]
        public void SetDirectionIsInertWhileTheSettingIsOff()
        {
            var rig = DirectionRig();
            rig.Host.DirectionScope = false;
            rig.Entries = WestAndEast(rig);
            Assert.Null(rig.Nav.SetDirection(ScanDirection.West));
            Assert.Null(rig.Nav.Direction);
            rig.Nav.CycleItem(1);
            Assert.Equal(2, rig.CitiesAllItems.Count);
        }

        [Fact]
        public void SwitchingDirectionRescopes()
        {
            var rig = DirectionRig();
            rig.Entries = WestAndEast(rig);
            rig.Nav.SetDirection(ScanDirection.West);
            string spoken = rig.Nav.SetDirection(ScanDirection.East);
            Assert.Contains("East", spoken);
            Assert.Single(rig.CitiesAllItems);
            Assert.Equal("East", rig.CitiesAllItems[0].Name);
            Assert.Equal(ScanDirection.East, rig.Nav.Direction);
        }

        [Fact]
        public void PressingSameDirectionClearsAndRestoresFullList()
        {
            var rig = DirectionRig();
            rig.Entries = WestAndEast(rig);
            rig.Nav.SetDirection(ScanDirection.West);
            Assert.Single(rig.CitiesAllItems);
            Assert.Equal("direction cleared", rig.Nav.SetDirection(ScanDirection.West));
            Assert.Null(rig.Nav.Direction);
            Assert.Equal(2, rig.CitiesAllItems.Count);
        }

        [Fact]
        public void PruneOnNavDropsEntryAndLandsAtFront()
        {
            var rig = DirectionRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Near", -1, 0, key: "stub:near"),
                rig.Entry("cities", "my", "Far", -10, 0, key: "stub:far"),
            };
            rig.Nav.SetDirection(ScanDirection.West);
            Assert.Equal("Near", rig.CitiesAllItems[rig.Nav.ItemIndex].Name);
            // Two west of the origin, Near is east of the cursor and out of the west arc.
            rig.Host.Cursor = new ScanPos(-2, 0);
            string spoken = rig.Nav.CycleItem(1);
            Assert.Single(rig.CitiesAllItems);
            Assert.Equal("Far", rig.CitiesAllItems[0].Name);
            Assert.Equal(0, rig.Nav.ItemIndex);
            Assert.Contains("Far", spoken);
        }

        [Fact]
        public void EndKeepsHeldEntryOutOfArc()
        {
            var rig = DirectionRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Near", -1, 0, key: "stub:near") };
            rig.Nav.SetDirection(ScanDirection.West);
            rig.Host.Cursor = new ScanPos(-2, 0);
            // End only reads: it keeps the held entry although it is now behind the cursor.
            Assert.Equal("1e", rig.Nav.DistanceFromCursor());
            Assert.Single(rig.CitiesAllItems);
        }

        // ===== The flat walk of a custom category =====

        private static ScanCustomDef UnitsDef()
            => ScannerTestKit.CustomDef("custom:1", "Alpha", new[] { ("units_my", ScanTaxonomy.All, "My Units") });

        private static ScanRig CustomFlatRig(params ScanCustomDef[] defs)
        {
            var rig = new ScanRig();
            rig.Host.CustomDefs = new List<ScanCustomDef>(defs);
            return rig;
        }

        private static List<ScanEntry> TwoWarriorsAndArcher(ScanRig rig) => new List<ScanEntry>
        {
            rig.Entry("units_my", "melee", "Warrior", 1, 0, key: "stub:w1"),
            rig.Entry("units_my", "ranged", "Archer", 2, 0, key: "stub:a"),
            rig.Entry("units_my", "melee", "Warrior", 3, 0, key: "stub:w2"),
        };

        [Fact]
        public void CustomFlatEntryPressLandsOnClosestWithoutLabel()
        {
            var rig = CustomFlatRig(UnitsDef());
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("units_my", "ranged", "Archer", 1, 0, key: "stub:archer"),
                rig.Entry("units_my", "melee", "Warrior", 2, 0, key: "stub:warrior"),
            };
            Assert.Equal("Archer. 1e. 1 of 2", rig.Nav.CycleCustomFlat(0, 1));
            Assert.Equal(0, rig.Nav.CategoryIndex); // the custom category comes first
            Assert.Equal(0, rig.Nav.SubcategoryIndex); // on "all"
        }

        [Fact]
        public void CustomFlatStepsInterleaveAcrossItemGrouping()
        {
            // Two Warriors (1 and 3 away) are one item, the Archer (2 away) is between them. The flat
            // walk visits W1, Archer, W2 and counts the walk.
            var rig = CustomFlatRig(UnitsDef());
            rig.Entries = TwoWarriorsAndArcher(rig);
            string spoken = rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(1, rig.CurrentInstance.Position.X);
            Assert.Contains("1 of 3", spoken);
            spoken = rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(2, rig.CurrentInstance.Position.X);
            Assert.Contains("2 of 3", spoken);
            spoken = rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(3, rig.CurrentInstance.Position.X); // the second Warrior, not a wrap to W1
            Assert.Contains("3 of 3", spoken);
            rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(1, rig.CurrentInstance.Position.X); // wraps to the first
            rig.Nav.CycleCustomFlat(0, -1);
            Assert.Equal(3, rig.CurrentInstance.Position.X); // backward wraps to the last
        }

        [Fact]
        public void CustomFlatCursorMoveRestartsAtNearest()
        {
            var rig = CustomFlatRig(UnitsDef());
            rig.Entries = TwoWarriorsAndArcher(rig);
            rig.Nav.CycleCustomFlat(0, 1); // W1
            rig.Nav.CycleCustomFlat(0, 1); // Archer
            rig.Host.Cursor = new ScanPos(3, 0);
            string spoken = rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(3, rig.CurrentInstance.Position.X); // the one nearest the moved cursor
            Assert.Contains("1 of 3", spoken); // renumbered from the new origin
        }

        [Fact]
        public void CustomFlatOnCurrentEntryHopsToNextNearest()
        {
            var rig = CustomFlatRig(UnitsDef());
            rig.Entries = TwoWarriorsAndArcher(rig);
            rig.Nav.CycleCustomFlat(0, 1); // W1 at (1,0)
            rig.Host.Cursor = new ScanPos(1, 0); // parked on it
            string spoken = rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(2, rig.CurrentInstance.Position.X); // hops past the parked-on entry
            Assert.Contains("2 of 3", spoken);
        }

        [Fact]
        public void CustomFlatMissingSlotSpeaksNoCustom()
        {
            var rig = CustomFlatRig(UnitsDef());
            rig.Entries = new List<ScanEntry> { rig.Entry("units_my", "melee", "Warrior", 1, 0, key: "stub:w") };
            // The Lua slot 2 (1-based) is slot 1 here; the spoken number stays 2.
            Assert.Equal("no custom category 2", rig.Nav.CycleCustomFlat(1, 1));
        }

        [Fact]
        public void CustomFlatEmptyCategorySpeaksEmpty()
        {
            var rig = CustomFlatRig(ScannerTestKit.CustomDef("custom:1", "Alpha"));
            rig.Entries = new List<ScanEntry> { rig.Entry("units_my", "melee", "Warrior", 1, 0, key: "stub:w") };
            Assert.Equal("empty", rig.Nav.CycleCustomFlat(0, 1));
        }

        [Fact]
        public void CustomFlatFromNamedSubReentersAtAllFront()
        {
            var rig = CustomFlatRig(UnitsDef());
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("units_my", "ranged", "Archer", 1, 0, key: "stub:archer"),
                rig.Entry("units_my", "melee", "Warrior", 2, 0, key: "stub:warrior"),
            };
            rig.Nav.CycleCustomFlat(0, 1);
            rig.Nav.CycleSubcategory(1); // the first named subcategory
            Assert.True(rig.Nav.SubcategoryIndex > 0);
            string spoken = rig.Nav.CycleCustomFlat(0, 1);
            Assert.Equal(0, rig.Nav.SubcategoryIndex); // back on "all"
            Assert.Contains("1 of 2", spoken); // at the front of the walk
        }
    }
}
