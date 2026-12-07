using System;
using System.Collections.Generic;
using System.Globalization;
using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.View.HUD;
using Eremite.View.HUD.Orders;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The one-key readouts of the settlement, for the numbers a sighted player sees at a glance
	/// on the HUD: S the settlement (reputation, impatience, hostility), V the species and their
	/// resolve, one species a press, T the season and the time left in it, O the orders tracked
	/// on the HUD. On the bare map they are the plain letters. With Alt they work everywhere in a
	/// settlement, under panels and windows, where letters belong to the type-ahead.
	///
	/// Every number is read from the game when the key is pressed.
	/// </summary>
	internal static class QuickReadouts {
		// A press of V this long after the last one starts again from the first species.
		private const float CycleWindow = 5f;

		private static int _species;         // which species V reads next
		private static float _speciesAt = -1000f; // when V was last pressed

		public static void RegisterInput() {
			Map("settlement.readout.summary", "settlement.bind.readout.summary", Key.S, Summary);
			Map("settlement.readout.species", "settlement.bind.readout.species", Key.V, Species);
			Map("settlement.readout.time", "settlement.bind.readout.time", Key.T, Season);
			Map("settlement.readout.orders", "settlement.bind.readout.orders", Key.O, Orders);
			Anywhere("settlement.readout.summaryAnywhere", "settlement.bind.readout.summaryAnywhere", Key.S, Summary);
			Anywhere("settlement.readout.speciesAnywhere", "settlement.bind.readout.speciesAnywhere", Key.V, Species);
			Anywhere("settlement.readout.timeAnywhere", "settlement.bind.readout.timeAnywhere", Key.T, Season);
			Anywhere("settlement.readout.ordersAnywhere", "settlement.bind.readout.ordersAnywhere", Key.O, Orders);
		}

		private static void Map(string key, string labelKey, Key letter, Func<IEnumerable<string>> read)
			=> SettlementMap.Keys.Register(key, labelKey, () => Say(read)).AddBinding(letter);

		// Global, because the settlement's own keys are off while anything covers the map (the
		// pattern of Alt+Space). It stands down with focus mode off and outside a settlement.
		private static void Anywhere(string key, string labelKey, Key letter, Func<IEnumerable<string>> read)
			=> InputManager.Register(key, labelKey, InputCategory.Global, () => {
				if (FocusMode.Active && SettlementMap.Loaded) Say(read);
			}).AddBinding(letter, alt: true);

		// A readout answers its key, so its first line interrupts. A readout of several lines (one
		// per order) queues the rest behind it.
		private static void Say(Func<IEnumerable<string>> read) {
			if (!SettlementMap.Loaded) return;
			bool first = true;
			foreach (string line in read()) {
				if (string.IsNullOrWhiteSpace(line)) continue;
				Tts.Speak(line, interrupt: first);
				first = false;
			}
		}

		private static IEnumerable<string> One(string line) {
			yield return line;
		}

		// ---- S ----

		private static IEnumerable<string> Summary() => One(SummaryLine());

		private static string SummaryLine() {
			var reputation = GameMB.ReputationService;
			var hostility = GameMB.HostilityService;
			return Loc.T("settlement.readout.summary.text", new {
				reputation = Number(reputation.Reputation.Value),
				reputationMax = reputation.GetReputationToWin(),
				impatience = Number(reputation.ReputationPenalty.Value),
				impatienceMax = reputation.GetReputationPenaltyToLoose(),
				level = hostility.Level.Value,
				points = hostility.Points.Value,
				next = hostility.GetPointsForNextLevel(),
			});
		}

		// The reputation bar's own rounding (its tooltip shows two decimals).
		internal static string Number(float value) => value.RoundTo(2).ToString("0.##", CultureInfo.CurrentCulture);

		// ---- V ----

		private static IEnumerable<string> Species() => One(SpeciesLine());

		private static string SpeciesLine() {
			var present = new List<RaceModel>();
			foreach (RaceModel race in GameMB.RacesService.ReaveledRaces)
				if (GameMB.VillagersService.GetRaceAmount(race.Name) > 0) present.Add(race);
			if (present.Count == 0) return Loc.T("settlement.readout.species.none");

			float now = Time.unscaledTime;
			if (now - _speciesAt > CycleWindow || _species >= present.Count) _species = 0;
			_speciesAt = now;
			RaceModel next = present[_species];
			_species = (_species + 1) % present.Count;

			string name = next.Name;
			var resolve = GameMB.ResolveService;
			int population = GameMB.VillagersService.GetRaceAmount(name);
			// The resolve that starts giving reputation is left out while an effect stops resolve
			// from giving any.
			string line = GameMB.EffectsService.IsReputationFromResolveBlocked()
				? Loc.T("settlement.readout.species.unrewarded", new { species = next.pluralName.Text, population, resolve = resolve.GetRoundedResolveFor(name) })
				: Loc.T("settlement.readout.species.text", new {
					species = next.pluralName.Text,
					population,
					resolve = resolve.GetRoundedResolveFor(name),
					threshold = resolve.GetMinResolveForReputation(name),
				});
			return Spoken.Join(line,
				Loc.T("settlement.readout.species.target", new { target = resolve.GetTargetResolveFor(name) }),
				resolve.IsRaceLeaving(name) ? Loc.T("settlement.species.leaving") : null);
		}

		// ---- T ----

		// The season line, and when an effect holds the season back, the calendar's own words for it.
		private static IEnumerable<string> Season() {
			yield return StatusStop.SeasonLine();
			var calendar = HudViews.Get<CalendarDisplay>();
			if (calendar != null && GameMB.EffectsService.IsSeasonChangeBlocked()) yield return calendar.GetLockTooltipDesc();
		}

		// ---- O ----

		// The orders the HUD tracks, in its own words: each order's name line (with the time left
		// when it can fail) and the lines of its objectives. The ancient seal's orders are listed
		// by the HUD the same way.
		private static IEnumerable<string> Orders() {
			var lines = new List<string>();
			var seal = HudViews.Get<SealsOrdersHUD>();
			if (seal != null && GraphBuilderControls.Shown(seal)) Tracked(seal.slots, lines);
			var orders = HudViews.Get<OrdersHUD>();
			if (orders != null && GraphBuilderControls.Shown(orders)) Tracked(orders.slots, lines);
			if (lines.Count == 0) lines.Add(Loc.T("settlement.readout.orders.none"));
			return lines;
		}

		private static void Tracked(List<OrderHUDSlot> slots, List<string> lines) {
			foreach (OrderHUDSlot slot in slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var objectives = new List<string>();
				foreach (OrderHUDObjectiveSlot objective in slot.objectiveSlots)
					if (GraphBuilderControls.Shown(objective) && !string.IsNullOrWhiteSpace(objective.text.text))
						objectives.Add(OrderObjectiveRenderer.Qualified(objective.text.text, objective.lastLogic, objective.lastState));
				lines.Add(objectives.Count == 0 ? slot.nameText.text
					: Loc.T("settlement.readout.orders.text", new { order = slot.nameText.text, objectives = Spoken.Join(objectives) }));
			}
		}
	}
}
