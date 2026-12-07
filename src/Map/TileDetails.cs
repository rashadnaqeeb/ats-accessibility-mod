using System.Collections.Generic;
using System.Linq;
using Eremite;
using Eremite.Buildings;
using Eremite.MapObjects;
using Eremite.Model;
using Eremite.Services;

namespace ATSAccessibility.Map {
	/// <summary>
	/// The details of what is on a settlement tile (I or F1 on the map): what the game's hover
	/// tooltip for that object shows a sighted player.
	///
	/// INTERIM: until the details renderers (src/UI/Tooltips) are merged, this speaks the tooltip's
	/// texts as one line. <see cref="Lines"/> is the only part that will change: it becomes a call
	/// into the renderer for the object's kind, opened as lines to arrow through.
	/// </summary>
	public static class TileDetails {
		/// <summary>Speak the details of a tile.</summary>
		public static void Open(TileInfo tile) {
			if (tile == null) return;
			var lines = Lines(tile);
			SettlementMap.Speak(lines.Count == 0 ? Loc.T("map.details.none") : string.Join(". ", lines));
		}

		/// <summary>The details of a tile as lines, texts from the game passed through.</summary>
		public static List<string> Lines(TileInfo tile) {
			var lines = new List<string>();
			if (tile.Hidden) {
				Add(lines, TileReadout.Describe(tile, includeTransient: false));
				return lines;
			}
			switch (tile.Object) {
				case Building building:
					Add(lines, TileReadout.ObjectText(tile));
					Add(lines, building.BuildingModel.category != null ? building.BuildingModel.category.displayName.Text : null);
					Add(lines, building.BuildingModel.Description);
					break;
				case NaturalResource resource:
					Add(lines, TileReadout.ObjectText(tile));
					Add(lines, Charges("GameUI_ResourceTooltip_Charges", resource.State.chargesLeft, resource.Model.charges));
					Add(lines, resource.Model.description.Text);
					break;
				case ResourceDeposit deposit:
					Add(lines, deposit.Model.displayName.Text);
					Add(lines, Charges("GameUI_ResourceTooltip_Charges", deposit.State.chargesLeft, deposit.State.maxCharges));
					Add(lines, deposit.Model.Description);
					break;
				case Ore ore:
					Add(lines, ore.Model.displayName.Text);
					Add(lines, Charges("GameUI_ResourceTooltip_BaseCharges", ore.State.mainCharges.Sum(), ore.Model.mainCharges.Sum()));
					Add(lines, ore.Model.description.Text);
					break;
				case Spring spring:
					Add(lines, spring.Model.displayName.Text);
					Add(lines, spring.Model.description.Text);
					break;
				case Lake lake:
					Add(lines, lake.Model.displayName.Text);
					Add(lines, Charges("GameUI_ResourceTooltip_Charges", lake.State.chargesLeft, lake.State.maxCharges));
					Add(lines, lake.Model.Description);
					break;
				default:
					// Bare ground: the game has a tooltip for fertile soil only.
					if (tile.Field.Type == FieldType.Grass) {
						var config = MB.Settings.tooltipsConfig.grassConfig;
						Add(lines, config.header.Text);
						Add(lines, config.description.Text);
					}
					break;
			}
			return lines;
		}

		// The game's own "Charges: 3/10" line, in the player's language.
		private static string Charges(string gameText, int left, int max)
			=> string.Format(TextsGatekeeper.GetText(gameText), left, max);

		private static void Add(List<string> lines, string text) {
			text = TextUtil.StripRichText(text);
			if (!string.IsNullOrWhiteSpace(text)) lines.Add(text.Trim().TrimEnd('.'));
		}
	}
}
