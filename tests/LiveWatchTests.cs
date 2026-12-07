using System.Collections.Generic;
using ATSAccessibility.UI.Graph;
using Xunit;

namespace ATSAccessibility.Tests
{
    public class LiveWatchTests
    {
        private sealed class Control
        {
            public bool Enabled = true;
            public string Value = "off";
            public GraphNode Node;
        }

        // A control shaped like the real factories' output: label, live value, live enabled part.
        private static Control Make(string id = "quit")
        {
            var c = new Control();
            c.Node = new GraphNode
            {
                Id = ControlId.Structural(id),
                Vtable = new NodeVtable
                {
                    Announcements = new List<NodeAnnouncement>
                    {
                        new NodeAnnouncement(() => "Quit", kind: AnnouncementKinds.Label),
                        new NodeAnnouncement(() => c.Value, live: true, kind: AnnouncementKinds.Value),
                        new NodeAnnouncement(() => c.Enabled ? null : "disabled", live: true, kind: AnnouncementKinds.Enabled),
                    },
                },
            };
            return c;
        }

        [Fact]
        public void FirstPollIsASilentBaseline()
        {
            var c = Make();
            var watch = new LiveWatch();
            Assert.Null(watch.Poll(c.Node, 0f));
            Assert.Null(watch.Poll(c.Node, 0.1f));
        }

        [Fact]
        public void AChangedLivePartIsSpokenOnce()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            c.Value = "on";
            Assert.Equal(new[] { "on" }, watch.Poll(c.Node, 0.1f));
            Assert.Null(watch.Poll(c.Node, 0.2f));
        }

        [Fact]
        public void GoingDisabledUnderFocusIsSpoken()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            c.Enabled = false;
            Assert.Equal(new[] { "disabled" }, watch.Poll(c.Node, 0.1f));
        }

        [Fact]
        public void GoingDisabledBecauseOfThePressIsSilent()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            watch.Activated(c.Node.Id, 1f);
            c.Enabled = false; // the game greys the button out in its click handler
            Assert.Null(watch.Poll(c.Node, 1.01f));
            Assert.Null(watch.Poll(c.Node, 5f)); // and it is not announced late either
        }

        [Fact]
        public void GoingDisabledAShortWhileAfterThePressIsSilent()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            watch.Activated(c.Node.Id, 1f);
            Assert.Null(watch.Poll(c.Node, 1.1f));
            c.Enabled = false; // after an awaited save
            Assert.Null(watch.Poll(c.Node, 1f + LiveWatch.PressGrace - 0.1f));
        }

        [Fact]
        public void GoingDisabledLongAfterThePressIsSpoken()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            watch.Activated(c.Node.Id, 1f);
            watch.Poll(c.Node, 1.1f);
            c.Enabled = false;
            Assert.Equal(new[] { "disabled" }, watch.Poll(c.Node, 1f + LiveWatch.PressGrace + 1f));
        }

        [Fact]
        public void APressDoesNotSilenceTheValue()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            watch.Activated(c.Node.Id, 1f);
            c.Value = "on"; // a toggle the game settles a moment later
            c.Enabled = false;
            Assert.Equal(new[] { "on" }, watch.Poll(c.Node, 1.2f));
        }

        [Fact]
        public void APressOnAnotherNodeSilencesNothing()
        {
            var pressed = Make("play");
            var other = Make("quit");
            var watch = new LiveWatch();
            watch.Poll(other.Node, 0f);
            watch.Activated(pressed.Node.Id, 1f);
            other.Enabled = false;
            Assert.Equal(new[] { "disabled" }, watch.Poll(other.Node, 1.1f));
        }

        [Fact]
        public void MovingToAnotherNodeBaselinesInSilence()
        {
            var a = Make("a");
            var b = Make("b");
            b.Value = "on";
            var watch = new LiveWatch();
            watch.Poll(a.Node, 0f);
            Assert.Null(watch.Poll(b.Node, 0.1f));
        }

        [Fact]
        public void ANodeThatChangesShapeIsReadAgainAsAWhole()
        {
            // A button under the focus becomes a plain line: fewer parts, same identity.
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            c.Node.Vtable = new NodeVtable
            {
                Announcements = new List<NodeAnnouncement> { new NodeAnnouncement(() => "Quitting", kind: AnnouncementKinds.Label) },
            };
            Assert.Equal(new[] { "Quitting" }, watch.Poll(c.Node, 0.1f));
            Assert.Null(watch.Poll(c.Node, 0.2f));
        }

        [Fact]
        public void AShapeChangeThatAnswersAPressIsNotReadAgain()
        {
            // "Created #3" was spoken for the press; the slot then turns into the new profile.
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            watch.Answered(c.Node.Id, 1f);
            c.Node.Vtable = new NodeVtable
            {
                Announcements = new List<NodeAnnouncement> { new NodeAnnouncement(() => "#3, 07 Dec", kind: AnnouncementKinds.Label) },
            };
            Assert.Null(watch.Poll(c.Node, 1.3f));
        }

        [Fact]
        public void ANodeThatGainsASilentPartSaysNothing()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            var parts = new List<NodeAnnouncement>(c.Node.Vtable.Announcements) { new NodeAnnouncement(() => null, live: true) };
            c.Node.Vtable = new NodeVtable { Announcements = parts };
            Assert.Null(watch.Poll(c.Node, 0.1f));
        }

        [Fact]
        public void RebaselineSwallowsTheChangeJustSpoken()
        {
            var c = Make();
            var watch = new LiveWatch();
            watch.Poll(c.Node, 0f);
            c.Value = "on";
            watch.Rebaseline();
            Assert.Null(watch.Poll(c.Node, 0.1f));
        }
    }
}
