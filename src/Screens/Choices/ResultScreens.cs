using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD;
using Eremite.View.HUD.Result;
using Eremite.View.HUD.Rewards;
using Eremite.View.UI;
using Eremite.WorldMap.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The rewards pack popup (the game's RewardsPackPopup): what an event has just granted. The
	/// popup's header is the screen's name; its text, each good with its amount and each effect
	/// follow as lines, then its one button. Space on a good or an effect gives its page.
	/// </summary>
	public sealed class RewardsPackScreen: PopupScreen<RewardsPackPopup> {
		public RewardsPackScreen() : base(title: p => p.header, close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, RewardsPackPopup popup) {
			Reader(b, popup)
				.On<GoodSlot>(slot => b.Good(slot))
				.On<EffectSlot>(slot => b.Effect(slot))
				.Read(Content(popup));
		}
	}

	/// <summary>
	/// The end of a settlement (the game's GameResultPopup): won or lost. The header is the
	/// screen's name. The first Tab stop is everything the popup shows: the verdict, the score
	/// or the world event's outcome (two tabs, when the game shows both), the experience gained,
	/// the deeds completed and the rewards, which the game adds one by one over a few seconds.
	/// The second is its buttons: Continue, where the game allows playing on, and the way back
	/// to the world map.
	///
	/// The game lets nobody leave this popup except by one of those buttons, so Escape does
	/// nothing here.
	/// </summary>
	public sealed class GameResultScreen: PopupScreen<GameResultPopup> {
		public GameResultScreen() : base(title: p => p.headerText) { }

		protected override Component CloseControl(GameResultPopup popup) => null;

		protected override void Build(GraphBuilder b, GameResultPopup popup) {
			var tabs = popup.GetComponentInChildren<AnimatedTabsPanel>(false);
			b.BeginStop("result");
			Reader(b, popup)
				.Skip(popup.menuButton, popup.continueButton, popup.decisionPopup)
				.On<AnimatedTab>(tab => b.Tab(tab, tabs))
				// A score line: what was counted and the points it gave; its page says how.
				.On<ScoreSlot>(slot => b.LineOf(slot, () => ChoiceParts.Join(new[] { slot.label.text, slot.score.text }))
					.WithDetails(Details.OfText(() => slot.label.text, () => slot.data?.tooltip)))
				.On<LabelValueSlot>(slot => b.LineOf(slot, () => ChoiceParts.Join(new[] { slot.label.text, slot.value.text })))
				.On<GoalProgressionSlot>(slot => b.LineOf(slot, () => slot.amountText.text)
					.WithDetails(Details.OfText(() => slot.model.displayName.Text, () => slot.model.Description)))
				.On<MetaRewardProgressionSlot>(slot => b.LineOf(slot, () => slot.amountText.text)
					.WithDetails(Details.OfText(() => slot.model.DisplayName, () => slot.model.Description)))
				.On<MetaCurrencySlot>(slot => b.LineOf(slot, () => Currency(slot))
					.WithDetails(Details.Of(() => MB.Settings.GetMetaCurrency(slot.currency.name).good)))
				.On<SealFragmentsSlot>(slot => b.LineOf(slot, () => Loc.T("choices.result.seal_fragments", new { amount = slot.counter.text })))
				.Read(Content(popup));

			b.BeginStop("buttons");
			b.Button(popup.continueButton);
			b.Button(popup.menuButton);
		}

		private static string Currency(MetaCurrencySlot slot)
			=> GameData.Amount(slot.currency.amount, MB.Settings.GetMetaCurrency(slot.currency.name).DisplayName);
	}
}
