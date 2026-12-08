using System;
using System.Collections.Generic;
using Eremite;
using Eremite.WorldMap;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// One world map hex, looked up live for one readout. Handed to every readout piece, to the
	/// Enter handlers and to the details key.
	/// </summary>
	public sealed class HexInfo {
		/// <summary>The hex in the game's cube coordinates (x + y + z = 0). The capital is (0, 0, 0).</summary>
		public Vector3Int Position { get; }

		/// <summary>The game's field object. Never null for a hex inside the map.</summary>
		public WorldField Field { get; }

		/// <summary>Whether the player can see the hex. The same test the game's hover tooltip uses,
		/// which reaches one hex into the fog.</summary>
		public bool Revealed { get; }

		public bool IsCapital => Field.IsCapitalField();
		public bool HasSeal => MB.WorldStateService.HasSeal(Position);
		public bool HasModifier => MB.WorldStateService.HasModifier(Position);
		public bool HasEvent => MB.WorldStateService.HasEvent(Position);

		/// <summary>The seal on this hex or next to it, or null. The game's own
		/// <c>GetNearbySeal</c> does the same search but throws when there is none.</summary>
		public Eremite.Model.WorldSealModel NearbySeal {
			get {
				var state = MB.WorldStateService;
				if (state.HasSeal(Position)) return state.GetSealModel(Position);
				foreach (var direction in Constants.CubicDirections) {
					var next = Position + direction;
					if (state.Fields.ContainsKey(next) && state.HasSeal(next)) return state.GetSealModel(next);
				}
				return null;
			}
		}

		private HexInfo(Vector3Int position, WorldField field, bool revealed) {
			Position = position;
			Field = field;
			Revealed = revealed;
		}

		/// <summary>Look a hex up in the live game. Null outside the map or off the world map.</summary>
		public static HexInfo At(Vector3Int position) {
			if (!HexMap.Loaded) return null;
			var map = WorldMB.WorldMapService;
			if (!map.InBounds(position) || !map.FieldsMap.TryGetValue(position, out var field) || field == null) return null;
			return new HexInfo(position, field, map.IsRevealed(position, 1));
		}
	}

	/// <summary>
	/// What the cursor says about a world map hex: ordered pieces joined with commas, extendable
	/// the same way as <see cref="TileReadout"/>:
	///
	/// <c>HexReadout.Add("distance", 350, hex => ...);</c>
	/// </summary>
	public static class HexReadout {
		/// <summary>The order values of the core's pieces.</summary>
		public static class Order {
			public const int Unexplored = 100;
			public const int Biome = 200;
			public const int Kind = 300;
			public const int Coordinates = 900;
		}

		private static readonly ReadoutPieces<HexInfo> _pieces = new ReadoutPieces<HexInfo>("hex", h => !h.Revealed);

		/// <summary>Register a piece. See <see cref="ReadoutPieces{T}.Add"/>.</summary>
		public static void Add(string key, int order, Func<HexInfo, string> text,
			PieceVisibility visibility = PieceVisibility.Revealed, bool transient = false)
			=> _pieces.Add(key, order, text, visibility, transient);

		/// <summary>The readout of a hex, or null outside the map.</summary>
		public static string Describe(Vector3Int position) => _pieces.Describe(HexInfo.At(position));

		/// <summary>The readout of a hex already looked up.</summary>
		public static string Describe(HexInfo hex) => _pieces.Describe(hex);

		internal static void Clear() => _pieces.Clear();

		internal static void RegisterCorePieces() {
			Add("unexplored", Order.Unexplored, UnexploredText, PieceVisibility.Hidden);
			Add("biome", Order.Biome, h => h.Field.Biome.displayName.Text);
			Add("kind", Order.Kind, KindText);
			Add("coordinates", Order.Coordinates,
				h => MapSettings.HexCoordinates ? HexGeometry.Coordinates(h.Position) : null,
				PieceVisibility.Both, transient: true);
		}

		// Under fog a seal still shows. A modifier and an event show the same marker there, so
		// they are not told apart: both get the game's own name for it ("Point of Interest").
		private static string UnexploredText(HexInfo hex) {
			if (hex.HasSeal) return Loc.T("map.hex.unexplored.seal", new { seal = SealText(hex) });
			if (hex.HasModifier || hex.HasEvent)
				return Loc.T("map.hex.unexplored.object",
					new { name = Eremite.Services.TextsGatekeeper.GetText("WorldUI_FieldTooltip_HiddenObject_Header") });
			return Loc.T("map.hex.unexplored");
		}

		/// <summary>What a revealed hex is, beyond its biome: the first that applies of capital, town,
		/// seal, modifier, event, out of reach, and why it cannot be embarked on. Null for a hex the
		/// player can embark on.</summary>
		public static string KindText(HexInfo hex) {
			var map = WorldMB.WorldMapService;
			var state = MB.WorldStateService;
			if (map.IsCapital(hex.Position)) return Loc.T("map.hex.capital");
			if (map.IsCity(hex.Position)) return state.GetDisplayNameFor(hex.Position);
			if (hex.HasSeal) return SealText(hex);
			if (hex.HasModifier) return state.GetRevealedModifierModel(hex.Position).effect.DisplayName;
			if (hex.HasEvent) {
				var model = MB.Settings.GetWorldEvent(state.GetRevealedEvent(hex.Position).model);
				return Loc.T("map.hex.event", new { name = model.displayName.Text });
			}
			if (!map.IsRevealed(hex.Position)) return Loc.T("map.hex.unexplored");
			if (!map.HasAnyPathTo(hex.Field)) return Loc.T("map.hex.out_of_reach");
			if (map.CanBePicked(hex.Field)) return null;
			return RefusalText(hex);
		}

		/// <summary>The seal on or next to a hex: its name, and the fragments it takes to start.</summary>
		public static string SealText(HexInfo hex) {
			var seal = hex.NearbySeal;
			if (seal == null) return null;
			string text = Loc.T("map.hex.seal", new { name = seal.displayName.Text });
			if (seal.minFragmentsToStart > 0)
				text = Localization.Plurals.Text("map.hex.seal.fragments", seal.minFragmentsToStart, new { seal = text, count = seal.minFragmentsToStart });
			return text;
		}

		/// <summary>Why the game will not let the player settle on a hex with no event on it: the
		/// conditions of <c>WorldMapService.CanBePicked</c>, in the order a player can tell them.</summary>
		public static string WhyNotSettle(HexInfo hex) {
			var map = WorldMB.WorldMapService;
			if (!hex.Revealed) return Describe(hex);
			if (map.IsCity(hex.Position)) return Loc.T("map.hex.refused.city");
			if (hex.HasModifier) return Loc.T("map.hex.refused.modifier");
			// The last ring before the fog can be read but not settled, however far a caravan goes: the
			// game finds no path to it.
			if (!map.IsRevealed(hex.Position)) return Loc.T("map.hex.unexplored");
			if (!map.HasAnyPathTo(hex.Field)) return Loc.T("map.hex.out_of_reach");
			return RefusalText(hex);
		}

		/// <summary>Why the game will not let the player embark on a hex that is in reach
		/// (the conditions of <c>WorldMapService.IsRightTimeToPlay</c>).</summary>
		public static string RefusalText(HexInfo hex) {
			var reasons = new List<string>();
			if (WorldMB.WorldCalendarService.HasPlayedFinalGame()) reasons.Add(Loc.T("map.hex.refused.final_played"));
			if (hex.Field.IsSealedBiome()) {
				var seal = hex.NearbySeal;
				if (seal != null && !WorldMB.WorldSealsService.CanAffordSeal(seal))
					reasons.Add(Loc.T("map.hex.refused.fragments",
						new { need = seal.minFragmentsToStart, have = MB.WorldStateService.Cycle.sealFragments }));
			} else if (WorldMB.WorldCalendarService.IsStormAboutToCome()) {
				reasons.Add(Loc.T("map.hex.refused.storm"));
			}
			return reasons.Count == 0 ? Loc.T("map.hex.refused") : string.Join(", ", reasons);
		}
	}
}
