using ATSAccessibility.UI.Tooltips.Renderers;
using System;
using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The HUD's fourth stop: the species living in the settlement. A table with a row for each
	/// species slot the HUD shows. Right goes along the row, each cell saying what it is: resolve
	/// as V reads it, the villagers, free places in the species' own houses, then a cell for each
	/// need with the numbers the species panel draws on its icon (<see cref="SpeciesNeeds"/>).
	/// Then a row of the settlement's totals and a row of the needs two or more species share,
	/// those under the species' own needs. Space on a species reads its details, on a need the
	/// need's.
	///
	/// Under the table is the one thing here the player changes: which species is favoured. Each
	/// line is the favouring button of that species' panel. The button lives inside the panel, so
	/// when the panel is closed Enter opens it first, with the HUD's own button for that, and then
	/// clicks.
	/// </summary>
	internal static class SpeciesStop {
		public const string Key = "species";

		// The rows of the totals and of the shared needs have no game object of their own.
		private static readonly object TotalsRow = new object();
		private static readonly object SharedRow = new object();

		// The cells every species' row has before its needs: resolve, villagers, housing.
		private const int Fixed = 3;

		public static void Build(GraphBuilder b) {
			var hud = HudViews.Get<RacesHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) return;
			bool any = false;
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) { any = true; break; }
			if (!any) return;

			var races = new List<RaceModel>();
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) races.Add(slot.GetRaceModel());
			var shared = SpeciesNeeds.Shared(races);

			// Every cell says what it is, so the columns have no headers: there are as many as the
			// longest row has cells.
			int width = Fixed + shared.Count;
			foreach (RaceModel race in races) width = Math.Max(width, Fixed + SpeciesNeeds.Of(race).Count);
			var sheet = new GraphSheet(b, "settlement:species:");
			sheet.Region(Loc.T("settlement.species.name"), new string[width]);
			foreach (RaceModel race in races) {
				string name = race.Name;
				var cells = new List<NodeVtable> {
					GraphNodes.Text(() => Resolve(name)),
					GraphNodes.Text(() => Villagers(name)),
					GraphNodes.Text(() => SpeciesHousing(race)),
				};
				cells.AddRange(SpeciesNeeds.Cells(race));
				sheet.Row(Species(race), race, cells.ToArray());
			}
			// The totals the HUD shows over the species, and the free places in houses anyone can
			// live in, from the housing tooltip.
			var totals = HudViews.Get<RacesStatsHUD>();
			if (totals != null && GraphBuilderControls.Shown(totals))
				sheet.Row(GraphNodes.Text(() => Loc.T("settlement.species.all")), TotalsRow, new[] {
					null,
					GraphNodes.Text(() => Villagers(null)),
					// Only the houses any species can live in: the species' own are in the rows above.
					GraphNodes.Text(() => Loc.T("settlement.species.housing.basic", new {
						places = Housing(tip => tip.CalculateBasicHousingLeft(onlyFinished: true), tip => tip.CalculateBasicHousingLeft(onlyFinished: false)),
					})),
				});
			// The needs that species share, lined up under the species' own needs.
			if (shared.Count > 0) {
				var cells = new NodeVtable[Fixed + shared.Count];
				for (int i = 0; i < shared.Count; i++) cells[Fixed + i] = SpeciesNeeds.SharedCell(shared[i].Key, shared[i].Value);
				sheet.Row(GraphNodes.Text(() => Loc.T("settlement.species.needs.shared")), SharedRow, cells);
			}
			// The favouring switches are rows of the same sheet, so Down leads into them from any
			// column of the table.
			sheet.Region(Loc.T("settlement.species.favoring"));
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) Favoring(sheet, slot);
			sheet.Finish();
			b.SetRegion(null);
		}

		// A species the HUD shows a slot for: the game switches the slot on when the species is
		// revealed.
		private static bool Present(RacesHUDSlot slot) => GraphBuilderControls.Shown(slot) && slot.GetRaceModel() != null;

		// The row's first cell: the species, and what the row's other cells say in short, so that
		// moving down the first column reads each species whole.
		private static NodeVtable Species(RaceModel race) {
			string name = race.Name;
			var node = GraphNodes.Text(() => race.pluralName.Text);
			node.With(new NodeAnnouncement(() => Loc.T("settlement.species.row", new {
				resolve = GameMB.ResolveService.GetRoundedResolveFor(name),
				population = GameMB.VillagersService.GetRaceAmount(name),
				free = GameMB.VillagersService.GetDefaultProfessionAmount(name),
			})));
			node.With(new NodeAnnouncement(() => {
				int homeless = GameMB.VillagersService.GetHomelessAmount(name);
				return homeless > 0 ? Loc.T("settlement.species.row.homeless", new { homeless }) : null;
			}));
			// Leaving and favoured are the two states the slot marks with a picture. Live: either
			// starting while the player is on the row is spoken.
			node.With(new NodeAnnouncement(() => GameMB.VillagersService.GetRaceAmount(name) > 0 && GameMB.ResolveService.IsRaceLeaving(name)
				? Loc.T("settlement.species.leaving")
				: SpeciesText.WillLeave(name) ? Loc.T("settlement.species.will_leave") : null, live: true));
			node.With(new NodeAnnouncement(() => GameMB.ResolveService.IsFavored(name) ? Loc.T("settlement.species.favored") : null, live: true));
			node.OnDetails = Details.Of(race);
			return node;
		}

		// Resolve as V says it: the resolve that gives reputation, and where resolve is heading.
		private static string Resolve(string name) {
			var resolve = GameMB.ResolveService;
			int current = resolve.GetRoundedResolveFor(name), target = resolve.GetTargetResolveFor(name);
			// The game writes a dash for the threshold while resolve gives no reputation.
			string line = GameMB.EffectsService.IsReputationFromResolveBlocked()
				? Loc.T("settlement.species.cell.resolve.unrewarded", new { resolve = current })
				: Loc.T("settlement.species.cell.resolve", new { resolve = current, threshold = resolve.GetMinResolveForReputation(name) });
			return Spoken.Join(line,
				target > current ? Loc.T("settlement.readout.species.rising", new { target })
					: target < current ? Loc.T("settlement.readout.species.falling", new { target }) : null);
		}

		// The species' villagers, or with no species all of them: how many, how many are free, and
		// how many have no home.
		private static string Villagers(string name) {
			var villagers = GameMB.VillagersService;
			int homeless = name != null ? villagers.GetHomelessAmount(name) : villagers.GetHomelessAmount();
			return Spoken.Join(Loc.T("settlement.species.cell.villagers", new {
					population = name != null ? villagers.GetRaceAmount(name) : villagers.VillagerCount,
					free = name != null ? villagers.GetDefaultProfessionAmount(name) : villagers.GetDefaultProfessionAmount(),
				}),
				homeless > 0 ? Loc.T("settlement.species.row.homeless", new { homeless }) : null);
		}

		// Free places in the species' own houses.
		private static string SpeciesHousing(RaceModel race) {
			var tooltip = MB.TooltipsService.Get<HousingHUDTooltip>();
			if (tooltip == null) return null;
			int ready = tooltip.CalculateRacialHousingLeft(race, onlyFinished: true);
			int building = tooltip.CalculateRacialHousingLeft(race, onlyFinished: false) - ready;
			return building > 0
				? Loc.T("settlement.species.cell.housing.building", new { ready, building })
				: Loc.T("settlement.species.cell.housing", new { ready });
		}

		// Free places as the housing tooltip writes them: those in finished houses, and those in
		// houses still being built.
		private static string Housing(Func<HousingHUDTooltip, int> finished, Func<HousingHUDTooltip, int> all) {
			var tooltip = MB.TooltipsService.Get<HousingHUDTooltip>();
			if (tooltip == null) return null;
			int ready = finished(tooltip);
			int building = all(tooltip) - ready;
			return building > 0 ? Loc.T("settlement.species.housing.building", new { ready, building }) : ready.ToString();
		}

		private static void Favoring(GraphSheet sheet, RacesHUDSlot slot) {
			RaceModel race = slot.GetRaceModel();
			FavoringButton favoring = slot.racePanel != null ? slot.racePanel.favoringButton : null;
			if (favoring == null) return;
			var node = GraphNodes.Toggle(() => race.pluralName.Text,
				() => GameMB.ResolveService.IsFavored(race.Name),
				null,
				// The button's own rule for being usable (its cooldown, a species that cannot be
				// favoured, too few species): it applies it to itself every frame while shown.
				() => favoring.ShouldBeInteractable(),
				announceOnActivate: false);
			node.OnActivate = () => Favor(slot, favoring); // also when disabled, to say "Unavailable"
			node.WithText(() => favoring.GetTooltipHeader(), () => favoring.GetTooltipDesc());
			sheet.Row(node, favoring);
		}

		private static void Favor(RacesHUDSlot slot, FavoringButton favoring) {
			if (!favoring.ShouldBeInteractable()) {
				ControlNodes.Refuse();
				return;
			}
			if (GraphBuilderControls.Shown(favoring.button)) {
				if (!Press.Left(favoring.button)) ControlNodes.Refuse();
				return;
			}
			// The species' panel is closed: open it with the slot's own button, then click. During a
			// tutorial the game takes that click and opens nothing.
			if (!Press.Left(slot.panelButton) || !slot.racePanel.ActiveInHierarchy) {
				ControlNodes.Refuse();
				return;
			}
			HudPress.WhenShown(slot, () => favoring.button);
		}
	}
}
