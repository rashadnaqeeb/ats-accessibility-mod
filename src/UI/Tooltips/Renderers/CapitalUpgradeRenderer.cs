using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Controller;
using Eremite.Model;
using Eremite.WorldMap;

namespace ATSAccessibility.UI.Tooltips.Renderers {
	/// <summary>
	/// A citadel upgrade, from a <see cref="CapitalUpgradeModel"/>. What the game's
	/// CapitalUpgradeTooltip shows (name, level, the rewards by name) and what the upgrades
	/// popup shows around it: the price as CapitalUpgradeSlot and CapitalUpgradePreview write
	/// it, the level the citadel must have (CapitalUpgradeLevelBadge), and whether it is
	/// unlocked or why it cannot be yet, as the preview's button says it. In the Queen's Hand
	/// Trial an upgrade has another name, a label in place of a level and another price, as
	/// IronmanUpgradeSlot and IronmanUpgradePreview show them. Each reward is a link.
	/// </summary>
	public sealed class CapitalUpgradeRenderer: DetailsRenderer<CapitalUpgradeModel> {
		private const string Level = "WorldUI_CapitalStructure_Level";
		private const string RequiredLevel = "WorldUI_CapitalPanel_RequredLevel";
		private const string Unlocked = "WorldUI_IronmanUpgradePopup_UnlockedHeader";
		private const string NotReached = "WorldUI_CapitalUpgradesPopup_Preview_BuyButton_Tooltip_NotReached";
		private const string CantAfford = "WorldUI_CapitalUpgradesPopup_Preview_BuyButton_Tooltip_CantAfford";

		protected override string Name(CapitalUpgradeModel upgrade) {
			if (MetaFacts.Ironman) {
				string name = SpeciesText.Of(upgrade.ironmanDisplayName);
				if (!GameData.IsMissing(TextUtil.StripRichText(name))) return name;
			}
			return upgrade.displayName.Text;
		}

		protected override void Render(CapitalUpgradeModel upgrade, DetailsDoc doc) {
			bool ironman = MetaFacts.Ironman;
			var structure = StructureOf(upgrade);
			if (ironman) {
				if (upgrade.ironmanLabel != null) doc.Line(upgrade.ironmanLabel.displayName.Text);
			} else if (structure != null) {
				doc.Line(GameData.Text(Level, Array.IndexOf(structure.upgrades, upgrade) + 1));
			}

			MetaRewards.Write(upgrade.rewards, doc, full: true);

			bool unlocked = MetaFacts.Ready && MB.MetaStateService.Capital.unlockedUpgrades.Contains(upgrade.Name);
			var price = Price(upgrade, ironman);
			// The price leaves the slot once the upgrade is bought.
			if (!unlocked)
				doc.List(Loc.T("tooltips.upgrade.price"), price,
					cost => GameData.Amount(cost.amount, cost.DisplayName), cost => cost.currency.good);
			if (!ironman && upgrade.requiredLevel > 0)
				doc.Line(GameData.Text(RequiredLevel, upgrade.requiredLevel));
			if (MetaFacts.Ready) State(upgrade, structure, unlocked, ironman, doc);
		}

		// Unlocked, or what the preview's button says: the reason it is disabled, or that it
		// can be pressed.
		private static void State(CapitalUpgradeModel upgrade, CapitalStructureModel structure, bool unlocked, bool ironman, DetailsDoc doc) {
			if (!upgrade.HasAccessTo()) {
				doc.Text(MB.DLCsService.GetLockedDescText(upgrade.dlc));
				return;
			}
			if (unlocked) {
				doc.Line(GameData.Text(Unlocked));
				return;
			}
			if (ironman) {
				doc.Line(MB.IronmanService.CanAfford(upgrade) ? Loc.T("tooltips.upgrade.can_unlock") : GameData.Text(CantAfford));
				return;
			}
			// Whether the earlier upgrades of its building are bought is the citadel's to say,
			// and its service lives with the world map.
			var world = WorldController.Instance;
			if (structure == null || world == null || world.WorldServices == null || !world.WorldServices.Loaded) return;
			if (!WorldMB.CapitalService.IsReached(structure, upgrade)) doc.Line(GameData.Text(NotReached));
			else if (!MB.MetaEconomyService.Have(upgrade.price)) doc.Line(GameData.Text(CantAfford));
			else doc.Line(Loc.T("tooltips.upgrade.can_unlock"));
		}

		// The price in the mode being played, without entries the game left empty.
		private static List<MetaCurrencyRef> Price(CapitalUpgradeModel upgrade, bool ironman) {
			var price = new List<MetaCurrencyRef>();
			var costs = ironman ? upgrade.ironmanPrice : upgrade.price;
			if (costs == null) return price;
			foreach (var cost in costs)
				if (cost != null && cost.currency != null && cost.currency.good != null) price.Add(cost);
			return price;
		}

		// The citadel building the upgrade belongs to: its place there is its level.
		private static CapitalStructureModel StructureOf(CapitalUpgradeModel upgrade) {
			var structures = GameData.Settings?.capitalStructures;
			if (structures == null) return null;
			foreach (var structure in structures)
				if (structure != null && structure.upgrades != null && Array.IndexOf(structure.upgrades, upgrade) >= 0)
					return structure;
			return null;
		}
	}
}

#if DEBUG
namespace ATSAccessibility.UI.Tooltips {
	using Eremite.WorldMap;

	public static partial class DetailsDev {
		/// <summary>The citadel upgrade with this model name, or the first whose model name or
		/// display name contains the text.</summary>
		public static CapitalUpgradeModel CapitalUpgrade(string name) =>
			FindEffectKind(GameData.Settings.capitalUpgrades, name, upgrade => upgrade.displayName.Text);

		/// <summary>The model names of the citadel's upgrades by building, one a line, to pick
		/// names for <see cref="CapitalUpgrade"/>.</summary>
		public static string CapitalUpgrades() {
			var text = new System.Text.StringBuilder();
			foreach (var structure in GameData.Settings.capitalStructures) {
				if (structure == null || structure.upgrades == null) continue;
				text.Append(structure.Name).Append('\n');
				foreach (var upgrade in structure.upgrades)
					if (upgrade != null) text.Append("    ").Append(upgrade.Name).Append('\n');
			}
			return text.ToString();
		}
	}
}
#endif
