using System.Collections.Generic;
using System.Linq;
using Eremite;
using Eremite.Buildings;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The settlement's scanner: its categories, its backends, and the tile cursor.
	///
	/// Categories, in spoken order:
	/// - Buildings: every finished building, by the game's own build menu categories.
	/// - Construction sites.
	/// - Needs attention: buildings showing one of the game's problem icons, by problem.
	/// - Villagers, by species; items are professions.
	/// - Resources: trees and plants, small and large deposits, ore and springs, fertile soil.
	/// - Glades: the unrevealed ones, by danger, the markers revealed inside them, highlighted relics,
	///   reward chases and seal candidates.
	/// - Glade events and ruins, by the game's own kinds.
	/// </summary>
	internal sealed class SettlementScanner: MapScanner {
		public const string Buildings = "buildings";
		public const string Construction = "construction";
		public const string Attention = "attention";
		public const string Villagers = "villagers";
		public const string Resources = "resources";
		public const string Glades = "glades";
		public const string Relics = "relics";

		public override string Id => "settlement";
		public override string MapName => Loc.T("map.settlement.name");
		public override bool Loaded => SettlementMap.Loaded;
		protected override object MapIdentity => SettlementMap.Loaded ? GameController.Instance : null;
		protected override MapKeys Keys => SettlementMap.Keys;

		public override ScanPos? Cursor {
			get {
				if (!SettlementMap.Loaded) return null;
				var position = SettlementMap.Cursor.Position;
				return new ScanPos(position.x, position.y);
			}
		}

		protected override void MoveCursor(ScanPos position)
			=> SettlementMap.Cursor.JumpTo(new Vector2Int(position.X, position.Y), announce: false);

		protected override string Describe(ScanPos position) => TileReadout.Describe(new Vector2Int(position.X, position.Y));

		protected override void PlaceLook(ScanPos position) => SettlementMap.SayLook(TileInfo.At(new Vector2Int(position.X, position.Y)));

		protected override void PlaceDetails(ScanPos position, bool quick) {
			var tile = TileInfo.At(new Vector2Int(position.X, position.Y));
			if (quick) SettlementMap.SayInfo(tile);
			else SettlementMap.OpenDetails(tile);
		}

		// A settlement is some 70 tiles across: full pan at 24 tiles to the side, an octave over 24 up.
		protected override void BeepScale(out double panSteps, out double stepsPerSemitone) {
			panSteps = 24;
			stepsPerSemitone = 2;
		}

		protected override IScanGeometry CreateGeometry(ScanDirectionWords words)
			=> new SquareGeometry(words, position => SettlementMap.Cursor.CoordinatesOf(new Vector2Int(position.X, position.Y)));

		protected override void BuildTaxonomy(ScanTaxonomy taxonomy) {
			// Buildings: the game's own build menu categories, in its order. A building of no such
			// category is in "all" only.
			var buildings = taxonomy.Add(new ScanCategoryDef(Buildings, ScanLabel.Key("scanner.settlement.buildings")));
			foreach (var category in MB.Settings.BuildingCategories.Where(c => c != null && c.isOnHUD).OrderBy(c => c.order))
				buildings.Sub(category.Name, CategoryLabel(category));

			taxonomy.Add(new ScanCategoryDef(Construction, ScanLabel.Key("scanner.settlement.construction")));

			taxonomy.Add(new ScanCategoryDef(Attention, ScanLabel.Key("scanner.settlement.attention")))
				.Sub(AttentionBackend.NoWorkers, ScanLabel.Key("scanner.settlement.attention.no_workers"))
				.Sub(AttentionBackend.Idle, ScanLabel.Key("scanner.settlement.attention.idle"))
				.Sub(AttentionBackend.Paused, ScanLabel.Key("scanner.settlement.attention.paused"))
				.Sub(AttentionBackend.NoFuel, ScanLabel.Key("scanner.settlement.attention.no_fuel"))
				.Sub(AttentionBackend.NoGoods, ScanLabel.Key("scanner.settlement.attention.no_goods"))
				.Sub(AttentionBackend.NoBuilders, ScanLabel.Key("scanner.settlement.attention.no_builders"))
				.Sub(AttentionBackend.NoHearth, ScanLabel.Key("scanner.settlement.attention.no_hearth"))
				.Sub(AttentionBackend.NoFields, ScanLabel.Key("scanner.settlement.attention.no_fields"))
				.Sub(AttentionBackend.LowWater, ScanLabel.Key("scanner.settlement.attention.low_water"))
				.Sub(AttentionBackend.Blight, ScanLabel.Key("scanner.settlement.attention.blight"))
				.Sub(AttentionBackend.NotStarted, ScanLabel.Key("scanner.settlement.attention.not_started"))
				.Sub(AttentionBackend.Unhappy, ScanLabel.Key("scanner.settlement.attention.unhappy"))
				.Sub(AttentionBackend.Full, ScanLabel.Key("scanner.settlement.attention.full"));

			// Villagers: a subcategory per species of the game.
			var villagers = taxonomy.Add(new ScanCategoryDef(Villagers, ScanLabel.Key("scanner.settlement.villagers")));
			foreach (var race in MB.Settings.Races) {
				if (race == null || !race.isActive) continue;
				var model = race;
				villagers.Sub(race.Name, ScanLabel.Live(() => model.pluralName.Text));
			}

			taxonomy.Add(new ScanCategoryDef(Resources, ScanLabel.Key("scanner.settlement.resources")))
				.Sub(ResourcesBackend.Natural, ScanLabel.Key("scanner.settlement.resources.natural"))
				.Sub(ResourcesBackend.Small, ScanLabel.Key("scanner.settlement.resources.small"))
				.Sub(ResourcesBackend.Large, ScanLabel.Key("scanner.settlement.resources.large"))
				.Sub(ResourcesBackend.Extracted, ScanLabel.Key("scanner.settlement.resources.extracted"))
				.Sub(ResourcesBackend.Soil, ScanLabel.Key("scanner.settlement.resources.soil"));

			taxonomy.Add(new ScanCategoryDef(Glades, ScanLabel.Key("scanner.settlement.glades")))
				.Sub(GladesBackend.Small, ScanLabel.Key("scanner.settlement.glades.small"))
				.Sub(GladesBackend.Dangerous, ScanLabel.Key("scanner.settlement.glades.dangerous"))
				.Sub(GladesBackend.Forbidden, ScanLabel.Key("scanner.settlement.glades.forbidden"))
				.Sub(GladesBackend.Markers, ScanLabel.Key("scanner.settlement.glades.markers"))
				.Sub(GladesBackend.Highlighted, ScanLabel.Key("scanner.settlement.glades.highlighted"))
				.Sub(GladesBackend.Chase, ScanLabel.Key("scanner.settlement.glades.chase"))
				.Sub(GladesBackend.Seal, ScanLabel.Key("scanner.settlement.glades.seal"));

			// Glade events and ruins: the game's own kinds (ruin, glade event, ancient relic...),
			// which are the building categories its relic models use.
			var relics = taxonomy.Add(new ScanCategoryDef(Relics, ScanLabel.Key("scanner.settlement.relics")));
			var kinds = new List<BuildingCategoryModel>();
			foreach (var relic in MB.Settings.Relics) {
				var kind = relic != null ? relic.category : null;
				if (kind != null && !kind.isOnHUD && !kinds.Contains(kind)) kinds.Add(kind);
			}
			foreach (var kind in kinds.OrderBy(k => k.order)) relics.Sub(kind.Name, CategoryLabel(kind));
		}

		private static ScanLabel CategoryLabel(BuildingCategoryModel category)
			=> ScanLabel.Live(() => category.displayName.Text);

		protected override IEnumerable<IScanBackend> CreateBackends() {
			yield return new BuildingsBackend(this);
			yield return new AttentionBackend();
			yield return new VillagersBackend(this);
			yield return new ResourcesBackend();
			yield return new GladesBackend();
		}

		/// <summary>Whether the taxonomy built for this map has a subcategory.</summary>
		internal bool HasSub(string category, string sub) {
			var def = Nav.Taxonomy.Find(category);
			if (def == null || sub == null) return false;
			foreach (var s in def.Subcategories)
				if (s.Key == sub) return true;
			return false;
		}
	}

	/// <summary>Helpers shared by the settlement's backends.</summary>
	internal static class SettlementScan {
		public static ScanPos Pos(Vector2Int field) => new ScanPos(field.x, field.y);
		public static Vector2Int Field(ScanPos position) => new Vector2Int(position.X, position.Y);

		private static HashSet<Vector2Int> _fog;
		private static int _fogFrame = -1;

		/// <summary>Every tile under the fog of an unrevealed glade. Built once per frame: several
		/// backends ask during one key press, and the game's own lookup walks every glade per tile.</summary>
		public static HashSet<Vector2Int> Fog {
			get {
				if (_fog != null && _fogFrame == Time.frameCount) return _fog;
				var fog = new HashSet<Vector2Int>();
				foreach (var glade in GameMB.GladesService.Glades) {
					if (glade == null || glade.wasDiscovered) continue;
					foreach (var tile in glade.fields) fog.Add(tile);
				}
				_fog = fog;
				_fogFrame = Time.frameCount;
				return fog;
			}
		}

		/// <summary>The member of a group of tiles nearest to a tile, by cursor steps.</summary>
		public static Vector2Int Nearest(List<Vector2Int> fields, Vector2Int to) {
			var best = fields[0];
			int bestDistance = int.MaxValue;
			foreach (var field in fields) {
				int distance = Mathf.Abs(field.x - to.x) + Mathf.Abs(field.y - to.y);
				if (distance < bestDistance) {
					bestDistance = distance;
					best = field;
				}
			}
			return best;
		}

		/// <summary>The same, as a group's <see cref="ScanEntry.NearestTo"/>.</summary>
		public static System.Func<ScanPos, ScanPos> NearestOf(List<Vector2Int> fields)
			=> to => Pos(Nearest(fields, Field(to)));
	}
}
