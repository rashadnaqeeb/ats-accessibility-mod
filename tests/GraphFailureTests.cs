using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>Containment: a duplicate id or a throwing label costs one control, never the screen.</summary>
	public class GraphFailureTests {
		private static NodeVtable Vt(string label) => new NodeVtable { Announcements = new[] { NodeAnnouncement.Static(label) } };
		private static ControlId Id(string key) => ControlId.Structural(key);

		// Run with the error hook capturing every report; the previous hook is restored after.
		private static List<string> CaptureErrors(Action body) {
			var reports = new List<string>();
			var prev = GraphErrors.OnError;
			GraphErrors.OnError = reports.Add;
			try {
				body();
			} finally {
				GraphErrors.OnError = prev;
			}
			return reports;
		}

		[Fact]
		public void DuplicateIdsAreNumberedInDeclarationOrder() {
			GraphRender render = null;
			var reports = CaptureErrors(() => {
				render = new GraphBuilder()
					.AddItem(Id("a"), Vt("First"))
					.AddItem(Id("a"), Vt("Second"))
					.AddItem(Id("a"), Vt("Third"))
					.AddItem(Id("b"), Vt("Other"))
					.Build();
			});

			Assert.Equal(4, render.Order.Count);
			Assert.Equal(Id("a"), render.Order[0].Id);
			Assert.Equal(Id("a").WithOrdinal(2), render.Order[1].Id);
			Assert.Equal(Id("a").WithOrdinal(3), render.Order[2].Id);
			Assert.Equal("a#2", render.Order[1].Id.StructuralKey.ToString());
			// The numbered nodes are wired like any other.
			Assert.Equal(Id("a").WithOrdinal(2), render.Nodes[Id("a")].Transitions[GraphDir.Down].Destination);
			Assert.Equal(Id("b"), render.Nodes[Id("a").WithOrdinal(3)].Transitions[GraphDir.Down].Destination);
			// One report per colliding id per build, however many times it repeats.
			Assert.Single(reports);
			Assert.Contains("a", reports[0]);
		}

		[Fact]
		public void DuplicateNumberingIsStableAcrossRebuilds() {
			GraphRender Build() => new GraphBuilder()
				.AddItem(Id("x"), Vt("One"))
				.AddItem(Id("x"), Vt("Two"))
				.Build();

			var state = new GraphState();
			var g = new KeyGraph(Build, state);
			CaptureErrors(() => {
				Assert.True(g.Rerender());
				Assert.True(g.Focus(Id("x").WithOrdinal(2)));
				Assert.True(g.Rerender());
			});
			Assert.Equal(Id("x").WithOrdinal(2), state.CurKey);
		}

		[Fact]
		public void NumberedKeyNeverEqualsADeclaredString() {
			var render = new GraphBuilder()
				.AddItem(Id("a"), Vt("A"))
				.AddItem(Id("a#2"), Vt("Literal"))
				.AddItem(Id("a"), Vt("Duplicate"))
				.Build();
			Assert.Equal(3, render.Nodes.Count);
			Assert.Equal("Literal", GraphAnnouncer.LeafText(render.Nodes[Id("a#2")]));
			Assert.Equal("Duplicate", GraphAnnouncer.LeafText(render.Nodes[Id("a").WithOrdinal(2)]));
		}

		[Fact]
		public void DuplicateGroupHeaderExpandsByItsNumberedId() {
			var expanded = new HashSet<ControlId> { Id("g").WithOrdinal(2) };
			var render = new GraphBuilder(expanded)
				.BeginGroup(Id("g"), Vt("Group one")).AddItem(Id("c1"), Vt("Hidden")).EndGroup()
				.BeginGroup(Id("g"), Vt("Group two")).AddItem(Id("c2"), Vt("Shown")).EndGroup()
				.Build();

			Assert.False(render.Nodes.ContainsKey(Id("c1")));
			Assert.True(render.Nodes.ContainsKey(Id("c2")));
			Assert.True(render.Nodes[Id("g").WithOrdinal(2)].Expanded);
		}

		[Fact]
		public void ThrowingPartIsSkippedAndReported() {
			var node = new GraphNode {
				Id = Id("n"),
				Vtable = new NodeVtable {
					Announcements = new[] {
						NodeAnnouncement.Static("Woodcutters' camp"),
						new NodeAnnouncement(() => throw new InvalidOperationException("gone")),
						NodeAnnouncement.Static("idle"),
					},
				},
			};

			string text = null;
			var reports = CaptureErrors(() => text = GraphAnnouncer.LeafText(node));
			Assert.Equal("Woodcutters' camp, idle", text);
			Assert.Single(reports);
			Assert.Contains("gone", reports[0]);
		}

		[Fact]
		public void ThrowingLabelReadsAsEmpty() {
			var node = new GraphNode {
				Id = Id("n"),
				Vtable = new NodeVtable { Announcements = new[] { new NodeAnnouncement(() => throw new Exception("x")) } },
			};
			CaptureErrors(() => {
				Assert.Null(GraphAnnouncer.FirstPartText(node));
				Assert.Null(GraphAnnouncer.Compose(null, node));
			});
		}

		[Fact]
		public void ThrowingLivePartIsReportedAndTheRestStillSpeaks() {
			string value = "off";
			bool broken = false;
			var node = new GraphNode {
				Id = Id("n"),
				Vtable = new NodeVtable {
					Announcements = new[] {
						new NodeAnnouncement(() => broken ? throw new InvalidOperationException("live part gone") : "ready", live: true),
						new NodeAnnouncement(() => value, live: true),
					},
				},
			};
			var watch = new LiveWatch();
			List<string> spoken = null;
			var reports = CaptureErrors(() => {
				watch.Poll(node, 0f);
				broken = true;
				value = "on";
				spoken = watch.Poll(node, 0.1f);
			});
			Assert.Equal(new[] { "on" }, spoken);
			Assert.Single(reports);
			Assert.Contains("live part gone", reports[0]);
		}

		[Fact]
		public void ThrowingSelectedPartIsReportedNotSelected() {
			var render = new GraphRender();
			var node = new GraphNode {
				Id = Id("n"),
				StopKey = "stop",
				Vtable = new NodeVtable {
					Announcements = new[] {
						new NodeAnnouncement(() => throw new InvalidOperationException("selected part gone"), kind: AnnouncementKinds.Selected),
					},
				},
			};
			render.Order.Add(node);
			GraphNode found = node;
			var reports = CaptureErrors(() => found = KeyGraph.SelectedNodeInStop(render, "stop"));
			Assert.Null(found);
			Assert.Single(reports);
			Assert.Contains("selected part gone", reports[0]);
		}

		[Fact]
		public void NoMatchKeepsTheSearchUntilItIsCleared() {
			var items = new[] { "Wood", "Clay", "Planks" };
			var search = new TypeAheadSearch();
			var spoken = new List<string>();
			var landed = new List<int>();
			search.OnNoMatch = text => spoken.Add(text);

			search.AddChar('q');
			search.Search(items.Length, i => items[i], landed.Add);
			Assert.Equal(new[] { "q" }, spoken);
			// The search stays live with the letter that matched nothing: a further letter joins it
			// and matches nothing either, instead of starting a new search elsewhere.
			Assert.True(search.IsSearchActive);
			Assert.True(search.HasUnmatched);
			search.AddChar('c');
			search.Search(items.Length, i => items[i], landed.Add);
			Assert.Equal(new[] { "q", "qc" }, spoken);
			Assert.Empty(landed);

			// Cleared (after a pause, or Escape), the next letter starts clean.
			search.Clear();
			search.AddChar('c');
			search.Search(items.Length, i => items[i], landed.Add);
			Assert.Equal("c", search.Buffer);
			Assert.Equal(new[] { 1 }, landed);
		}
	}
}
