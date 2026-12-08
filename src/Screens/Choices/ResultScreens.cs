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
	/// follow as lines, then its OK button. Space on a good or an effect gives its page. Right of
	/// an effect is its preview button, where the game shows one.
	/// </summary>
	public sealed class RewardsPackScreen: PopupScreen<RewardsPackPopup> {
		public RewardsPackScreen() : base(title: p => p.header, close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, RewardsPackPopup popup) {
			b.Text(popup.desc);
			b.Text(popup.rewardsHeader);
			foreach (var slot in popup.goodsSlots) b.Good(slot);
			foreach (var slot in popup.effectsSlots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.StartRow();
				b.Effect(slot);
				b.Button(slot.interactionButton, () => ControlLabels.Of(slot.interactionButton) ?? Loc.T("choices.encyclopedia"));
				b.EndRow();
			}
			b.Close(popup.hideButton);
		}
	}

	/// <summary>
	/// The end of a settlement (the game's GameResultPopup): won or lost. The header is the
	/// screen's name. Tab stops, in the popup's own order:
	///
	/// - the verdict, the level and experience gained, the rewards and the deeds completed, which
	///   the game adds one by one over a few seconds;
	/// - the tabs of the right-hand panel (score, statistics, the world event), where the game
	///   shows it, and after them the shown tab's page;
	/// - the buttons: the way back to the world map and, where the game allows playing on,
	///   Continue.
	///
	/// The game lets nobody leave this popup except by one of those buttons, so Escape does
	/// nothing here.
	/// </summary>
	public sealed class GameResultScreen: PopupScreen<GameResultPopup> {
		public GameResultScreen() : base(title: p => p.headerText) { }

		protected override Component CloseControl(GameResultPopup popup) => null;

		// The game opens the level-up popups over this one, one after the other. A player still on the
		// verdict when one comes has heard it: coming back, focus moves on to the level, and the
		// verdict is not read again after each.
		private bool _heardVerdict;

		public override void OnUnfocus() {
			base.OnUnfocus();
			_heardVerdict = View != null && PopupScreens.Top is MetaLevelUpPopup
				&& TextId(View.descText).Equals((UI.Navigation.Active as UI.GraphNavigator)?.FocusedNodeId);
		}

		public override void OnUpdate() {
			base.OnUpdate();
			if (!_heardVerdict || View == null) return;
			_heardVerdict = false;
			UI.Navigation.FocusNode(TextId(View.progressionPanel.levelText));
		}

		// The identity GraphBuilderControls.Text gives a text's line.
		private static UI.Graph.ControlId TextId(TMPro.TMP_Text text) => UI.Graph.ControlId.Referenced(text, "text:" + text.GetInstanceID());

		protected override void Build(GraphBuilder b, GameResultPopup popup) {
			b.BeginStop("result");
			Slots(b, popup).Read(popup.progressionPanel.transform);

			// Absent in a tutorial settlement.
			var right = popup.GetComponentInChildren<GameResultTabsPanel>(false);
			if (right != null) {
				var tabs = right.tabsPanel;
				b.BeginStop("tabs");
				foreach (var tab in tabs.tabs) b.Tab(tab, tabs);
				// The pages are siblings of the tabs; the game keeps only the picked one active.
				b.BeginStop("page");
				Slots(b, popup).Skip(tabs).Read(right.transform);
			}

			b.BeginStop("buttons");
			b.Button(popup.menuButton);
			b.Button(popup.continueButton);
		}

		// The reader, taught the slot classes of this popup: each is one line.
		private ViewReader Slots(GraphBuilder b, GameResultPopup popup) => Reader(b, popup)
			// A score line: what was counted and the points it gave; its page says how.
			.On<ScoreSlot>(slot => b.Line(slot, () => Spoken.Join(new[] { slot.label.text, slot.score.text }))
				.WithDetails(Details.OfText(() => slot.label.text, () => slot.data?.tooltip)))
			// A group header of the statistics page.
			.On<LabelCategory>(category => b.Line(category, () => category.text.text))
			.On<LabelValueSlot>(slot => b.Line(slot, () => Spoken.Join(new[] { slot.label.text, slot.value.text })))
			.On<GoalProgressionSlot>(slot => b.Line(slot, () => slot.amountText.text)
				.WithDetails(Details.OfText(() => slot.model.displayName.Text, () => slot.model.Description)))
			.On<MetaRewardProgressionSlot>(slot => b.Line(slot, () => slot.amountText.text)
				.WithDetails(Details.OfText(() => slot.model.DisplayName, () => slot.model.Description)))
			.On<MetaCurrencySlot>(slot => b.Line(slot, () => Currency(slot))
				.WithDetails(Details.Of(() => MB.Settings.GetMetaCurrency(slot.currency.name).good)))
			.On<SealFragmentsSlot>(slot => b.Line(slot, () => Loc.T("choices.result.seal_fragments", new { amount = slot.counter.text }))
				.WithDetails(Details.OfControl(slot)));

		private static string Currency(MetaCurrencySlot slot)
			=> GameData.Amount(slot.currency.amount, MB.Settings.GetMetaCurrency(slot.currency.name).DisplayName);
	}
}
