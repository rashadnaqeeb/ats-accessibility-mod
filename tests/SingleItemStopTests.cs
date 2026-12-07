using ATSAccessibility.UI.Graph;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Repro for the user report: tabbing into a labeled list that holds a SINGLE item skipped the
    // list's context (spoke just the item). The context chain must announce
    // regardless of how many items the stop holds.
    public class SingleItemStopTests
    {
        private static NodeVtable Vt(string label) => new NodeVtable { Announcements = new[] { NodeAnnouncement.Static(label) } };
        private static ControlId Id(string key) => ControlId.Structural(key);

        private static GraphRender TwoStops(int itemsInB)
        {
            var b = new GraphBuilder();
            b.BeginStop("a").AddItem(Id("back"), Vt("Back"));
            b.BeginStop("b").PushContext("Small warehouse", "list");
            for (int i = 0; i < itemsInB; i++)
                b.AddItem(Id("item" + i), Vt("Planks " + i));
            b.PopContext();
            return b.Build();
        }

        [Fact]
        public void TabIntoMultiItemStopSpeaksContext()
        {
            var render = TwoStops(2);
            var from = render.Nodes[Id("back")];
            var land = KeyGraph.StopLanding(render, new GraphState(), "b");
            Assert.Equal(Id("item0"), land.Id);
            Assert.Equal("Small warehouse, list, Planks 0, 1 of 2",
                WithPositions(() => GraphAnnouncer.Compose(from, land)));
        }

        [Fact]
        public void TabIntoSingleItemStopSpeaksContext()
        {
            var render = TwoStops(1);
            var from = render.Nodes[Id("back")];
            var land = KeyGraph.StopLanding(render, new GraphState(), "b");
            Assert.Equal(Id("item0"), land.Id);
            Assert.Equal("Small warehouse, list, Planks 0",
                WithPositions(() => GraphAnnouncer.Compose(from, land)));
        }

        [Fact]
        public void TabBetweenSameNamedContextsSpeaksTheNewContext()
        {
            // Two containers with the SAME display name (two small warehouses), one item each: the
            // label-pathed ctx ids collide, the prefix diff thinks focus never left the first
            // container, and tabbing speaks just the bare item.
            var b = new GraphBuilder();
            b.BeginStop("s1").PushContext("Small warehouse", "list");
            b.AddItem(Id("i1"), Vt("Planks"));
            b.PopContext();
            b.BeginStop("s2").PushContext("Small warehouse", "list");
            b.AddItem(Id("i2"), Vt("Bricks"));
            b.PopContext();
            var render = b.Build();

            var from = render.Nodes[Id("i1")];
            var land = KeyGraph.StopLanding(render, new GraphState(), "s2");
            Assert.Equal(Id("i2"), land.Id);
            Assert.Equal("Small warehouse, list, Bricks",
                WithPositions(() => GraphAnnouncer.Compose(from, land)));
        }

        private static string WithPositions(System.Func<string> compose)
        {
            var prev = GraphAnnouncer.PositionText;
            GraphAnnouncer.PositionText = (i, n) => i + " of " + n;
            try { return compose(); }
            finally { GraphAnnouncer.PositionText = prev; }
        }
    }
}
