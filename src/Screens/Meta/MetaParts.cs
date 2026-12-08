using System;
using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Screens.WorldMap;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.Model.Meta;
using Eremite.Narration.UI;
using Eremite.View.HUD;
using Eremite.View.HUD.Result;
using Eremite.View.Popups;
using Eremite.WorldMap;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.CustomGames;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// What the capital and meta screens share: the words for the citadel's currencies and for a
	/// meta reward, and the preview panel both upgrade popups show beside their upgrades.
	/// </summary>
	internal static class MetaParts {
		/// <summary>The currencies of the shown slots, as a spoken list.</summary>
		public static string Currencies(IEnumerable<MetaCurrencySlot> slots)
			=> Spoken.Join(slots.Where(GraphBuilderControls.Shown).Select(slot => WorldParts.Currency(slot.currency)));

		/// <summary>The strip the game puts on top of the citadel's popups and of the daily and
		/// training expeditions (the content's "World Map Top Menu" child, no field holds it): the
		/// buttons that open each of those windows in place of this one, then the currencies.</summary>
		/// <typeparam name="TOwn">The class of the strip's button for this window itself. It reads
		/// "selected" and Enter on it does nothing: in the game a click there shows the window
		/// again from scratch, which wipes a training expedition's settings.</typeparam>
		public static void TopMenu<TOwn>(this GraphBuilder b, Popup popup) where TOwn : Component {
			var menu = popup.content.Find("World Map Top Menu");
			if (menu == null) return;
			b.BeginStop("windows");
			Windows(b, new ViewReader(b).On<TOwn>(own => b.Line(own).With(GraphNodes.SelectedPart(() => true)))).Read(menu);
			Owned(b);
		}

		/// <summary>Teaches a reader the buttons that open the citadel's windows: each with the mark
		/// the game hangs on it, and a locked one refusing with the reason in its tooltip. The
		/// currency bar is left out: its slots show bare numbers.</summary>
		public static ViewReader Windows(GraphBuilder b, ViewReader reader) => reader
			.On<WorldCurrenciesBar>(_ => { })
			.On<CapitalUpgradesPopupButton>(o => b.Button(o.button).WithValue(() => Mark(o.indicator, "meta.citadel.upgrades")))
			.On<CapitalGoalsButton>(o => Window(b, o.button, o.GetTooltipDesc, () => Mark(o.amountCounter, "meta.citadel.deeds")))
			.On<HomePopupButton>(o => Window(b, o.button, o.GetTooltipDesc, () => o.topicsMarker.activeSelf ? Loc.T("meta.citadel.home") : null))
			.On<CustomGamePopupButton>(o => Window(b, o.button, o.GetTooltipDesc))
			.On<DailyChallengePopupButton>(o => Window(b, o.button, o.GetTooltipDesc));

		private static void Window(GraphBuilder b, Button button, Func<string> locked, Func<string> mark = null)
			=> b.Button(button).WithValue(mark ?? (() => null)).WithRefusal(() => button.interactable ? null : locked());

		// The number on a button, with what it counts. An ironman profile's mark on the upgrades is
		// an exclamation mark, which counts nothing.
		private static string Mark(TMP_Text number, string labelKey) {
			if (!GraphBuilderControls.Shown(number)) return null;
			return int.TryParse(number.text, out int count) ? Loc.T(labelKey, new { count }) : Loc.T("meta.citadel.affordable");
		}

		/// <summary>What the player owns of each currency, one line each, as the game's currency bar
		/// over the world map shows them.</summary>
		public static void Owned(GraphBuilder b) {
			b.BeginStop("owned").PushContext(Loc.T("meta.owned"), Loc.T("common.role.list"));
			foreach (var currency in MB.Settings.metaCurrencies)
				b.Line("owned:" + currency.Name, () => GameData.Amount(MB.MetaEconomyService.GetAmount(currency), currency.DisplayName))
					.WithDetails(Details.Of(currency.good));
			b.PopContext();
		}

		/// <summary>A meta reward with the amount the game writes on its icon: "5 Food Stockpiles"
		/// for a number of something, as on the reward's page, else "Queen's Patience: -2%".</summary>
		public static string Reward(MetaRewardModel reward) {
			if (reward == null) return null;
			string said = MetaRewards.Said(reward);
			string amount = reward is CurrencyMetaRewardModel || reward is ExpMetaRewardModel ? null : reward.GetAmountText();
			return string.IsNullOrWhiteSpace(amount) ? said : Loc.T("tooltips.fact", new { label = said, value = amount });
		}

		/// <summary>A reward slot of the level up and rewards popups as a line.</summary>
		public static void Reward(this GraphBuilder b, MetaRewardSlot slot)
			=> b.Line(slot, () => Reward(slot.model)).WithThing(() => slot.model);

		/// <summary>"rewards: 6", for the shown slots of a reward popup. Null for none.</summary>
		public static string Count(IEnumerable<MetaRewardSlot> slots) {
			int count = slots.Count(GraphBuilderControls.Shown);
			return count > 0 ? Loc.T("meta.rewards.count", new { count }) : null;
		}

		/// <summary>The slot of both reward popups that stands for new upgrades to buy: a picture.</summary>
		public static NodeVtable NewUpgrades(this GraphBuilder b, ProgressionSlot slot)
			=> b.Line(slot, () => Loc.T("meta.rewards.upgrades")).WithControlDetails(slot);

		/// <summary>An upgrade's rewards and what they do: what the upgrade is, since the game shows an
		/// upgrade as an icon. Last first: the game begins each with the small bonus that every
		/// upgrade of a structure shares.</summary>
		public static string Rewards(CapitalUpgradeModel upgrade) => Spoken.Join(upgrade.rewards.Reverse().Select(Full));

		// The amount is in the sentence that says what the reward does.
		private static string Full(MetaRewardModel reward) {
			string does = Details.DoesOf(reward);
			return does == null ? Reward(reward) : Spoken.Join(MetaRewards.Said(reward), does);
		}

		/// <summary>The preview panel: the picked upgrade's name, its rewards with their
		/// descriptions, its price and the Buy button. Present only while an upgrade is picked.
		/// After buying, focus goes to what <paramref name="after"/> gives for the bought upgrade:
		/// its own button, which the player has heard and is not read again, or another one.</summary>
		public static void Preview(GraphBuilder b, CapitalUpgradePreview preview, Func<CapitalUpgradeModel, (Component button, bool same)> after) {
			if (preview == null || !GraphBuilderControls.Shown(preview.mainContent.transform)) return;
			b.BeginStop("preview");
			b.Text(preview.nameText);
			foreach (var slot in preview.rewardsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.StartRow();
				b.Line(slot, () => Spoken.Join(new[] { slot.nameText.text, slot.label != null ? slot.label.text : null, slot.descText.text })).WithThing(() => slot.model);
				b.Button(slot.interactButton, () => ControlLabels.Of(slot.interactButton) ?? Loc.T("meta.encyclopedia"));
				b.EndRow();
			}
			b.Button(preview.unlockButton, () => preview.unlockButtonText.text)
				.WithValue(() => Currencies(preview.priceSlots))
				.Pressing(preview.unlockButton, () => {
					var (button, same) = after(preview.model);
					Focus(button, quiet: same);
				})
				.WithResult(() => preview.nameText.text, name => Loc.T("meta.upgrades.bought", new { name }))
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
		public static void Focus(Component control, bool quiet = false) {
			if (control != null) UI.Navigation.FocusNode(ControlNodes.Id(control), quiet);
		}

		/// <summary>A difficulty picker. What a difficulty adds, which the game writes under the
		/// picker for the one picked, is its description, here and in the list of options; Space on
		/// an option gives the difficulty's page.</summary>
		public static NodeVtable Difficulty(this GraphBuilder b, Eremite.WorldMap.UI.DifficultyPicker picker, Func<string> label) {
			DifficultyModel At(int index) => picker.GetDifficulties()[index];
			// A locked one shows only that it is.
			bool Open(int index) => picker.GetDisplayNameFor(At(index)) == At(index).GetDisplayName();
			return b.Add(picker.dropdown, () => {
				var node = ControlNodes.Dropdown(picker.dropdown, label,
					about: index => !Open(index) ? null : At(index).modifiers.Length == 0
						? GameData.Text("WorldUI_FieldPanel_Difficulty_NoModifiers") : At(index).modifiers.Last().shortDesc.Text,
					details: index => { if (Open(index)) Details.Open(UI.Tooltips.Renderers.DifficultyDetails.In(picker, At(index))); });
				node.WithDetails(Details.Of(() => UI.Tooltips.Renderers.DifficultyDetails.In(picker, picker.difficulty)));
				return node.With(GraphNodes.TooltipPart(() => picker.modifierText.text));
			});
		}

		/// <summary>"positive" or "negative", which the game shows as the colour of a frame.</summary>
		public static string Polarity(bool positive) => Loc.T(positive ? "meta.positive" : "meta.negative");
	}
}
