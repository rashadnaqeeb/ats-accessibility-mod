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
		public NaturalResource NaturalResource => Object as NaturalResource;
		public ResourceDeposit Deposit => Object as ResourceDeposit;
		public Ore Ore => Object as Ore;
		public Spring Spring => Object as Spring;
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
			return new TileInfo(position, field, GameMB.GladesService.GetGlade(position), obj);
		}
	}

	/// <summary>
	/// What the cursor says about a settlement tile: an ordered list of pieces, each answering one
	/// short phrase or nothing, joined with commas. The core's own pieces are registered the same
	/// way a later thread adds one, so adding a line never means editing this file:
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
			Add("impassable", Order.Impassable, t => t.Field.IsTraversable ? null : Loc.T("map.tile.impassable"));
			Add("blight", Order.Blight, BlightText);
			Add("villagers", Order.Villagers, VillagersText, transient: true);
			Add("coordinates", Order.Coordinates,
				t => SettlementMap.SpeakCoordinates ? SettlementMap.Cursor.CoordinatesOf(t.Position) : null,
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
			return Loc.T(count == 1 ? "map.tile.cyst" : "map.tile.cysts", new { count });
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
			string text;
			if (!GameMB.EffectsService.DangerousGladeInfo.Value) {
				text = Loc.T("map.glade.unknown");
			} else {
				var level = GameMB.GladesService.GetDangerLevel(glade);
				text = Loc.T(level >= Eremite.Model.DangerLevel.Forbidden ? "map.glade.forbidden"
					: level >= Eremite.Model.DangerLevel.Dangerous ? "map.glade.dangerous"
					: "map.glade.small");
			}
			if (GameMB.EffectsService.GladeInfo.Value)
				text = Loc.T("map.glade.with_contents", new { glade = text, contents = GladeContents(glade) });

			var effects = GameMB.StateService.Effects;
			string marker = effects.revealedGrassLocations.Contains(tile.Position) ? "map.glade.marker.grass"
				: effects.revealedSpringsLocations.Contains(tile.Position) ? "map.glade.marker.spring"
				: effects.revealedRelicsByTagLocations.Contains(tile.Position) ? "map.glade.marker.relic"
				: null;
			if (marker != null) text = text + ", " + Loc.T(marker);
			return text;
		}

		/// <summary>What an unrevealed glade holds, as counts, the way the glade's marker lists it
		/// for a player with glade information.</summary>
		public static string GladeContents(GladeState glade) {
			var parts = new List<string>();
			Count(parts, glade.deposits.Count, "map.glade.deposit", "map.glade.deposits");
			Count(parts, glade.relics.Count, "map.glade.relic", "map.glade.relics");
			Count(parts, glade.buildings.Count, "map.glade.building", "map.glade.buildings");
			Count(parts, glade.springs.Count, "map.glade.spring", "map.glade.springs");
			Count(parts, glade.lakes.Count, "map.glade.lake", "map.glade.lakes");
			Count(parts, glade.ore.Count, "map.glade.ore", "map.glade.ore");
			return parts.Count == 0 ? Loc.T("map.glade.empty") : string.Join(", ", parts);
		}

		private static void Count(List<string> parts, int count, string oneKey, string manyKey) {
			if (count > 0) parts.Add(Loc.T(count == 1 ? oneKey : manyKey, new { count }));
		}
	}
}
