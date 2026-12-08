using System.Collections.Generic;
using Eremite;
using Eremite.Controller;
using Eremite.Services;
using UnityEngine;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The world map's scanner: its categories, its backend, and the hex cursor.
	///
	/// Categories, in spoken order:
	/// - Settlements: the capital and the towns of this cycle.
	/// - Biomes: every revealed hex a settlement could stand on, an item per biome; split into the
	///   hexes the player can embark on now and the rest.
	/// - World events.
	/// - Modifiers, positive and negative.
	/// - Seals (the game shows these through the fog).
	/// - Points of interest: the markers under the fog, which may be an event or a modifier.
	///
	/// A hex is a <see cref="ScanPos"/> of the x and z of the game's cube coordinates.
	/// </summary>
	internal sealed class WorldScanner: MapScanner {
		public const string Settlements = "settlements";
		public const string Biomes = "biomes";
		public const string Events = "events";
		public const string Modifiers = "modifiers";
		public const string Seals = "seals";
		public const string Unknown = "unknown";

		public const string Available = "available";
		public const string Unavailable = "unavailable";
		public const string Positive = "positive";
		public const string Negative = "negative";

		public override string Id => "worldmap";
		public override string MapName => Loc.T("map.world.name");
		public override bool Loaded => HexMap.Loaded;
		protected override object MapIdentity => HexMap.Loaded ? WorldController.Instance : null;
		protected override MapKeys Keys => HexMap.Keys;

		public static ScanPos Pos(Vector3Int cube) => new ScanPos(cube.x, cube.z);
		public static Vector3Int Cube(ScanPos position) => new Vector3Int(position.X, -position.X - position.Y, position.Y);

		public override ScanPos? Cursor => HexMap.Loaded ? Pos(HexMap.Cursor.Position) : (ScanPos?)null;

		protected override void MoveCursor(ScanPos position) => HexMap.Cursor.JumpTo(Cube(position), announce: false);
		protected override string Describe(ScanPos position) => HexReadout.Describe(Cube(position));
		protected override void PlaceLook(ScanPos position) => HexMap.SayLook(HexInfo.At(Cube(position)));

		protected override void PlaceDetails(ScanPos position, bool quick) {
			var hex = HexInfo.At(Cube(position));
			if (quick) HexMap.SayInfo(hex);
			else HexMap.OpenDetails(hex);
		}

		// The world map is a dozen hexes across: the Civ V mod's scale.
		protected override void BeepScale(out double panSteps, out double stepsPerSemitone) {
			panSteps = 12;
			stepsPerSemitone = 1;
		}

		protected override IScanGeometry CreateGeometry(ScanDirectionWords words) => new HexScanGeometry();

		protected override void BuildTaxonomy(ScanTaxonomy taxonomy) {
			taxonomy.Add(new ScanCategoryDef(Settlements, ScanLabel.Key("scanner.world.settlements")));
			taxonomy.Add(new ScanCategoryDef(Biomes, ScanLabel.Key("scanner.world.biomes")))
				.Sub(Available, ScanLabel.Key("scanner.world.biomes.available"))
				.Sub(Unavailable, ScanLabel.Key("scanner.world.biomes.unavailable"));
			taxonomy.Add(new ScanCategoryDef(Events, ScanLabel.Key("scanner.world.events")));
			taxonomy.Add(new ScanCategoryDef(Modifiers, ScanLabel.Key("scanner.world.modifiers")))
				.Sub(Positive, ScanLabel.Key("scanner.world.modifiers.positive"))
				.Sub(Negative, ScanLabel.Key("scanner.world.modifiers.negative"));
			taxonomy.Add(new ScanCategoryDef(Seals, ScanLabel.Key("scanner.world.seals")));
			taxonomy.Add(new ScanCategoryDef(Unknown, ScanLabel.Key("scanner.world.unknown")));
		}

		protected override IEnumerable<IScanBackend> CreateBackends() {
			yield return new WorldBackend();
		}
	}

	/// <summary>
	/// Everything on the world map. Each hex is one thing at most, by the same order the game's
	/// own hover tooltip decides what a hex is: under fog a seal or an unknown marker; otherwise
	/// capital or town, seal, modifier, event, and else its biome.
	///
	/// "Revealed" is the tooltip's test, which reaches one hex into the fog. The game's
	/// <c>GetRevealedEvent</c> and <c>GetRevealedModifier</c> make up a model for a hex that has
	/// none yet and save it, so they are only called for hexes that pass that test, where the game
	/// has called them already.
	/// </summary>
	internal sealed class WorldBackend: IScanBackend {
		public string Name => "worldmap";

		private struct Kind {
			public string Category;
			public string Sub;
			public string Name;
			/// <summary>Why the player cannot embark on a biome hex, or null.</summary>
			public string Reason;
		}

		private static Kind? Classify(Vector3Int position) {
			var map = WorldMB.WorldMapService;
			var state = MB.WorldStateService;
			if (!map.InBounds(position) || !map.FieldsMap.TryGetValue(position, out var field) || field == null) return null;
			bool revealed = map.IsRevealed(position, 1);

			if (state.HasSeal(position))
				return new Kind { Category = WorldScanner.Seals, Sub = ScanTaxonomy.All, Name = state.GetSealModel(position).displayName.Text };
			if (!revealed) {
				if (!state.HasModifier(position) && !state.HasEvent(position)) return null;
				return new Kind {
					Category = WorldScanner.Unknown, Sub = ScanTaxonomy.All,
					Name = TextsGatekeeper.GetText("WorldUI_FieldTooltip_HiddenObject_Header"),
				};
			}
			if (map.IsCapital(position)) {
				// The capital covers its hex and the ring around it: it is listed once, at its centre.
				if (position != Vector3Int.zero) return null;
				return new Kind { Category = WorldScanner.Settlements, Sub = ScanTaxonomy.All, Name = state.GetDisplayNameFor(position) };
			}
			if (map.IsCity(position))
				return new Kind { Category = WorldScanner.Settlements, Sub = ScanTaxonomy.All, Name = state.GetDisplayNameFor(position) };
			if (state.HasModifier(position)) {
				var effect = state.GetRevealedModifierModel(position).effect;
				return new Kind {
					Category = WorldScanner.Modifiers,
					Sub = effect.IsPositive ? WorldScanner.Positive : WorldScanner.Negative,
					Name = effect.DisplayName,
				};
			}
			if (state.HasEvent(position)) {
				var model = MB.Settings.GetWorldEvent(state.GetRevealedEvent(position).model);
				return new Kind { Category = WorldScanner.Events, Sub = ScanTaxonomy.All, Name = model.displayName.Text };
			}
			// A hex the player cannot embark on says why, as the cursor does there ("out of reach"),
			// so in "all" it is a different item from the same biome's hexes that can be picked.
			string biome = field.Biome.displayName.Text;
			if (map.CanBePicked(field))
				return new Kind { Category = WorldScanner.Biomes, Sub = WorldScanner.Available, Name = biome };
			return new Kind {
				Category = WorldScanner.Biomes, Sub = WorldScanner.Unavailable, Name = biome,
				Reason = HexReadout.KindText(HexInfo.At(position)),
			};
		}

		private static string NameOf(Kind kind)
			=> string.IsNullOrEmpty(kind.Reason) ? TextUtil.StripRichText(kind.Name)
				: Loc.T("scanner.world.biome.unavailable", new { biome = kind.Name, reason = kind.Reason });

		public IEnumerable<ScanEntry> Scan() {
			// Hundreds of hexes share a few names: each is put together once.
			var names = new Dictionary<string, string>();
			// The keys are copied: classifying a hex may make the game fill in a model.
			foreach (var position in new List<Vector3Int>(WorldMB.WorldMapService.FieldsMap.Keys)) {
				var kind = Classify(position);
				if (kind == null) continue;
				string parts = kind.Value.Name + "\n" + kind.Value.Reason;
				if (!names.TryGetValue(parts, out string name)) names[parts] = name = NameOf(kind.Value);
				yield return new ScanEntry {
					Backend = this,
					Position = WorldScanner.Pos(position),
					Category = kind.Value.Category,
					Subcategory = kind.Value.Sub,
					ItemName = name,
					Key = kind.Value.Category + ":" + position.x + ":" + position.z,
				};
			}
		}

		public bool Validate(ScanEntry entry, ScanPos? cursor) {
			var kind = Classify(WorldScanner.Cube(entry.Position));
			return kind != null && kind.Value.Category == entry.Category && kind.Value.Sub == entry.Subcategory;
		}

		public string FormatName(ScanEntry entry) {
			var kind = Classify(WorldScanner.Cube(entry.Position));
			return kind != null ? NameOf(kind.Value) : entry.ItemName;
		}
	}
}
