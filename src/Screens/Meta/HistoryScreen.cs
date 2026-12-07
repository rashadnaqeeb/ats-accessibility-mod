using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.History;
using UnityEngine;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The settlements played (the game's GamesHistoryPopup). A settlement is one line: its name,
	/// won or lost, biome and difficulty. Right opens the rest of its card: the kind of game, time
	/// and years, the citadel's level and upgrades then, species, and as lists of their own the
	/// cornerstones, modifiers, buildings and forest mysteries, each with its page on Space. Then
	/// the player's statistics and the sum of the citadel's upgrades.
	/// </summary>
	public sealed class HistoryScreen: PopupScreen<GamesHistoryPopup> {
		public HistoryScreen() : base(titleKey: "meta.history.title", close: p => p.hideButton) { }

		public override bool IsPlayerWindow => true;

		public override object InitialFocusStop => "games";

		protected override void Build(GraphBuilder b, GamesHistoryPopup popup) {
			b.TopMenu<GamesHistoryPopupButton>(popup);
			b.BeginStop("games");
			bool any = false;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				any = true;
				Game(b, slot);
			}
			if (!any) b.Line("history:none", () => Loc.T("meta.history.none"));

			Panel(b, popup.GetComponentInChildren<GoalsStatsPanel>(false));
			Panel(b, popup.GetComponentInChildren<MetaPerksSummaryPanel>(false));

			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		// The two panels beside the cards, the player's statistics and what the citadel's upgrades
		// add up to: a header, then rows of a label and a value, one line each.
		private static void Panel(GraphBuilder b, Component panel) {
			if (panel == null) return;
			var header = panel.transform.Find("Header");
			b.BeginStop(panel.GetType().Name);
			if (header != null) b.PushContext(Spoken.Texts(header), Loc.T("common.role.list"));
			foreach (Transform row in panel.transform)
				if (row != header) b.Line(row);
			if (header != null) b.PopContext();
		}

		private static void Game(GraphBuilder b, GameHistorySlot slot) {
			var id = ControlNodes.Id(slot);
			b.BeginGroup(id, GraphNodes.Group(() => slot.cityName.text)
				.WithValue(() => Spoken.Join(
					Loc.T(slot.state.hasWon ? "meta.history.won" : "meta.history.lost"),
					slot.GetBiomeTooltipDesc(),
					slot.difficulty.text)));
			if (b.IsExpanded(id)) {
				b.Text(slot.gameType);
				b.Line(slot.gameTime, () => Spoken.Join(slot.years.text, slot.gameTime.text));
				b.Line(slot.level, () => Loc.T("meta.history.level", new { level = slot.level.text, upgrades = slot.upgrades.text }));
				foreach (var race in slot.raceSlots)
					b.Line(race, () => GameData.Amount(race.counter.text,
						race.race.GetDisplayNameFor(int.TryParse(race.counter.text, out int count) ? count : 2))).WithDetails(Details.Of(() => race.race));
				List(b, slot, "meta.history.cornerstones", slot.cornerstones, slot.cornerstonesLimitSlot, s => b.Effect(s));
				List(b, slot, "meta.history.modifiers", slot.modifiers, slot.modifiersLimitSlot, s => b.Effect(s));
				List(b, slot, "meta.history.buildings", slot.buildings, slot.buildingsLimitSlot,
					s => b.Line(s, () => s.model.displayName.Text).WithDetails(Details.Of(() => s.model)));
				List(b, slot, "meta.history.mysteries", slot.seasonalEffects, null,
					s => b.Line(s, () => s.model.DisplayName).WithDetails(Details.Of(() => s.model)));
			}
			b.EndGroup();
		}

		// One of the card's rows of icons, as a group with its count. The game shows a mark after a
		// row that had more than fit.
		private static void List<T>(GraphBuilder b, GameHistorySlot game, string labelKey, List<T> slots, GameObject limit, Action<T> declare)
			where T : Component {
			var shown = slots.Where(GraphBuilderControls.Shown).ToList();
			if (shown.Count == 0) return;
			b.BeginGroup(ControlId.Referenced(game, labelKey + ":" + game.GetInstanceID()),
				GraphNodes.Group(() => Loc.T(labelKey)).WithValue(() => shown.Count.ToString()));
			foreach (var slot in shown) declare(slot);
			if (limit != null && limit.activeSelf) b.Line(limit.transform, () => Loc.T("meta.history.more"));
			b.EndGroup();
		}
	}
}
