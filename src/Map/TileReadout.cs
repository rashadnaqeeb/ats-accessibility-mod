using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model.State;
using Eremite.View;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// One settlement tile, looked up live for one readout. Handed to every readout piece, to the
	/// Enter handlers and to the details key, so each reads the same facts.
	/// </summary>
	public sealed class TileInfo {
		/// <summary>The tile, in the game's field coordinates (x, y), where world is (x, 0, y).</summary>
		public Vector2Int Position { get; }

		/// <summary>The ground itself. Never null for a tile inside the map.</summary>
		public Field Field { get; }

		/// <summary>The unrevealed glade whose fog covers this tile, or null. A sighted player sees
		/// nothing under fog but the glade's danger marker, so most pieces say nothing here.</summary>
		public GladeState HiddenGlade { get; }

		/// <summary>What stands on the tile: a building (roads, ruins and glade events included), a
		/// tree or other natural resource, a deposit, ore, a spring or a lake. Null for bare ground.</summary>
		public IMapObject Object { get; }

		public bool Hidden => HiddenGlade != null;
		public Building Building => Object as Building;

		/// <summary>The building a key may act on or name: none under fog, where a sighted player
		/// sees nothing. Map tools ask this, not <see cref="Building"/>.</summary>
		public Building VisibleBuilding => Hidden ? null : Building;
		public NaturalResource NaturalResource => Object as NaturalResource;
		public ResourceDeposit Deposit => Object as ResourceDeposit;
		public Lake Lake => Object as Lake;

		private TileInfo(Vector2Int position, Field field, GladeState hiddenGlade, IMapObject obj) {
			Position = position;
			Field = field;
			HiddenGlade = hiddenGlade;
			Object = obj;
		}

		/// <summary>Look a tile up in the live game. Null outside the map or with no settlement.</summary>
		public static TileInfo At(Vector2Int position) {
			if (!SettlementMap.Loaded) return null;
			var map = GameMB.MapService;
			if (!map.InBounds(position)) return null;
			var field = map.GetField(position);
			if (field == null) return null;
			var obj = map.GetObjectOn(position);
			if (obj is Field || (obj != null && obj.Destroyed)) obj = null; // the game answers the ground itself for an empty tile
			if (obj == null) obj = LiftedSpring(position);
			return new TileInfo(position, field, GameMB.GladesService.GetGlade(position), obj);
		}

		// While a geyser pump is being placed the game lifts every free geyser off the grid
		// (SpringsService.RemoveSpringsFromGrid), so the tile would read empty.
		private static IMapObject LiftedSpring(Vector2Int position) {
			var springs = GameMB.SpringsService;
			if (!springs.IsSpringField(position)) return null;
			foreach (var spring in springs.Springs.Values) {
				if (spring == null || spring.Destroyed || spring.State.extractor != 0) continue;
				var at = spring.Field;
				if (position.x >= at.x && position.x < at.x + spring.Size.x && position.y >= at.y && position.y < at.y + spring.Size.y)
					return spring;
			}
			return null;
		}
	}

	/// <summary>
	/// What the cursor says about a settlement tile: an ordered list of pieces, each answering one
	/// short phrase or nothing, joined with commas. The core's own pieces are registered the same
	/// way as any other area's, so adding a line never means editing this file:
	///
	/// <c>TileReadout.Add("rainpunk", 460, tile => ...);</c>
	///
	/// A piece reads the live game and returns text in the player's language, or null. Text from
	/// the game is passed through; the mod's own words come from a string table.
	/// </summary>
	public static class TileReadout {
		/// <summary>The order values of the core's pieces. Pick a number between two of them.</summary>
		public static class Order {
			public const int Prefix = 0;       // free for a mode's "selected", "first corner"
			public const int Glade = 100;
			public const int Object = 200;
			public const int Ground = 300;
			public const int Impassable = 400;
			public const int Blight = 450;
			public const int Villagers = 500;
			public const int Coordinates = 900;
		}

		private static readonly ReadoutPieces<TileInfo> _pieces = new ReadoutPieces<TileInfo>("tile", t => t.Hidden);

		/// <summary>Register a piece. Pieces speak in ascending <paramref name="order"/>.
		/// <paramref name="transient"/> marks a piece that changes without the tile changing
		/// (villagers walking by, the coordinates): Ctrl+arrow, which stops at the next tile that
		/// reads differently, leaves those out of the comparison. A key registered twice throws.</summary>
		public static void Add(string key, int order, Func<TileInfo, string> text,
			PieceVisibility visibility = PieceVisibility.Revealed, bool transient = false)
			=> _pieces.Add(key, order, text, visibility, transient);

		/// <summary>The readout of a tile, or null outside the map.</summary>
		public static string Describe(Vector2Int position, bool includeTransient = true)
			=> _pieces.Describe(TileInfo.At(position), includeTransient);

		/// <summary>The readout of a tile already looked up.</summary>
		public static string Describe(TileInfo tile, bool includeTransient = true)
			=> _pieces.Describe(tile, includeTransient);

		internal static void Clear() => _pieces.Clear();

		// ---- the core's pieces ----

		internal static void RegisterCorePieces() {
			Add("glade", Order.Glade, GladeText, PieceVisibility.Hidden);
			Add("object", Order.Object, ObjectText);
			Add("ground", Order.Ground, GroundText);
			// Water is never walkable: saying so adds nothing.
			Add("impassable", Order.Impassable,
				t => t.Field.IsTraversable || t.Field.Type == Eremite.Model.FieldType.Water ? null : Loc.T("map.tile.impassable"));
			Add("blight", Order.Blight, BlightText);
			Add("villagers", Order.Villagers, VillagersText, transient: true);
			Add("coordinates", Order.Coordinates,
				t => MapSettings.Coordinates ? SettlementMap.Cursor.CoordinatesOf(t.Position) : null,
				PieceVisibility.Both, transient: true);
		}

		/// <summary>The name of what stands on a tile, as the game shows it, with the states a sighted
		/// player sees at a glance. Null for bare ground.</summary>
		public static string ObjectText(TileInfo tile) {
			switch (tile.Object) {
				case Building building: {
					string name = building.DisplayName;
					if (!building.IsFinished()) return Loc.T("map.tile.under_construction", new { name });
					// A relic is a ruin, a glade event, a cache: the game's own word for which.
					if (building is Relic && building.BuildingModel.category != null) {
						string kind = building.BuildingModel.category.displayName.Text;
						if (!string.IsNullOrEmpty(kind)) return Loc.T("map.tile.relic", new { name, kind });
					}
					return name;
				}
				case NaturalResource resource: {
					string name = resource.Model.displayName.Text;
					return resource.State.isMarked ? Loc.T("map.tile.marked", new { name }) : name;
				}
				case ResourceDeposit deposit: return deposit.Model.displayName.Text;
				case Ore ore: return ore.Model.displayName.Text;
				case Spring spring: return spring.Model.displayName.Text;
				case Lake lake: return lake.Model.displayName.Text;
				default: return null;
			}
		}

		// Bare ground is named by its type. Under an object the ground is not mentioned.
		private static string GroundText(TileInfo tile) {
			if (tile.Object != null) return null;
			switch (tile.Field.Type) {
				case Eremite.Model.FieldType.Grass: return Loc.T("map.tile.ground.grass");
				case Eremite.Model.FieldType.Sand: return Loc.T("map.tile.ground.sand");
				case Eremite.Model.FieldType.Water: return Loc.T("map.tile.ground.water");
				case Eremite.Model.FieldType.Ruins: return Loc.T("map.tile.ground.ruins");
				default: return Loc.T("map.tile.ground.none");
			}
		}

		private static string BlightText(TileInfo tile) {
			var building = tile.Building;
			if (building == null || !building.HasBlight()) return null;
			int count = building.GetBuildingBlight().GetActiveCysts();
			if (count <= 0) return null;
			return Localization.Plurals.Text("map.tile.cysts", count, new { count });
		}

		// Villagers standing on the tile, counted by species, named with the game's own singular
		// and plural.
		private static string VillagersText(TileInfo tile) {
			List<Eremite.Model.RaceModel> races = null;
			List<int> counts = null;
			foreach (var villager in GameMB.VillagersService.Villagers.Values) {
				if (villager == null || villager.Destroyed || !villager.state.isAlive) continue;
				if (villager.Position.ToGrid() != tile.Position) continue;
				if (races == null) { races = new List<Eremite.Model.RaceModel>(); counts = new List<int>(); }
				int at = races.IndexOf(villager.raceModel);
				if (at < 0) { races.Add(villager.raceModel); counts.Add(1); } else counts[at]++;
			}
			if (races == null) return null;
			var parts = new List<string>(races.Count);
			for (int i = 0; i < races.Count; i++) {
				int count = counts[i];
				string race = count == 1 ? races[i].displayName.Text : races[i].pluralName.Text;
				parts.Add(Loc.T("map.tile.villagers", new { count, race }));
			}
			return string.Join(", ", parts);
		}

		// A tile under fog: the glade's danger as its marker shows it, what the glade holds when
		// the player has glade information, and the location markers some effects reveal.
		private static string GladeText(TileInfo tile) {
			var glade = tile.HiddenGlade;
			string text = GladeName(glade);
			if (GladeContentsKnown)
				text = Loc.T("map.glade.with_contents", new { glade = text, contents = GladeContents(glade) });

			var effects = GameMB.StateService.Effects;
			string marker = effects.revealedGrassLocations.Contains(tile.Position) ? "map.glade.marker.grass"
				: effects.revealedSpringsLocations.Contains(tile.Position) ? "map.glade.marker.spring"
				: effects.revealedRelicsByTagLocations.Contains(tile.Position) ? "map.glade.marker.relic"
				: null;
			if (marker != null) text = text + ", " + Loc.T(marker);
			return text;
		}

		/// <summary>An unrevealed glade by its danger, in the game's words ("Dangerous Glade"), as its
		/// marker shows it. The cursor and the scanner both say this.</summary>
		public static string GladeName(GladeState glade) {
			if (!GameMB.EffectsService.DangerousGladeInfo.Value) return Loc.T("scanner.settlement.glade.unknown");
			var level = GameMB.GladesService.GetDangerLevel(glade);
			return Loc.T(level >= Eremite.Model.DangerLevel.Forbidden ? "scanner.settlement.glade.forbidden"
				: level >= Eremite.Model.DangerLevel.Dangerous ? "scanner.settlement.glade.dangerous"
				: "scanner.settlement.glade.small");
		}

		/// <summary>What an unrevealed glade holds, each thing by the game's own name with how
		/// many there are, as the glade's tooltip lists it for a player with glade information.</summary>
		public static string GladeContents(GladeState glade)
			=> UI.Tooltips.GladeContents.Text(UI.Tooltips.GladeContents.Of(new[] { glade })) ?? Loc.T("map.glade.empty");

		/// <summary>Whether the player sees what a closed glade holds: the game's tooltip lists it
		/// only with glade information and danger information both granted.</summary>
		public static bool GladeContentsKnown
			=> GameMB.EffectsService.DangerousGladeInfo.Value && GameMB.EffectsService.GladeInfo.Value;

	}
}
