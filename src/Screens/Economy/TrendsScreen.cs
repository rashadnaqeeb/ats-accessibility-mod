using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.View.Trends;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The trends window: how the stored amount of one good went, and what added to it and took
	/// from it. Tab stops: the goods (with the game's search field), the good's gains and losses
	/// summed by source over three spans, the recent graph, the changes of the period picked on it,
	/// and the history graph.
	///
	/// The game samples storage every ten seconds. Its two graphs are pictures of those samples, so
	/// they are read as lists, newest first, from the points the graphs draw: every sample of the
	/// last five minutes, and one a minute of the last thirty. A line stands for an age, as a place
	/// on the graph does, not for one sample: a pick in the game keeps its place too, and its
	/// changes move on with each new sample. These numbers therefore do not speak up by themselves.
	///
	/// Enter on a recent line is the game's click on that place of the graph, which lists the
	/// changes of those ten seconds. A change made by a building that still stands is a button:
	/// the game shows the building and closes the window.
	/// </summary>
	public sealed class TrendsScreen: PopupScreen<TrendsPopup> {
		private const int SampleSeconds = 10;
		private const int SamplesPerMinute = 6;

		public TrendsScreen() : base(titleKey: "economy.trends.title", close: p => p.hideButton) { }

		public override bool IsPlayerWindow => true;

		public override object InitialFocusStop => "goods";

		protected override void Build(GraphBuilder b, TrendsPopup popup) {
			b.Windows<Eremite.View.HUD.TrendsPopupButton>(popup);
			Goods(b, popup);
			if (!string.IsNullOrEmpty(popup.currentGood)) {
				string good = MB.Settings.GetGood(popup.currentGood).displayName.Text;
				b.BeginStop("changes").PushContext(Loc.T("economy.trends.changes", new { good }), Loc.T("common.role.list"));
				Span(b, popup, 1, "economy.trends.window.ten_seconds");
				Span(b, popup, SamplesPerMinute, "economy.trends.window.minute");
				Span(b, popup, 5 * SamplesPerMinute, "economy.trends.window.five_minutes");
				b.PopContext();
				Recent(b, popup, good);
				Period(b, popup);
				History(b, popup, good);
			}
			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		// ---- the goods ----

		// The search gives the slots other goods, so a line is known by its good.
		private static void Goods(GraphBuilder b, TrendsPopup popup) {
			b.BeginStop("goods").PushContext(Loc.T("economy.trends.goods"), Loc.T("common.role.list"));
			var field = popup.searchBar.inputField;
			b.TextField(field, () => ControlLabels.Of(field) ?? Loc.T("economy.trends.search"));
			if (!string.IsNullOrEmpty(field.text)) b.Button(popup.searchBar.clearButton, () => Loc.T("economy.search.clear"));
			bool any = false;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				any = true;
				var good = MB.Settings.GetGood(slot.good.name);
				var id = ControlId.Structural("economy:trends:good:" + good.Name);
				b.AddItem(id, ControlNodes.Choice(slot.button, () => popup.currentGood == good.Name, () => good.displayName.Text)
					.WithValue(() => GameMB.StorageService.GetAmount(good.Name).ToString(), live: false)
					.WithDetails(Details.Of(good)));
				if (popup.currentGood == good.Name) b.SetStart(id);
			}
			if (!any) b.Line("economy:trends:none", () => Loc.T("economy.trade.none"));
			b.PopContext();
		}

		// ---- gains and losses over a span ----

		// The game lists the changes of one ten-second period at a time; the sums over a longer span
		// are read from the same records. There is nothing to press for them.
		private static void Span(GraphBuilder b, TrendsPopup popup, int samples, string labelKey) {
			string key = "economy:trends:span:" + samples;
			var id = ControlId.Structural(key);
			b.BeginGroup(id, GraphNodes.Group(() => Loc.T(labelKey)).WithValue(() => Net(popup, samples), live: false));
			if (b.IsExpanded(id)) {
				var sources = Sources(popup, samples);
				foreach (var source in sources) {
					var sample = source.Operation;
					string name = source.Name;
					int amount = source.Amount;
					b.AddItem(ControlId.Structural(key + (amount > 0 ? ":gain:" : ":loss:") + name), GraphNodes.Text(() => name)
						.WithValue(() => Signed(amount), live: false)
						.WithDetails(Details.OfText(() => name, () => GameMB.StorageOperationsService.GetDescription(sample))));
				}
				if (sources.Count == 0) b.Line(key + ":none", () => Loc.T("economy.trends.no_changes"));
			}
			b.EndGroup();
		}

		private sealed class Source {
			public string Name;
			public int Amount;
			public StorageOperation Operation;
		}

		// The records of the shown good in the last so many samples.
		private static IEnumerable<StorageOperation> Operations(TrendsPopup popup, int samples) {
			var trends = GameMB.StateService.Trends;
			if (!trends.goodsOperations.TryGetValue(popup.currentGood, out var all)) yield break;
			foreach (var operation in all)
				if (operation.trendTick >= trends.totalTicks - samples) yield return operation;
		}

		// Summed by source name, gains first, the largest first in each. A source that both gives
		// and takes has a line for each, as in the game's own list.
		private static List<Source> Sources(TrendsPopup popup, int samples) {
			var sources = new List<Source>();
			foreach (var operation in Operations(popup, samples)) {
				string name = GameMB.StorageOperationsService.GetDisplayName(operation);
				var source = sources.Find(s => s.Name == name && s.Amount > 0 == operation.amount > 0);
				if (source == null) sources.Add(new Source { Name = name, Amount = operation.amount, Operation = operation });
				else source.Amount += operation.amount;
			}
			sources.Sort((x, y) => x.Amount > 0 != y.Amount > 0 ? (x.Amount > 0 ? -1 : 1) : Math.Abs(y.Amount).CompareTo(Math.Abs(x.Amount)));
			return sources;
		}

		private static string Net(TrendsPopup popup, int samples) {
			int net = 0;
			bool any = false;
			foreach (var operation in Operations(popup, samples)) {
				net += operation.amount;
				any = true;
			}
			return any ? Loc.T("economy.trends.net", new { amount = Signed(net) }) : Loc.T("economy.trends.no_changes");
		}

		// ---- the graphs ----

		private static void Recent(GraphBuilder b, TrendsPopup popup, string good) {
			var graph = popup.recentGraph;
			var all = popup.historyGraph.graph.points;
			int shown = graph.graph.points.Count;
			b.BeginStop("recent").PushContext(Loc.T("economy.trends.recent", new { good }), Loc.T("common.role.list"));
			for (int age = 0; age < shown && Sampled(age); age++) {
				int segment = shown - 1 - age;
				int seconds = age * SampleSeconds;
				var node = ControlNodes.Choice(graph.button, () => graph.hasActivePick && graph.lastPickedSegment == segment, () => Ago(seconds))
					.WithDetails(Details.Of(() => MB.Settings.GetGood(popup.currentGood)));
				Amounts(node, all, age, 1);
				node.OnActivate = () => { if (!Pick(graph, segment)) ControlNodes.Refuse(); };
				var state = node.StateText;
				node.StateText = () => state() == null ? null : Loc.T("economy.trends.picked", new { count = Changes(popup).Count });
				b.AddItem(ControlId.Structural("economy:trends:recent:" + age), node);
			}
			b.PopContext();
		}

		// The graph is one button, and its click takes the place the graph's pointer last saw the
		// mouse at. There is no object per place to press. So the pointer is told the place, as it
		// would work it out from the mouse (the index, and the line the highlight is put on), and the
		// graph's own button is clicked at once, before the pointer looks at the real mouse again.
		private static bool Pick(RecentTrendsGraph graph, int segment) {
			var pointer = graph.graph.pointer;
			pointer.currentIndex = segment;
			float x = segment * (pointer.RectTransform.rect.width / graph.graph.GetGridSize().x);
			pointer.lineVertical.anchoredPosition = new Vector2(x, pointer.lineVertical.anchoredPosition.y);
			return Press.Left(graph.button);
		}

		private static void History(GraphBuilder b, TrendsPopup popup, string good) {
			var points = popup.historyGraph.graph.points;
			b.BeginStop("history").PushContext(Loc.T("economy.trends.history", new { good }), Loc.T("common.role.list"));
			if (Sampled(0)) b.Line("economy:trends:range", () => Range(points));
			for (int age = 0; age < points.Count && Sampled(age); age += SamplesPerMinute) {
				int seconds = age * SampleSeconds;
				b.AddItem(ControlId.Structural("economy:trends:history:" + age), Amounts(GraphNodes.Text(() => Ago(seconds)), points, age, SamplesPerMinute));
			}
			b.PopContext();
		}

		// Early in a settlement the graphs' left part is zeros from before the first sample.
		private static bool Sampled(int age) => age < GameMB.StateService.Trends.totalTicks;

		// The amount so many samples ago, and how it had changed since the line below.
		private static NodeVtable Amounts(NodeVtable node, List<Vector2> points, int age, int step) {
			Func<int, int> at = ago => Mathf.RoundToInt(points[points.Count - 1 - ago].y);
			return node
				.WithValue(() => at(age).ToString(), live: false)
				.WithValue(() => {
					int before = age + step;
					if (before >= points.Count || !Sampled(before)) return null;
					int change = at(age) - at(before);
					return change == 0 ? null : Signed(change);
				}, live: false);
		}

		private static string Range(List<Vector2> points) {
			float min = float.MaxValue, max = float.MinValue;
			for (int age = 0; age < points.Count && Sampled(age); age++) {
				float y = points[points.Count - 1 - age].y;
				min = Mathf.Min(min, y);
				max = Mathf.Max(max, y);
			}
			return Loc.T("economy.trends.range", new { max = Mathf.RoundToInt(max), min = Mathf.RoundToInt(min) });
		}

		private static string Ago(int total) {
			int minutes = total / 60, seconds = total % 60;
			if (total == 0) return Loc.T("economy.trends.latest");
			if (minutes == 0) return Loc.T("economy.trends.ago.seconds", new { seconds });
			if (seconds == 0) return Localization.Plurals.Text("economy.trends.ago.minutes", minutes, new { minutes });
			return Localization.Plurals.Text("economy.trends.ago.both", minutes, new { minutes, seconds });
		}

		private static string Signed(int amount) => MB.RichTextService.GetFormatedCounter(amount);

		// ---- the changes of the picked period ----

		// The game's own list: gains, then losses. It is filled again with every sample, so a line is
		// known by its source.
		private static void Period(GraphBuilder b, TrendsPopup popup) {
			if (!popup.operationsPanel.activeContent.activeInHierarchy) return;
			int age = popup.recentGraph.graph.points.Count - 1 - popup.recentGraph.lastPickedSegment;
			b.BeginStop("period").PushContext(Loc.T("economy.trends.period", new { time = Ago(age * SampleSeconds) }), Loc.T("common.role.list"));
			var changes = Changes(popup);
			// The list is filled again with every sample. Its first line is always there, so focus
			// on a source that is gone stays in this list.
			b.Line("economy:trends:period:count", () => Loc.T("economy.trends.period_count", new { count = Changes(popup).Count })).LandGroup = "economy:trends:period";
			foreach (var slot in changes) {
				string source = SourceKey(slot.operation);
				Func<StorageOperationSlot> live = () => Changes(popup).Find(s => SourceKey(s.operation) == source);
				Func<string> name = () => live()?.displayName.text;
				// Only a change that leads somewhere is a button.
				var node = slot.button.interactable ? GraphNodes.Button(name, () => Show(live())) : GraphNodes.Text(name);
				node.LandGroup = "economy:trends:period";
				b.AddItem(ControlId.Structural("economy:trends:period:" + source), node
					.WithValue(() => live()?.counter.text, live: false)
					.WithDetails(new Action(() => Details.OpenControl(live()))));
			}
			b.PopContext();
		}

		// A building gone since the list was filled: the game answers with its failed sound only.
		private static void Show(StorageOperationSlot slot) {
			bool there = slot != null && GameMB.StorageOperationsService.HasPreview(slot.operation);
			if (slot == null || !Press.Left(slot.button) || !there) ControlNodes.Refuse();
		}

		private static List<StorageOperationSlot> Changes(TrendsPopup popup)
			=> popup.operationsPanel.slots.FindAll(s => GraphBuilderControls.Shown(s) && s.operation != null);

		private static string SourceKey(StorageOperation operation)
			=> operation.type + ":" + operation.ownerModel + ":" + operation.ownerId + (operation.amount > 0 ? ":gain" : ":loss");
	}
}
