using System.Collections.Generic;
using Eremite;
using Eremite.Services;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The details of a world map hex (I or F1 on the map): what the game's hover tooltip for that
	/// hex shows a sighted player, by the same cases as <c>WorldMapTooltipsController</c>.
	///
	/// INTERIM: until the details renderers (src/UI/Tooltips) are merged, this speaks the tooltip's
	/// texts as one line. <see cref="Lines"/> is the only part that will change.
	/// </summary>
	public static class HexDetails {
		public static void Open(HexInfo hex) {
			if (hex == null) return;
			var lines = Lines(hex);
			Tts.Speak(lines.Count == 0 ? Loc.T("map.details.none") : string.Join(". ", lines), interrupt: true);
		}

		public static List<string> Lines(HexInfo hex) {
			var lines = new List<string>();
			var map = WorldMB.WorldMapService;
			var state = MB.WorldStateService;
			string biome = hex.Field.Biome.displayName.Text;

			if (!hex.Revealed) {
				if (hex.HasSeal) Seal(lines, hex);
				else if (hex.HasModifier || hex.HasEvent) {
					Add(lines, Game("WorldUI_FieldTooltip_HiddenObject_Header"));
					Add(lines, Game("WorldUI_FieldTooltip_HiddenObject_Desc"));
				} else Add(lines, HexReadout.Describe(hex));
			} else if (hex.IsCity || hex.IsCapital) {
				Add(lines, state.GetDisplayNameFor(hex.IsCapital ? UnityEngine.Vector3Int.zero : hex.Position));
				Add(lines, biome);
			} else if (hex.HasSeal) {
				Seal(lines, hex);
			} else if (hex.HasModifier) {
				var effect = state.GetRevealedModifierModel(hex.Position).effect;
				Add(lines, effect.DisplayName);
				Add(lines, effect.label != null ? effect.label.displayName.Text : null);
				Add(lines, effect.Description);
			} else if (hex.HasEvent) {
				if (!map.CanReachEvent(hex.Field)) {
					Add(lines, biome);
					Add(lines, Game("WorldUI_FieldTooltip_OutOfReach"));
				} else {
					Add(lines, MB.Settings.GetWorldEvent(state.GetRevealedEvent(hex.Position).model).displayName.Text);
					Add(lines, Game("WorldUI_FieldTooltip_EventsGeneric_Desc"));
				}
			} else if (!map.HasAnyPathTo(hex.Field)) {
				Add(lines, biome);
				Add(lines, Game("WorldUI_FieldTooltip_OutOfReach"));
			} else if (!map.CanBePicked(hex.Field)) {
				Add(lines, biome);
				Add(lines, HexReadout.RefusalText(hex));
			} else {
				Add(lines, biome);
				Add(lines, string.Format(Game("WorldUI_FieldTooltip_MinDifficulty"), map.GetMinDifficultyFor(hex.Field).GetDisplayName()));
				var effects = new List<string>();
				foreach (var effect in hex.Field.Biome.effects)
					if (effect != null) effects.Add(effect.DisplayName);
				foreach (string name in state.GetModifiersInfluencing(hex.Position))
					effects.Add(MB.Settings.GetModifier(name).effect.DisplayName);
				if (effects.Count > 0) Add(lines, string.Join(", ", effects));
			}
			return lines;
		}

		private static void Seal(List<string> lines, HexInfo hex) {
			var seal = hex.NearbySeal;
			if (seal == null) return;
			Add(lines, HexReadout.SealText(hex));
			Add(lines, Game("WorldUI_FieldTooltip_SealDesc"));
			Add(lines, string.Format(Game("WorldUI_FieldTooltip_Seal_Diff"), seal.difficulty.GetDisplayName()));
		}

		// A text of the game's own, in the player's language.
		private static string Game(string gameText) => TextsGatekeeper.GetText(gameText);

		private static void Add(List<string> lines, string text) {
			text = TextUtil.StripRichText(text);
			if (!string.IsNullOrWhiteSpace(text)) lines.Add(text.Trim().TrimEnd('.'));
		}
	}
}
