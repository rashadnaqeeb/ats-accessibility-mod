using ATSAccessibility.UI.Tooltips.Renderers;
using System;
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
	/// species slot the HUD shows and the columns of the HUD's own counters and tooltips: resolve,
	/// where resolve is heading, the resolve that gives reputation, population, free workers,
	/// homeless, and free places in the species' own houses. A last row has the settlement's
	/// totals. Space on a species reads its details: needs, resolve effects and the rest.
	///
	/// Under the table is the one thing here the player changes: which species is favoured. Each
	/// line is the favouring button of that species' panel. The button lives inside the panel, so
	/// when the panel is closed Enter opens it first, with the HUD's own button for that, and then
	/// clicks. Under the switches are the needs, in <see cref="SpeciesNeeds"/>.
	/// </summary>
	internal static class SpeciesStop {
		public const string Key = "species";

		// The row of the totals has no game object of its own.
		private static readonly object TotalsRow = new object();

		public static void Build(GraphBuilder b) {
			var hud = HudViews.Get<RacesHUD>();
			if (hud == null || !GraphBuilderControls.Shown(hud)) return;
			bool any = false;
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) { any = true; break; }
			if (!any) return;

			var villagers = GameMB.VillagersService;
			var resolve = GameMB.ResolveService;
			var sheet = new GraphSheet(b, "settlement:species:");
			sheet.Region(Loc.T("settlement.species.name"), new[] {
				Loc.T("settlement.species.col.resolve"),
				Loc.T("settlement.species.col.target"),
				Loc.T("settlement.species.col.threshold"),
				Loc.T("settlement.species.col.population"),
				Loc.T("settlement.species.col.free"),
				Loc.T("settlement.species.col.homeless"),
				Loc.T("settlement.species.col.housing"),
			});
			foreach (RacesHUDSlot slot in hud.slots) {
				if (!Present(slot)) continue;
				RaceModel race = slot.GetRaceModel();
				string name = race.Name;
				sheet.Row(Species(race), race,
					() => resolve.GetRoundedResolveFor(name).ToString(),
					() => resolve.GetTargetResolveFor(name).ToString(),
					// The game writes a dash while resolve gives no reputation.
					() => GameMB.EffectsService.IsReputationFromResolveBlocked() ? null : resolve.GetMinResolveForReputation(name).ToString(),
					() => villagers.GetRaceAmount(name).ToString(),
					() => villagers.GetDefaultProfessionAmount(name).ToString(),
					() => villagers.GetHomelessAmount(name).ToString(),
					() => Housing(tip => tip.CalculateRacialHousingLeft(race, onlyFinished: true), tip => tip.CalculateRacialHousingLeft(race, onlyFinished: false)));
			}
			// The totals the HUD shows over the species, and the free places in houses anyone can
			// live in, from the housing tooltip.
			var totals = HudViews.Get<RacesStatsHUD>();
			if (totals != null && GraphBuilderControls.Shown(totals))
				sheet.Row(GraphNodes.Text(() => Loc.T("settlement.species.all")), TotalsRow,
					null, null, null,
					() => villagers.VillagerCount.ToString(),
					() => villagers.GetDefaultProfessionAmount().ToString(),
					() => villagers.GetHomelessAmount().ToString(),
					// Only the houses any species can live in: the species' own are in the rows above.
					() => Loc.T("settlement.species.housing.basic", new {
						places = Housing(tip => tip.CalculateBasicHousingLeft(onlyFinished: true), tip => tip.CalculateBasicHousingLeft(onlyFinished: false)),
					}));
			// The favouring switches are rows of the same sheet, so Down leads into them from any
			// column of the table.
			sheet.Region(Loc.T("settlement.species.favoring"));
			var races = new System.Collections.Generic.List<RaceModel>();
			foreach (RacesHUDSlot slot in hud.slots)
				if (Present(slot)) {
					Favoring(sheet, slot);
					races.Add(slot.GetRaceModel());
				}
			SpeciesNeeds.Build(sheet, races);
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
