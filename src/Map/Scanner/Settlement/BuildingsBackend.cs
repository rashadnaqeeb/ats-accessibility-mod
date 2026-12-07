using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// Everything in the game's building list: finished buildings (category "buildings", by the
	/// game's build menu category), construction sites ("construction"), and glade events, ruins
	/// and the like ("relics", by the game's kind). A building is at its origin tile, where the
	/// hearth key puts the cursor too.
	/// </summary>
	internal sealed class BuildingsBackend: IScanBackend {
		private readonly SettlementScanner _scanner;

		public BuildingsBackend(SettlementScanner scanner) {
			_scanner = scanner;
		}

		public string Name => "settlement.buildings";

		/// <summary>Whether a building is on the map for the player: not destroyed, not removed, not
		/// lifted off the ground to be moved.</summary>
		public static bool Present(Building building)
			=> building != null && !building.Destroyed && !building.IsRemoved.Value && !building.BuildingState.lifted;

		private static string CategoryOf(Building building)
			=> building is Relic ? SettlementScanner.Relics
				: building.IsFinished() ? SettlementScanner.Buildings
				: SettlementScanner.Construction;

		public IEnumerable<ScanEntry> Scan() {
			foreach (var building in GameMB.BuildingsService.Buildings.Values) {
				if (!Present(building)) continue;
				string category = CategoryOf(building);
				string sub = ScanTaxonomy.All;
				if (category != SettlementScanner.Construction) {
					string kind = building.BuildingModel.category != null ? building.BuildingModel.category.Name : null;
					if (_scanner.HasSub(category, kind)) sub = kind;
				}
				yield return new ScanEntry {
					Backend = this,
					Data = building,
					Position = SettlementScan.Pos(building.Field),
					Category = category,
					Subcategory = sub,
					ItemName = building.DisplayName,
					Key = "building:" + building.Id,
				};
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var building = (Building)entry.Data;
			if (!Present(building)) return false;
			if (!GameMB.BuildingsService.Buildings.TryGetValue(building.Id, out var live) || !ReferenceEquals(live, building)) return false;
			if (CategoryOf(building) != entry.Category) return false; // a site that was finished since
			entry.Position = SettlementScan.Pos(building.Field);      // a building that was moved
			return true;
		}

		public string FormatName(ScanEntry entry) => ((Building)entry.Data).DisplayName;
	}

	/// <summary>
	/// Buildings that show one of the game's problem icons over them, one subcategory per problem:
	/// what a sighted player sees at a glance across the settlement. Read from the building views'
	/// own icon objects, so it is exactly what the game is showing. A building with two problems is
	/// listed under each.
	/// </summary>
	internal sealed class AttentionBackend: IScanBackend {
		public const string NoWorkers = "no_workers";
		public const string Idle = "idle";
		public const string Paused = "paused";
		public const string NoFuel = "no_fuel";
		public const string NoGoods = "no_goods";
		public const string NoBuilders = "no_builders";
		public const string NoHearth = "no_hearth";
		public const string NoFields = "no_fields";
		public const string LowWater = "low_water";
		public const string Blight = "blight";

		public string Name => "settlement.attention";

		private static bool Shown(GameObject icon) => icon != null && icon.activeSelf;

		// Whether the game shows this problem over the building right now.
		private static bool Has(Building building, string problem) {
			var view = building.BuildingView;
			if (view == null) return false;
			switch (problem) {
				case NoBuilders: return Shown(view.noBuildersIcon);
				case Paused: return Shown(view.sleepingIcon);
				case NoGoods: return Shown(view.noGoodsIcon);
				case NoWorkers: return view is ProductionBuildingView production && Shown(production.noWorkersIcon);
				case Idle: return view is ProductionBuildingView idle && Shown(idle.idleIcon);
				case NoFuel: return view is HearthView hearth && Shown(hearth.noFuelIcon);
				case NoHearth: return view is HouseView house && Shown(house.noHearthIcon);
				case NoFields: return view is FarmView farm && Shown(farm.noFieldsIcon);
				case LowWater: return view is WorkshopView workshop && Shown(workshop.pressureIcon);
				case Blight: return building.HasBlight() && building.GetBuildingBlight().GetActiveCysts() > 0;
				default: return false;
			}
		}

		private static readonly string[] Problems = {
			NoWorkers, Idle, Paused, NoFuel, NoGoods, NoBuilders, NoHearth, NoFields, LowWater, Blight,
		};

		public IEnumerable<ScanEntry> Scan() {
			foreach (var building in GameMB.BuildingsService.Buildings.Values) {
				if (!BuildingsBackend.Present(building)) continue;
				foreach (string problem in Problems) {
					if (!Has(building, problem)) continue;
					yield return new ScanEntry {
						Backend = this,
						Data = building,
						Position = SettlementScan.Pos(building.Field),
						Category = SettlementScanner.Attention,
						Subcategory = problem,
						ItemName = building.DisplayName,
						// The same building under two problems is two things.
						ItemKey = problem + ":" + building.DisplayName,
						Key = "attention:" + problem + ":" + building.Id,
					};
				}
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var building = (Building)entry.Data;
			if (!BuildingsBackend.Present(building) || !Has(building, entry.Subcategory)) return false;
			entry.Position = SettlementScan.Pos(building.Field);
			return true;
		}

		// "Woodcutters' Camp, no workers": in "all" the problem is not known from the subcategory.
		public string FormatName(ScanEntry entry) {
			// loc-used: scanner.settlement.attention.*
			string problem = Loc.T("scanner.settlement.attention." + entry.Subcategory);
			return Loc.T("scanner.settlement.attention.entry", new { name = ((Building)entry.Data).DisplayName, problem });
		}
	}
}
