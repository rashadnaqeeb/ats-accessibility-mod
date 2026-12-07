using System.Collections.Generic;
using ATSAccessibility.Map.Scanner;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Ported from tests/scanner_announcement_test.lua: the spoken shape "name. direction. N of M"
    // and its "here" and "empty" short cuts. Every entry is on the row y = 0, where the square grid
    // and the hex grid read the same.
    public class ScannerAnnouncementTests
    {
        // A grouped city: the civ is the item, the city the instance.
        private static ScanEntry Grouped(ScanRig rig, string civ, string city, int x)
            => rig.Entry("cities", "my", civ, x, 0, key: "test:" + x + ":" + city, itemKey: "civ:" + civ, instanceName: city);

        [Fact]
        public void CycleItemAnnouncesNameDistanceAndCount()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 3, 0),
                rig.Entry("cities", "my", "Athens", 5, 0),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            Assert.Equal("Athens. 5e. 1 of 1", rig.Nav.CycleItem(1));
        }

        [Fact]
        public void InstanceCountReflectsTotalInItem()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 1, 0),
                rig.Entry("cities", "my", "Rome", 2, 0),
                rig.Entry("cities", "my", "Rome", 3, 0),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            Assert.Equal("Rome. 2e. 2 of 3", rig.Nav.CycleInstance(1));
        }

        [Fact]
        public void ZeroDistanceSpeaksHereToken()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 0, 0) };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            Assert.Equal("Rome. here. 1 of 1", rig.Nav.CycleItem(0));
        }

        [Fact]
        public void ItemLandingPrefixesGroupNameOnGroupedItem()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { Grouped(rig, "Rome", "Antium", 3), Grouped(rig, "Rome", "Cumae", 5) };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            // The civ, then its nearest city; both cities are instances of the one item.
            Assert.Equal("Rome. Antium. 3e. 1 of 2", rig.Nav.CycleItem(0));
        }

        [Fact]
        public void InstanceCycleSkipsGroupPrefix()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { Grouped(rig, "Rome", "Antium", 3), Grouped(rig, "Rome", "Cumae", 5) };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            rig.Nav.CycleItem(0);
            string spoken = rig.Nav.CycleInstance(1);
            Assert.Equal("Cumae. 5e. 2 of 2", spoken);
            Assert.DoesNotContain("Rome", spoken);
        }

        [Fact]
        public void UngroupedItemLandingSpeaksNameOnce()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 3, 0) };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            string spoken = rig.Nav.CycleItem(0);
            Assert.Equal("Rome. 3e. 1 of 1", spoken);
            Assert.DoesNotContain("Rome. Rome", spoken);
        }

        [Fact]
        public void EmptyItemFallsThroughToEmptyToken()
        {
            var rig = new ScanRig();
            Assert.Equal("empty", rig.Nav.CycleItem(1));
        }

        [Fact]
        public void DistanceAnnouncementUsesSnapshotOriginNotLiveCursor()
        {
            // With auto-move the cursor sits on each entry; reading from it would say "here" on
            // every step. The distance is read from the snapshot's origin instead.
            var rig = new ScanRig();
            rig.Host.AutoMove = true;
            rig.Entries = new List<ScanEntry>
            {
                rig.Entry("cities", "my", "Rome", 3, 0),
                rig.Entry("cities", "my", "Athens", 5, 0),
            };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            string spoken = rig.Nav.CycleItem(1); // Athens, the cursor moved to (5, 0)
            Assert.NotEmpty(rig.Host.Moves); // auto-move moved the cursor (silently, in C#)
            Assert.Contains("5e", spoken);
            Assert.DoesNotContain("here", spoken);
        }

        [Fact]
        public void DistanceAnnouncementTracksLiveCursorWithAutoMoveOff()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 5, 0) };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            Assert.Contains("5e", rig.Nav.CycleItem(1));
            rig.Host.Cursor = new ScanPos(3, 0); // the player walks two east; no rebuild from there
            string spoken = rig.Nav.CycleItem(1); // wraps back onto Rome
            Assert.Contains("2e", spoken);
            Assert.DoesNotContain("5e", spoken);
        }

        [Fact]
        public void DistanceFromCursorSeparatelyProducesBareDirection()
        {
            var rig = new ScanRig();
            rig.Entries = new List<ScanEntry> { rig.Entry("cities", "my", "Rome", 4, 0) };
            rig.Nav.CycleCategory(0);
            rig.Nav.CycleSubcategory(1);
            Assert.Equal("4e", rig.Nav.DistanceFromCursor()); // no name, no "N of M"
        }

        [Fact]
        public void ReturnToPreJumpSpeaksWhenNoPriorJump()
        {
            var rig = new ScanRig();
            Assert.Equal("no jump to return from", rig.Nav.ReturnToPreJump());
        }
    }
}
