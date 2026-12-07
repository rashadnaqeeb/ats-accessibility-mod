using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Model;
using Eremite.Model.Meta;
using Eremite.View.HUD;
using Eremite.WorldMap;
using Eremite.WorldMap.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// What the capital and meta screens share: the words for the citadel's currencies and for a
	/// meta reward, and the preview panel both upgrade popups show beside their upgrades.
	/// </summary>
	internal static class MetaParts {
		/// <summary>"10 Food Stockpiles": a currency slot with its amount.</summary>
		public static string Currency(MetaCurrencySlot slot)
			=> GameData.Amount(slot.currency.amount, MB.Settings.GetMetaCurrency(slot.currency.name).DisplayName);

		/// <summary>The currencies of the shown slots, as a spoken list.</summary>
		public static string Currencies(IEnumerable<MetaCurrencySlot> slots)
			=> Spoken.Join(slots.Where(GraphBuilderControls.Shown).Select(Currency));

		/// <summary>A price as the model holds it, for a line whose slot does not show it.</summary>
		public static string Price(MetaCurrencyRef[] price)
			=> Spoken.Join(price.Select(p => GameData.Amount(p.amount, p.currency.DisplayName)));

		/// <summary>What the player owns of each currency, one line each, as the game's currency bar
		/// over the world map shows them.</summary>
		public static void Owned(GraphBuilder b) {
			b.BeginStop("owned").PushContext(Loc.T("meta.owned"), Loc.T("common.role.list"));
			foreach (var currency in MB.Settings.metaCurrencies)
				b.Line("owned:" + currency.Name, () => GameData.Amount(MB.MetaEconomyService.GetAmount(currency), currency.DisplayName))
					.WithDetails(Details.Of(currency.good));
			b.PopContext();
		}

		/// <summary>A meta reward's name with the amount the game writes on its icon.</summary>
		public static string Reward(MetaRewardModel reward)
			=> reward == null ? null : Spoken.Join(reward.DisplayName, reward.GetAmountText());

		/// <summary>A reward slot of the level up and rewards popups as a line.</summary>
		public static void Reward(this GraphBuilder b, MetaRewardSlot slot)
			=> b.Line(slot, () => Reward(slot.model)).WithDetails(Details.Of(() => slot.model));

		/// <summary>The names of an upgrade's rewards: what the upgrade is, since the game shows an
		/// upgrade as an icon.</summary>
		public static string Rewards(CapitalUpgradeModel upgrade) => Spoken.Join(upgrade.rewards.Select(Reward));

		/// <summary>The preview panel: the picked upgrade's name, its rewards with their
		/// descriptions, its price and the Buy button. Present only while an upgrade is picked.
		/// After buying, focus goes to what <paramref name="after"/> gives for the bought upgrade.</summary>
		public static void Preview(GraphBuilder b, CapitalUpgradePreview preview, Func<CapitalUpgradeModel, Component> after) {
			if (preview == null || !GraphBuilderControls.Shown(preview.mainContent.transform)) return;
			b.BeginStop("preview");
			b.Text(preview.nameText);
			foreach (var slot in preview.rewardsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.StartRow();
				b.Line(slot, () => Spoken.Join(slot.nameText.text, slot.descText.text)).WithDetails(Details.Of(() => slot.model));
				b.Button(slot.interactButton, () => ControlLabels.Of(slot.interactButton) ?? Loc.T("meta.encyclopedia"));
				b.EndRow();
			}
			b.Button(preview.unlockButton, () => preview.unlockButtonText.text)
				.WithValue(() => Currencies(preview.priceSlots))
				.Pressing(preview.unlockButton, () => Focus(after(preview.model)))
				.WithResult(() => Rewards(preview.model), name => Loc.T("meta.upgrades.bought", new { name }))
				.WithRefusal(() => Refusal(preview));
		}

		// What the greyed Buy button's tooltip says. The game's own method asks about the upgrade's
		// structure, which an ironman pick has none of; there the only reason is the price.
		private static string Refusal(CapitalUpgradePreview preview) => preview.structure == null
			? GameData.Text("WorldUI_CapitalUpgradesPopup_Preview_BuyButton_Tooltip_CantAfford")
			: preview.GetLockedButtonDesc();

		/// <summary>Make Enter on an upgrade pick it (the game shows it in the preview panel) and
		/// move to the Buy button, or to the first reward of an upgrade already owned.</summary>
		public static NodeVtable Previewing(this NodeVtable node, Component button, CapitalUpgradePreview preview)
			=> node.Pressing(button, () => {
				if (preview == null) return;
				Focus(GraphBuilderControls.Shown(preview.unlockButton) ? (Component)preview.unlockButton
					: preview.rewardsSlots.FirstOrDefault(GraphBuilderControls.Shown));
			});

		/// <summary>Make Enter on a node click this control and then, when the control took the
		/// click, do something more: move focus to what the click brought up.</summary>
		public static NodeVtable Pressing(this NodeVtable node, Component control, Action then) {
			node.OnActivate = () => {
				if (Press.Left(control)) then();
				else ControlNodes.Refuse();
			};
			return node;
		}

		/// <summary>Move focus to the node over this control, or leave it when there is none.</summary>
		public static void Focus(Component control) {
			if (control != null) Navigation.FocusNode(ControlNodes.Id(control));
		}

		/// <summary>"positive" or "negative", which the game shows as the colour of a frame.</summary>
		public static string Polarity(bool positive) => Loc.T(positive ? "meta.positive" : "meta.negative");
	}
}
