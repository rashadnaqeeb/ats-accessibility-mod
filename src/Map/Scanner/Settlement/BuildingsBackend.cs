using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Services;
using Eremite.View.HUD;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// Everything in the game's building list: finished buildings (category "buildings", by the
	/// game's build menu category), construction sites ("construction"), and glade events, ruins
	/// and the like ("relics", by the game's kind). A building is at its origin tile, where the
	/// hearth key puts the cursor too, unless that tile is not part of it (<see cref="Tools.Footprint.Landing(Building, Vector2Int)"/>).
	/// </summary>
	internal sealed class BuildingsBackend: IScanBackend, IScanStillThere {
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
					NearestTo = NearestOf(building),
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
			entry.Position = Place(building, cursor);                // a building that was moved
			return true;
		}

		public string FormatName(ScanEntry entry) => ((Building)entry.Data).DisplayName;

		public ScanPos? StillAt(ScanEntry entry) => At((Building)entry.Data);

		/// <summary>Where a building is now, or null when it is gone from the map.</summary>
		internal static ScanPos? At(Building building) {
			if (!Present(building)) return null;
			if (!GameMB.BuildingsService.Buildings.TryGetValue(building.Id, out var live) || !ReferenceEquals(live, building)) return null;
			return Place(building, null);
		}

		/// <summary>Where the cursor goes for a building, from a tile or else from the cursor.</summary>
		internal static ScanPos Place(Building building, ScanPos? from)
			=> SettlementScan.Pos(from != null
				? Tools.Footprint.Landing(building, SettlementScan.Field(from.Value))
				: Tools.Footprint.Landing(building));

		internal static System.Func<ScanPos, ScanPos> NearestOf(Building building) => to => Place(building, to);
	}

	/// <summary>
	/// Buildings that show one of the game's problem icons over them, one subcategory per problem:
	/// what a sighted player sees at a glance across the settlement. Read from the building views'
	/// own icon objects, so a listed problem is one the game is showing (blight has no such icon: its
	/// active cysts are counted). A glade event nobody has started is listed only while a threat of it
	/// is counting down: a ruin or a cache can wait for ever. A building with two problems is one line
	/// in "all", naming both, and a line under each problem.
	/// Missing workers are left out: a building waiting for workers is most of a settlement at
	/// times, and W tells. Idle workers are in.
	/// </summary>
	internal sealed class AttentionBackend: IScanBackend, IScanStillThere {
		public const string Idle = "idle";
		public const string Paused = "paused";
		public const string NoFuel = "no_fuel";
		public const string NoGoods = "no_goods";
		public const string NoBuilders = "no_builders";
		public const string NoHearth = "no_hearth";
		public const string NoFields = "no_fields";
		public const string LowWater = "low_water";
		public const string Blight = "blight";
		public const string NotStarted = "not_started";
		public const string Unhappy = "unhappy";
		public const string Full = "full";

		public string Name => "settlement.attention";

		private static bool Shown(GameObject icon) => icon != null && icon.activeSelf;

		// The icon object the game shows for a problem over this building, or null when this kind
		// of building has none.
		private static GameObject IconOf(Building building, string problem) {
			var view = building.BuildingView;
			if (view == null) return null;
			switch (problem) {
				case NoBuilders: return view.noBuildersIcon;
				case Paused: return view.sleepingIcon;
				case NoGoods: return view.noGoodsIcon;
				case Idle: return view is ProductionBuildingView idle ? idle.idleIcon : null;
				case NoFuel: return view is HearthView hearth ? hearth.noFuelIcon : null;
				case NoHearth: return view is HouseView house ? house.noHearthIcon : null;
				case NoFields: return view is FarmView farm ? farm.noFieldsIcon : null;
				case LowWater: return view is WorkshopView workshop ? workshop.pressureIcon : null;
				case NotStarted: return view is RelicView relic ? relic.noActionIcon : null;
				case Unhappy: return view is PoroView unhappy ? unhappy.unhappyIcon : null;
				case Full: return view is PoroView full ? full.fullIcon : null;
				default: return null;
			}
		}

		// Whether the game shows this problem over the building right now.
		private static bool HasOne(Building building, string problem) {
			if (problem == Blight) return building.HasBlight() && building.GetBuildingBlight().GetActiveCysts() > 0;
			if (problem == NotStarted && !(building is Relic relic && relic.model.hasDynamicEffects && !relic.IsLastDynamicEffectReached())) return false;
			return Shown(IconOf(building, problem));
		}

		// What the problem is called. The game's own words when the icon has a tooltip (a camp's
		// idle icon says "No gathering nodes"), else the subcategory's name, also where the icon
		// says just that: a translation may word it differently from the game. A glade event's icon
		// has only "Glade Event", which says no more than the event's name.
		private static string ProblemText(Building building, string problem) {
			var icon = problem == NotStarted ? null : IconOf(building, problem);
			var trigger = icon != null ? icon.GetComponentInChildren<SimpleTooltipWorldTrigger>(true) : null;
			// loc-used: scanner.settlement.attention.*
			string name = "scanner.settlement.attention." + problem;
			if (trigger != null && !string.IsNullOrEmpty(trigger.headerKey) && !Localization.LocalizationManager.StandsFor(name, trigger.headerKey)) {
				string text = TextUtil.StripRichText(TextsGatekeeper.GetText(trigger.headerKey));
				if (!string.IsNullOrWhiteSpace(text)) return text.Trim();
			}
			return Loc.T(name);
		}

		private static readonly string[] Problems = {
			Idle, Paused, NoFuel, NoGoods, NoBuilders, NoHearth, NoFields, LowWater, Blight,
			NotStarted, Unhappy, Full,
		};

		/// <summary>The problems the game shows over a building now, in words, for the quick info. Not
		/// the cysts, which the tile readout counts, nor missing workers, which W tells.</summary>
		public static IEnumerable<string> ProblemsOf(Building building) {
			foreach (string problem in Problems)
				if (problem != Blight && HasOne(building, problem)) yield return ProblemText(building, problem);
		}

		public IEnumerable<ScanEntry> Scan() {
			foreach (var building in GameMB.BuildingsService.Buildings.Values) {
				if (!BuildingsBackend.Present(building)) continue;
				bool any = false;
				foreach (string problem in Problems) {
					if (!HasOne(building, problem)) continue;
					any = true;
					yield return Entry(building, problem);
				}
				if (any) yield return Entry(building, ScanTaxonomy.All);
			}
		}

		// "Woodcutters' Camp, No workers": the problem is part of the name. Under a problem, that
		// one; in "all", the building once with every problem it has.
		private ScanEntry Entry(Building building, string problem) => new ScanEntry {
			Backend = this,
			Data = building,
			Position = SettlementScan.Pos(building.Field),
			NearestTo = BuildingsBackend.NearestOf(building),
			Category = SettlementScanner.Attention,
			Subcategory = problem,
			SubcategoryOnly = problem != ScanTaxonomy.All,
			ItemName = NameOf(building, problem),
			Key = "attention:" + problem + ":" + building.Id,
		};

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var building = (Building)entry.Data;
			if (!BuildingsBackend.Present(building) || !Has(building, entry.Subcategory)) return false;
			entry.Position = BuildingsBackend.Place(building, cursor);
			return true;
		}

		// Any problem, for the line in "all".
		private static bool Has(Building building, string problem) {
			if (problem != ScanTaxonomy.All) return HasOne(building, problem);
			foreach (string one in Problems)
				if (HasOne(building, one)) return true;
			return false;
		}

		private static string NameOf(Building building, string problem) {
			string text;
			if (problem != ScanTaxonomy.All) text = ProblemText(building, problem);
			else {
				var all = new List<string>();
				foreach (string one in Problems)
					if (HasOne(building, one)) all.Add(ProblemText(building, one));
				text = string.Join(", ", all);
			}
			return Loc.T("scanner.settlement.attention.entry", new { name = building.DisplayName, problem = text });
		}

		public string FormatName(ScanEntry entry) => NameOf((Building)entry.Data, entry.Subcategory);

		public ScanPos? StillAt(ScanEntry entry) => BuildingsBackend.At((Building)entry.Data);
	}
}
