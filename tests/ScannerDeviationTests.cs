using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Where this scanner departs from the Civ V mod's on purpose.
    public class ScannerDeviationTests
    {
        // The first Ctrl+PageDown on a map says the first category that has anything, not the one
        // after it.
        [Fact]
        public void FirstCategoryCycleForwardLandsOnTheFirstCategory()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 1, 0),
                rig.Entry("resources", "strategic", "Iron", 2, 0),
            };
            string line = rig.Nav.CycleCategory(1);
            Assert.Equal("cities", rig.Nav.Snapshot.Categories[rig.Nav.CategoryIndex].Key);
            Assert.Contains("Rome", line);
            rig.Nav.CycleCategory(1);
            Assert.Equal("resources", rig.Nav.Snapshot.Categories[rig.Nav.CategoryIndex].Key);
        }

        [Fact]
        public void FirstCategoryCycleBackwardLandsOnTheLastCategory()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 1, 0),
                rig.Entry("resources", "strategic", "Iron", 2, 0),
            };
            rig.Nav.CycleCategory(-1);
            Assert.Equal("resources", rig.Nav.Snapshot.Categories[rig.Nav.CategoryIndex].Key);
        }

        // A live name that says more than the item's name is not a group: the item's name is not
        // put in front of it.
        [Fact]
        public void LiveNameLongerThanItemNameIsNotPrefixed()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Small glade", 3, 0) };
            rig.Backend.Formatter = entry => "Small glade, 2 trees deep";
            Assert.Equal("Small glade, 2 trees deep. 3e. 1 of 1", rig.Nav.CycleItem(1));
        }

        // With auto-move, Backspace goes back to where the walk began, not one entry back.
        [Fact]
        public void AutoMoveWalkReturnsToWhereItBegan()
        {
            var rig = new ScanRig();
            rig.Host.AutoMove = true;
            rig.Host.FollowJumps = true;
            rig.Host.Cursor = new ScanPos(0, 0);
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 2, 0),
                rig.Entry("cities", "my", "Athens", 5, 0),
                rig.Entry("cities", "my", "Sparta", 9, 0),
            };
            rig.Nav.CycleItem(1);
            rig.Nav.CycleItem(1);
            rig.Nav.CycleItem(1);
            Assert.Equal(new ScanPos(0, 0), rig.Nav.PreJump);
            rig.Nav.ReturnToPreJump();
            Assert.Equal(new ScanPos(0, 0), rig.Host.Jumps[rig.Host.Jumps.Count - 1]);
        }

        // A new category takes the first default name that is free.
        [Fact]
        public void NewCustomCategoryDoesNotRepeatAName()
        {
            var favorites = new ScanFavorites(ScannerTestKit.Taxonomy(), new MemoryPrefs(), position => "Custom " + position);
            int first = favorites.Add();
            favorites.Add();
            favorites.Delete(first);
            int third = favorites.Add();
            Assert.Equal("Custom 1", favorites.Find(third).Name);
            Assert.Equal(2, favorites.Groups.Count);
            Assert.NotEqual(favorites.Groups[0].Name, favorites.Groups[1].Name);
        }
    }
}
