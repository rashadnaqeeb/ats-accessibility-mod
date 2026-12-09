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
	/// The needs in the HUD's species table: a cell for each need on a species' row, with the
	/// numbers its panel draws on the need's icon, and a row of the needs two or more species
	/// share. The game's code holds a popup like that row, a need per line and a species per
	/// column, but nothing opens it and it knows only three species.
	/// </summary>
	internal static class SpeciesNeeds {
		// The needs the species' panel shows, in its order.
		public static List<NeedModel> Of(RaceModel race) {
			var needs = new List<NeedModel>();
			if (race.needs != null)
				foreach (NeedModel need in race.needs)
					if (need != null && need.isVisible) needs.Add(need);
			return needs;
		}

		/// <summary>A cell for each of the species' needs, read as its details page lists them.</summary>
		public static IEnumerable<NodeVtable> Cells(RaceModel race) {
			foreach (NeedModel need in Of(race)) {
				NeedModel shown = need;
				var cell = GraphNodes.Text(() => SpeciesRenderer.NeedLine(race, shown));
				cell.OnDetails = Details.Of(new RaceNeed(race, shown));
				yield return cell;
			}
		}

		/// <summary>The needs two or more of the species have, each with those species, in the
		/// order the species and their needs come.</summary>
		public static List<KeyValuePair<NeedModel, List<RaceModel>>> Shared(List<RaceModel> races) {
			var order = new List<NeedModel>();
			var holders = new Dictionary<NeedModel, List<RaceModel>>();
			foreach (RaceModel race in races)
				foreach (NeedModel need in Of(race)) {
					if (!holders.TryGetValue(need, out var list)) {
						holders[need] = list = new List<RaceModel>();
						order.Add(need);
					}
					if (!list.Contains(race)) list.Add(race);
				}
			var shared = new List<KeyValuePair<NeedModel, List<RaceModel>>>();
			foreach (NeedModel need in order)
				if (holders[need].Count > 1) shared.Add(new KeyValuePair<NeedModel, List<RaceModel>>(need, holders[need]));
			return shared;
		}

		/// <summary>A shared need's cell: the need, then how many of each species have it met.</summary>
		public static NodeVtable SharedCell(NeedModel need, List<RaceModel> have) {
			var cell = GraphNodes.Text(() => {
				var parts = new List<string> { need.DisplayName };
				foreach (RaceModel race in have)
					parts.Add(Loc.T("settlement.species.needs.shared.part", new {
						count = GameMB.NeedsService.CountVillagersWithFulfilled(need, race),
						population = GameMB.VillagersService.GetRaceAmount(race.Name),
						species = race.pluralName.Text,
					}));
				return string.Join(", ", parts);
			});
			cell.OnDetails = Details.Of(need);
			return cell;
		}
	}
}
