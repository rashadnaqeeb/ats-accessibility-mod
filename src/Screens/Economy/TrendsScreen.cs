using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.View.Trends;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.Screens.Economy {
	/// <summary>
	/// The trends window: how the stored amount of one good went, and what added to it and took
	/// from it. Two Tab stops: the goods, each with its trend (moving onto one picks it), and the
	/// picked good, one list of closed groups:
	///  - a first line: the amount stored, and the highest and lowest of the last thirty minutes;
	///  - the last minute and the last five minutes, each its net change, Right its gains and
	///    losses summed by source;
	///  - every ten seconds: a line per sample of the last five minutes, the amount and its change,
	///    and Right on one what changed in those ten seconds, as the game lists them when that
	///    place of its graph is clicked;
	///  - every minute: a line a minute of the last thirty, the amount and its change. The game
	///    keeps what changed for five minutes only, so these do not open.
	///
	/// The game samples storage every ten seconds; the lines are read from the points its graphs
	/// draw and from its records of the changes. A line stands for an age, as a place on the graph
	/// does, not for one sample, so these numbers do not speak up by themselves.
	///
	/// A change made by a building that still stands is a button: the game shows the building
	/// and closes the window, as its own list does.
	/// </summary>
	public sealed class TrendsScreen: PopupScreen<TrendsPopup> {
		private const int SampleSeconds = 10;
		private const int SamplesPerMinute = 6;

		public TrendsScreen() : base(titleKey: "economy.trends.title", close: p => p.hideButton) { }

		public override object InitialFocusStop => "goods";

		// The goods' lines of the last build, by their ids: moving onto one picks it.
		private readonly Dictionary<ControlId, GoodSlotButton> _goods = new Dictionary<ControlId, GoodSlotButton>();

		public override void OnUpdate() {
			base.OnUpdate();
			var popup = View;
			var id = (Navigation.Active as GraphNavigator)?.FocusedNodeId;
			if (popup == null || id == null || !_goods.TryGetValue(id, out var slot) || slot == null) return;
			// The slot's own click, without its sound: the good shows in the next stop.
			if (slot.GetGood().name != popup.currentGood) popup.OnSlotCliked(slot);
		}

		protected override void Build(GraphBuilder b, TrendsPopup popup) {
			_goods.Clear();
			Goods(b, popup, _goods);
			if (string.IsNullOrEmpty(popup.currentGood)) return;
			var model = MB.Settings.GetGood(popup.currentGood);
			b.BeginStop("good").PushContext(model.displayName.Text, Loc.T("common.role.list"));
			var points = popup.historyGraph.graph.points;
			b.Line("economy:trends:summary", () => Summary(popup, points));
			Span(b, popup, SamplesPerMinute, "economy.trends.window.minute");
			Span(b, popup, 5 * SamplesPerMinute, "economy.trends.window.five_minutes");
			Recent(b, popup);
			History(b, popup);
			b.PopContext();
		}

		// ---- the goods ----

		// The game deals the slots out again, so a line is known by its good.
		private static void Goods(GraphBuilder b, TrendsPopup popup, Dictionary<ControlId, GoodSlotButton> lines) {
			b.BeginStop("goods").PushContext(Loc.T("economy.trends.goods"), Loc.T("common.role.list"));
			bool any = false;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				any = true;
				var good = MB.Settings.GetGood(slot.good.name);
				var id = ControlId.Structural("economy:trends:good:" + good.Name);
				lines[id] = slot;
				// Picked by moving onto it, so it is not said to be selected.
				b.AddItem(id, GraphNodes.Text(() => good.displayName.Text)
					.WithValue(() => GameMB.StorageService.GetAmount(good.Name).ToString(), live: false)
					.With(new NodeAnnouncement(() => Settlement.GoodsStop.TrendOf(good)))
					.WithDetails(Details.Of(good)));
				if (popup.currentGood == good.Name) b.SetStart(id);
			}
			if (!any) b.Line("economy:trends:none", () => Loc.T("economy.trade.none"));
			b.PopContext();
		}

		private static string Summary(TrendsPopup popup, List<Vector2> points) {
			int amount = GameMB.StorageService.GetAmount(popup.currentGood);
			if (!Sampled(0)) return Loc.T("economy.stored", new { amount });
			float min = float.MaxValue, max = float.MinValue;
			for (int age = 0; age < points.Count && Sampled(age); age++) {
				float y = points[points.Count - 1 - age].y;
				min = Mathf.Min(min, y);
				max = Mathf.Max(max, y);
			}
			return Loc.T("economy.trends.summary", new { amount, max = Mathf.RoundToInt(max), min = Mathf.RoundToInt(min) });
		}

		// ---- gains and losses over a span ----

		// Summed by source name over the last so many samples. There is nothing in the game to
		// press for these: they are read from its records.
		private static void Span(GraphBuilder b, TrendsPopup popup, int samples, string labelKey) {
			string key = "economy:trends:span:" + samples;
			var id = ControlId.Structural(key);
			var trends = GameMB.StateService.Trends;
			Func<StorageOperation, bool> within = op => op.trendTick >= trends.totalTicks - samples;
			b.BeginGroup(id, GraphNodes.Group(() => Loc.T(labelKey)).WithValue(() => Net(popup, within), live: false));
			if (b.IsExpanded(id)) Changes(b, key, Sources(popup, within, op => GameMB.StorageOperationsService.GetDisplayName(op)));
			b.EndGroup();
		}

		private sealed class Source {
			public string Key;
			public string Name;
			public int Amount;
			public StorageOperation Operation;
		}

		// The records of the shown good that pass the filter.
		private static IEnumerable<StorageOperation> Operations(TrendsPopup popup, Func<StorageOperation, bool> filter) {
			var trends = GameMB.StateService.Trends;
			if (!trends.goodsOperations.TryGetValue(popup.currentGood, out var all)) yield break;
			foreach (var operation in all)
				if (filter(operation)) yield return operation;
		}

		// Summed by the key, gains and losses apart, gains first, the largest first in each.
		private static List<Source> Sources(TrendsPopup popup, Func<StorageOperation, bool> filter, Func<StorageOperation, string> key) {
			var sources = new List<Source>();
			foreach (var operation in Operations(popup, filter)) {
				string k = key(operation) + (operation.amount > 0 ? ":gain" : ":loss");
				var source = sources.Find(s => s.Key == k);
				if (source == null) sources.Add(new Source { Key = k, Name = GameMB.StorageOperationsService.GetDisplayName(operation), Amount = operation.amount, Operation = operation });
				else source.Amount += operation.amount;
			}
			sources.Sort((x, y) => x.Amount > 0 != y.Amount > 0 ? (x.Amount > 0 ? -1 : 1) : Math.Abs(y.Amount).CompareTo(Math.Abs(x.Amount)));
			return sources;
		}

		// A line per source. One a building still standing made is a button that shows it.
		private static void Changes(GraphBuilder b, string key, List<Source> sources) {
			foreach (var source in sources) {
				var operation = source.Operation;
				string name = source.Name;
				int amount = source.Amount;
				var node = GameMB.StorageOperationsService.HasPreview(operation)
					// Only a building's line is ever refused: the building is gone.
					// StorageOperationSlot.OnClick, in full. The game's own slot cannot be pressed: its
					// list is filled only by a mouse click at a place on the graph.
					? GraphNodes.Button(() => name, () => {
						if (!GameMB.StorageOperationsService.ExecutePreview(operation)) {
							MB.SoundsManager.PlayFailedSound();
							ControlNodes.Refuse(() => Loc.T("economy.trends.gone"));
							return;
						}
						MB.SoundsManager.PlayButtonSound();
						GameMB.GameBlackboardService.TrendsPopupCloseRequested.OnNext(UniRx.Unit.Default);
					})
					: GraphNodes.Text(() => name);
				b.AddItem(ControlId.Structural(key + ":" + source.Key), node
					.WithValue(() => Signed(amount), live: false)
					.WithText(() => name, () => GameMB.StorageOperationsService.GetDescription(operation)));
			}
			if (sources.Count == 0) b.Line(key + ":none", () => Loc.T("economy.trends.no_changes"));
		}

		private static string Net(TrendsPopup popup, Func<StorageOperation, bool> filter) {
			int net = 0;
			bool any = false;
			foreach (var operation in Operations(popup, filter)) {
				net += operation.amount;
				any = true;
			}
			return any ? Loc.T("economy.trends.net", new { amount = Signed(net) }) : Loc.T("economy.trends.no_changes");
		}

		// ---- the graphs ----

		// Every sample of the last five minutes. A line opens to what changed in its ten seconds:
		// the records the game lists when that place of its graph is clicked.
		private static void Recent(GraphBuilder b, TrendsPopup popup) {
			var graph = popup.recentGraph.graph;
			var all = popup.historyGraph.graph.points;
			var id = ControlId.Structural("economy:trends:recent");
			b.BeginGroup(id, GraphNodes.Group(() => Loc.T("economy.trends.every_ten_seconds")));
			if (b.IsExpanded(id)) {
				int shown = graph.points.Count;
				for (int age = 0; age < shown && Sampled(age); age++) {
					int seconds = age * SampleSeconds;
					// The game's own sum: the segment of the graph, then the tick its records carry.
					int segment = shown - 1 - age;
					int tick = GameMB.StateService.Trends.totalTicks - (graph.GetGridSize().x - segment) - 1;
					string key = "economy:trends:recent:" + age;
					var line = ControlId.Structural(key);
					b.BeginGroup(line, Amounts(GraphNodes.Group(() => Ago(seconds)), all, age, 1));
					if (b.IsExpanded(line)) Changes(b, key, Sources(popup, op => op.trendTick == tick, SourceKey));
					b.EndGroup();
				}
			}
			b.EndGroup();
		}

		// A line a minute of the last thirty minutes.
		private static void History(GraphBuilder b, TrendsPopup popup) {
			var points = popup.historyGraph.graph.points;
			var id = ControlId.Structural("economy:trends:history");
			b.BeginGroup(id, GraphNodes.Group(() => Loc.T("economy.trends.every_minute")));
			if (b.IsExpanded(id))
				for (int age = 0; age < points.Count && Sampled(age); age += SamplesPerMinute) {
					int seconds = age * SampleSeconds;
					b.AddItem(ControlId.Structural("economy:trends:history:" + age), Amounts(GraphNodes.Text(() => Ago(seconds)), points, age, SamplesPerMinute));
				}
			b.EndGroup();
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

		private static string Ago(int total) {
			int minutes = total / 60, seconds = total % 60;
			if (total == 0) return Loc.T("economy.trends.latest");
			if (minutes == 0) return Loc.T("economy.trends.ago.seconds", new { seconds });
			if (seconds == 0) return Localization.Plurals.Text("economy.trends.ago.minutes", minutes, new { minutes });
			return Localization.Plurals.Text("economy.trends.ago.both", minutes, new { minutes, seconds });
		}

		private static string Signed(int amount) => MB.RichTextService.GetFormatedCounter(amount);

		// One building's change is its own line, as in the game's list.
		private static string SourceKey(StorageOperation operation)
			=> operation.type + ":" + operation.ownerModel + ":" + operation.ownerId;
	}
}
