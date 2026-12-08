using ATSAccessibility.UI.Graph;
using Xunit;

// Several tests set the announcer's static hooks (PartFilter, PositionText). Run test classes one
// at a time so one class's hook never leaks into another's assertions.
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace ATSAccessibility.Tests {
	/// <summary>The interface rules this mod sets: terse speech by default, Left and Right
	/// adjust only outside tables, and the details slot.</summary>
	public class InterfaceRulesTests {
		private static ControlId Id(string key) => ControlId.Structural(key);

		private static readonly ControlType Button = new ControlType {
			Key = "button",
			Order = new[] { AnnouncementKinds.Label, AnnouncementKinds.Role, AnnouncementKinds.Value, AnnouncementKinds.Enabled, AnnouncementKinds.Position },
			Common = () => new[] { new NodeAnnouncement(() => "button", kind: AnnouncementKinds.Role) },
		};

		private static NodeVtable ButtonVt(string label) => new NodeVtable {
			ControlType = Button,
			Announcements = new[] { new NodeAnnouncement(() => label, kind: AnnouncementKinds.Label) },
		};

		[Fact]
		public void RoleAndPositionSpeakUnlessFilteredOut() {
			var b = new GraphBuilder();
			b.PushContext("Main menu", "list");
			b.AddItem(Id("a"), ButtonVt("Continue"));
			b.AddItem(Id("b"), ButtonVt("New game"));
			b.AddItem(Id("c"), ButtonVt("Quit"));
			b.PopContext();
			var render = b.Build();

			var prevFilter = GraphAnnouncer.PartFilter;
			var prevPos = GraphAnnouncer.PositionText;
			try {
				GraphAnnouncer.PositionText = (i, n) => i + " of " + n;
				// Without a filter everything speaks: the role and the auto position.
				GraphAnnouncer.PartFilter = null;
				Assert.Equal("Main menu, list, New game, button, 2 of 3", GraphAnnouncer.ComposeFull(render.Nodes[Id("b")]));
				// With both switched off in the settings.
				GraphAnnouncer.PartFilter = (type, part) => part.Kind != AnnouncementKinds.Role && part.Kind != AnnouncementKinds.Position;
				Assert.Equal("Main menu, New game", GraphAnnouncer.ComposeFull(render.Nodes[Id("b")]));
			} finally {
				GraphAnnouncer.PartFilter = prevFilter;
				GraphAnnouncer.PositionText = prevPos;
			}
		}

		[Fact]
		public void HintComesAfterTheControlAndOnlyOnEntering() {
			var b = new GraphBuilder();
			b.PushContext("Threats", hint: () => "These will trigger");
			b.AddItem(Id("a"), ButtonVt("Mitosis"));
			b.AddItem(Id("b"), ButtonVt("Decay"));
			b.PopContext();
			var render = b.Build();
			Assert.Equal("Threats, Mitosis, button, These will trigger", GraphAnnouncer.ComposeFull(render.Nodes[Id("a")]));
			Assert.Equal("Decay, button", GraphAnnouncer.Compose(render.Nodes[Id("a")], render.Nodes[Id("b")]));
		}

		private static GraphNode NodeWith(System.Action<int, bool> adjust, int column) => new GraphNode {
			Id = Id("n"),
			Vtable = new NodeVtable {
				Announcements = new[] { NodeAnnouncement.Static("Volume") },
				OnAdjust = adjust,
				Column = column,
			},
		};

		[Fact]
		public void ArrowsAdjustOutsideTables() {
			Assert.True(KeyGraph.ArrowsAdjust(NodeWith((s, l) => { }, -1)));
		}

		[Fact]
		public void ArrowsAdjustWhereverTheNodeIs() {
			// Adjusting has priority over navigation everywhere, which is why screens keep
			// adjustable values out of table rows.
			Assert.True(KeyGraph.ArrowsAdjust(NodeWith((s, l) => { }, 0)));
			Assert.True(KeyGraph.ArrowsAdjust(NodeWith((s, l) => { }, 3)));
		}

		[Fact]
		public void ArrowsDoNotAdjustWithoutAnAdjustSlot() {
			Assert.False(KeyGraph.ArrowsAdjust(NodeWith(null, -1)));
			Assert.False(KeyGraph.ArrowsAdjust(null));
		}

		[Fact]
		public void AdjustPassesSignAndLargeStep() {
			int got = 0;
			bool gotLarge = false;
			var state = new GraphState();
			var g = new KeyGraph(() => {
				var b = new GraphBuilder();
				b.AddNode(Id("cell"), new NodeVtable {
					Announcements = new[] { NodeAnnouncement.Static("Limit, 10") },
					OnAdjust = (sign, large) => { got = sign; gotLarge = large; },
					Column = 2,
				});
				return b.Build();
			}, state);

			Assert.True(KeyGraph.ArrowsAdjust(g.Rerender() ? g.CurrentNode : null));
			Assert.True(g.TryAdjust(-1, true));
			Assert.Equal(-1, got);
			Assert.True(gotLarge);
		}

		[Fact]
		public void DetailsRunsTheDetailsSlot() {
			bool opened = false;
			var state = new GraphState();
			var g = new KeyGraph(() => new GraphBuilder()
				.AddItem(Id("a"), new NodeVtable {
					Announcements = new[] { NodeAnnouncement.Static("Wood") },
					OnDetails = () => opened = true,
				})
				.Build(), state);

			Assert.True(g.Details());
			Assert.True(opened);
		}
	}
}
