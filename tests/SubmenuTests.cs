using System;
using System.Collections.Generic;
using ATSAccessibility.UI.Graph;
using Xunit;

namespace ATSAccessibility.Tests
{
    // Groups as submenus: a top level of Total, Food (Meat, Bread with a submenu of its own), Fuel
    // (Coal, Wood) and an empty one.
    public class SubmenuTests
    {
        private readonly GraphState _state = new GraphState();
        private bool _lateOpen; // a group the game fills in as it opens
        private readonly KeyGraph _graph;

        public SubmenuTests()
        {
            _graph = new KeyGraph(() => Build(false), _state) { RenderAll = () => Build(true) };
            _graph.Rerender();
        }

        private static ControlId Id(string key) => ControlId.Structural(key);
        private static NodeVtable Vt(string label) => new NodeVtable { Announcements = new[] { NodeAnnouncement.Static(label) } };

        private GraphRender Build(bool all)
        {
            var b = new GraphBuilder(_state.Expanded) { OpenAll = all };
            b.BeginStop("goods");
            b.AddItem(Id("total"), Vt("total"));
            b.BeginGroup(Id("food"), Vt("food")).AddItem(Id("meat"), Vt("meat"));
            b.BeginGroup(Id("bread"), Vt("bread")).AddItem(Id("flour"), Vt("flour")).EndGroup();
            b.EndGroup();
            b.BeginGroup(Id("fuel"), Vt("fuel")).StartRow().AddItem(Id("coal"), Vt("coal")).AddItem(Id("coal limit"), Vt("coal limit")).EndRow()
                .AddItem(Id("wood"), Vt("wood")).EndGroup();
            b.BeginGroup(Id("empty"), Vt("empty")).EndGroup();
            var late = Vt("late");
            late.OnExpand = () => _lateOpen = true;
            late.OnCollapse = () => _lateOpen = false;
            b.BeginGroup(Id("late"), late, expanded: _lateOpen);
            if (_lateOpen) b.AddItem(Id("first"), Vt("first")).AddItem(Id("last"), Vt("last"));
            b.EndGroup();
            b.BeginStop("other").AddItem(Id("close"), Vt("close"));
            return b.Build();
        }

        private string At => (string)_graph.CurrentNode.Id.StructuralKey;

        private string Walk(Func<MoveResult> step, int count)
        {
            var seen = new List<string>();
            for (int i = 0; i < count; i++) { step(); seen.Add(At); }
            return string.Join(" ", seen);
        }

        [Fact]
        public void TheTopLevelIsItsOwnLinesAndGoesRound()
        {
            Assert.Equal("food fuel empty late", Walk(() => _graph.StepOnLevel(1), 4));
            var round = _graph.StepOnLevel(1);
            Assert.True(round.Wrapped);
            Assert.Equal("total", At);
            Assert.Equal("late empty fuel", Walk(() => _graph.StepOnLevel(-1), 3));
        }

        [Fact]
        public void AStepRunsOnThroughEverySubmenuOfTheLevel()
        {
            _graph.Focus(Id("food"));
            Assert.Equal(KeyGraph.TreeMove.Descended, _graph.EnterSubmenu().Kind);
            Assert.Equal("meat", At);
            Assert.Equal("bread coal wood first last meat", Walk(() => _graph.StepOnLevel(1), 6));
            Assert.Equal("last first wood coal bread", Walk(() => _graph.StepOnLevel(-1), 5));
        }

        [Fact]
        public void WithoutWrappingTheLevelEnds()
        {
            _graph.Wraps = () => false;
            Assert.False(_graph.StepOnLevel(-1).Moved);
            Assert.Equal("food fuel empty late late", Walk(() => _graph.StepOnLevel(1), 5));
        }

        [Fact]
        public void LeftLeadsOutOfTheSubmenuFocusRanOnInto()
        {
            _graph.Focus(Id("food"));
            _graph.EnterSubmenu();
            _graph.StepOnLevel(1);
            _graph.StepOnLevel(1);
            Assert.Equal("coal", At);
            Assert.Equal(KeyGraph.TreeMove.Ascended, _graph.LeaveSubmenu().Kind);
            Assert.Equal("fuel", At);
            Assert.Empty(_state.Expanded);
            Assert.Equal(KeyGraph.TreeMove.Leaf, _graph.LeaveSubmenu().Kind);
        }

        [Fact]
        public void SubmenuJumpsLandOnFirstLines()
        {
            _graph.Focus(Id("food"));
            _graph.EnterSubmenu();
            _graph.StepOnLevel(1);
            Assert.Equal("coal first meat first coal meat", Walk(() => _graph.StepSubmenu(1), 3) + " " + Walk(() => _graph.StepSubmenu(-1), 3));
        }

        [Fact]
        public void HomeAndEndStayInTheSubmenu()
        {
            _graph.Focus(Id("fuel"));
            _graph.EnterSubmenu();
            _graph.MoveToSubmenuEdge(first: false);
            Assert.Equal("wood", At);
            _graph.MoveToSubmenuEdge(first: true);
            Assert.Equal("coal", At);
        }

        [Fact]
        public void AnEmptySubmenuIsNotEntered()
        {
            _graph.Focus(Id("empty"));
            Assert.Equal(KeyGraph.TreeMove.EmptyGroup, _graph.EnterSubmenu().Kind);
            Assert.Equal("empty", At);
        }

        [Fact]
        public void ADeepLineIsFoundAfterTheTopLevelAndOpensItsWay()
        {
            var nodes = _graph.EveryLevel("goods");
            Assert.Equal("total", nodes[0].Id.StructuralKey);
            var flour = nodes[nodes.Count - 1];
            Assert.Equal("flour", flour.Id.StructuralKey);
            Assert.True(_graph.FocusInSubmenu(flour, -1));
            Assert.Equal("flour", At);
            _graph.LeaveSubmenu();
            Assert.Equal("bread", At);
            _graph.LeaveSubmenu();
            Assert.Equal("food", At);
        }
    }
}
