using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The needs part of the HUD's species stop, under the favouring switches. First a table for
	/// each species with the numbers its panel draws on each need's icon: villagers who have it
	/// met, the resolve it gives now, and how much there is of what meets it. Then the shared
	/// needs: each need two or more of the species have, with a column per species. The game's
	/// code holds a popup like that, a need per row and a species per column, but nothing opens
	/// it and it knows only three species.
	/// </summary>
	internal static class SpeciesNeeds {
		// A row is keyed by its object's identity, and the same need is a row in more than one
		// table: one lasting object for each species' need, and another for the need shared.
		private static readonly Dictionary<RaceNeed, RaceNeed> SpeciesRows = new Dictionary<RaceNeed, RaceNeed>();
		private static readonly Dictionary<NeedModel, object> SharedRows = new Dictionary<NeedModel, object>();

		private static RaceNeed SpeciesRow(RaceModel race, NeedModel need) {
			var key = new RaceNeed(race, need);
			if (!SpeciesRows.TryGetValue(key, out var row)) SpeciesRows[key] = row = key;
			return row;
		}

		private static object SharedRow(NeedModel need) {
			if (!SharedRows.TryGetValue(need, out var row)) SharedRows[need] = row = new object();
			return row;
		}

		public static void Build(GraphSheet sheet, List<RaceModel> races) {
			foreach (RaceModel race in races) Species(sheet, race);
			Shared(sheet, races);
		}

		// The needs the species' panel shows, in its order.
		private static IEnumerable<NeedModel> Needs(RaceModel race) {
			if (race.needs == null) yield break;
			foreach (NeedModel need in race.needs)
				if (need != null && need.isVisible) yield return need;
		}

		private static void Species(GraphSheet sheet, RaceModel race) {
			bool any = false;
			foreach (NeedModel need in Needs(race)) {
				if (!any) sheet.Region(Loc.T("settlement.species.needs.of", new { species = race.pluralName.Text }), new[] {
					Loc.T("settlement.species.needs.col.met"),
					Loc.T("settlement.species.needs.col.resolve"),
					Loc.T("settlement.species.needs.col.available"),
				});
				any = true;
				NeedModel shown = need;
				var node = GraphNodes.Text(() => shown.DisplayName);
				node.With(new NodeAnnouncement(() => Loc.T("settlement.species.needs.row", new {
					met = Met(race, shown),
					resolve = SpeciesText.Signed(SpeciesRenderer.Impact(race, shown)),
				})));
				var row = SpeciesRow(race, shown);
				node.OnDetails = Details.Of(row);
				sheet.Row(node, row,
					() => Met(race, shown),
					() => SpeciesText.Signed(SpeciesRenderer.Impact(race, shown)),
					() => shown.presentation != null ? shown.presentation.GetAmountFor(race).ToString() : null);
			}
		}

		// Villagers of the species with the need met, of all of them.
		private static string Met(RaceModel race, NeedModel need) => Loc.T("settlement.species.needs.met", new {
			count = GameMB.NeedsService.CountVillagersWithFulfilled(need, race),
			population = GameMB.VillagersService.GetRaceAmount(race.Name),
		});

		private static void Shared(GraphSheet sheet, List<RaceModel> races) {
			// Each need with the species that have it, in the order the species and their needs come.
			var order = new List<NeedModel>();
			var holders = new Dictionary<NeedModel, List<RaceModel>>();
			foreach (RaceModel race in races)
				foreach (NeedModel need in Needs(race)) {
					if (!holders.TryGetValue(need, out var list)) {
						holders[need] = list = new List<RaceModel>();
						order.Add(need);
					}
					if (!list.Contains(race)) list.Add(race);
				}
			order.RemoveAll(need => holders[need].Count < 2);
			if (order.Count == 0) return;

			// A column for each species that shares any of them.
			var columns = new List<RaceModel>();
			foreach (RaceModel race in races)
				foreach (NeedModel need in order)
					if (holders[need].Contains(race)) { columns.Add(race); break; }
			var headers = new string[columns.Count];
			for (int i = 0; i < columns.Count; i++) headers[i] = columns[i].pluralName.Text;
			sheet.Region(Loc.T("settlement.species.needs.shared"), headers);

			foreach (NeedModel need in order) {
				NeedModel shown = need;
				List<RaceModel> have = holders[need];
				var node = GraphNodes.Text(() => shown.DisplayName);
				// Down the first column each row says who has the need and how many have it met.
				node.With(new NodeAnnouncement(() => {
					var parts = new List<string>();
					foreach (RaceModel race in have)
						parts.Add(Loc.T("settlement.species.needs.shared.part", new { met = Met(race, shown), species = race.pluralName.Text }));
					return string.Join(", ", parts);
				}));
				node.OnDetails = Details.Of(shown);
				var cells = new System.Func<string>[columns.Count];
				for (int i = 0; i < columns.Count; i++) {
					RaceModel race = columns[i];
					cells[i] = have.Contains(race) ? () => Met(race, shown) : (System.Func<string>)null;
				}
				sheet.Row(node, SharedRow(shown), cells);
			}
		}
	}
}
