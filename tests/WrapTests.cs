using ATSAccessibility.UI.Graph;
using Xunit;

namespace ATSAccessibility.Tests
{
    public class WrapTests
    {
        private static ControlId Id(string key) => ControlId.Structural(key);
        private static NodeVtable Vt(string label, int column = -1) => new NodeVtable { Announcements = new[] { NodeAnnouncement.Static(label) }, Column = column };

        private static KeyGraph On(GraphRender render, string start)
        {
            var graph = new KeyGraph(() => render, new GraphState());
            graph.Focus(Id(start));
            return graph;
        }

        [Fact]
        public void AListGoesRoundWithinItsStop()
        {
            var b = new GraphBuilder();
            b.BeginStop("a").AddItem(Id("other"), Vt("other"));
            b.BeginStop("b").AddItem(Id("1"), Vt("1")).AddItem(Id("2"), Vt("2")).AddItem(Id("3"), Vt("3"));
            var graph = On(b.Build(), "3");
            var move = graph.Wrap(GraphDir.Down);
            Assert.True(move.Moved && move.Wrapped);
            Assert.Equal(Id("1"), move.To.Id);
            Assert.Equal(Id("3"), graph.Wrap(GraphDir.Up).To.Id);
            graph.Focus(Id("other"));
            Assert.False(graph.Wrap(GraphDir.Down).Moved);
        }

        [Fact]
        public void ATableGoesRoundSidewaysOnly()
        {
            var b = new GraphBuilder();
            b.AddNode(Id("name"), Vt("name", 0)).AddNode(Id("amount"), Vt("amount", 1)).AddNode(Id("name 2"), Vt("name 2", 0));
            b.Connect(Id("name"), GraphDir.Right, Id("amount"), "Amount").Connect(Id("amount"), GraphDir.Left, Id("name"));
            b.Connect(Id("name"), GraphDir.Down, Id("name 2")).Connect(Id("name 2"), GraphDir.Up, Id("name"));
            var graph = On(b.Build(), "name 2");
            Assert.False(graph.Wrap(GraphDir.Down).Moved);
            graph.Focus(Id("name"));
            var move = graph.Wrap(GraphDir.Left);
            Assert.Equal(Id("amount"), move.To.Id);
            Assert.Equal("Amount", move.TransitionLabel);
        }
    }
}
