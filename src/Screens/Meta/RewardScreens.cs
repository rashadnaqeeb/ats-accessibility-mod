using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.View.HUD;
using Eremite.WorldMap.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// A new citadel level at the end of a settlement (the game's MetaLevelUpPopup): the level is
	/// the screen's name, then what it unlocked, then Close. The game adds the rewards one by one
	/// and shows Close after the last.
	/// </summary>
	public sealed class LevelUpScreen: PopupScreen<MetaLevelUpPopup> {
		public LevelUpScreen() : base(title: p => p.levelText, close: p => p.closeButton) { }

		protected override void Build(GraphBuilder b, MetaLevelUpPopup popup) {
			b.Line(popup.upgradesSlot);
			foreach (var slot in popup.rewardsSlots) b.Reward(slot);
			b.Close(popup.closeButton);
		}
	}

	/// <summary>
	/// Experience and rewards granted in the citadel, for deeds mostly (the game's
	/// MetaRewardsPopup): the experience gained, the level and its progress, what was unlocked,
	/// then Close. The game counts the progress up and adds the rewards one by one, so neither is
	/// spoken by itself.
	/// </summary>
	public sealed class RewardsScreen: PopupScreen<MetaRewardsPopup> {
		public RewardsScreen() : base(titleKey: "meta.rewards.title", close: p => p.closeButton) { }

		protected override void Build(GraphBuilder b, MetaRewardsPopup popup) {
			b.Text(popup.gainedExpText);
			b.Line(popup.levelText, () => Spoken.Join(popup.levelText.text,
				GraphBuilderControls.Shown(popup.expText) ? popup.expText.text : null));
			b.Line(popup.upgradesSlot);
			foreach (var slot in popup.rewardsSlots) b.Reward(slot);
			b.Close(popup.closeButton);
		}
	}

	/// <summary>
	/// The end of a Queen's Hand trial, won or lost (the game's IronmanResultPopup): the verdict,
	/// the statistics, the upgrades the trial had, and the button back to the main menu, which is
	/// the only way out.
	/// </summary>
	public sealed class IronmanResultScreen: PopupScreen<IronmanResultPopup> {
		public IronmanResultScreen() : base(title: p => p.header) { }

		protected override Component CloseControl(IronmanResultPopup popup) => null;

		protected override void Build(GraphBuilder b, IronmanResultPopup popup) {
			b.BeginStop("result");
			b.Text(popup.desc);
			foreach (var slot in popup.statSlots) b.Line(slot, () => Spoken.Join(slot.label.text, slot.value.text));
			b.BeginStop("upgrades").PushContext(Loc.T("meta.ironman.unlocked"), Loc.T("common.role.list"));
			foreach (var slot in popup.unlocksSlots)
				b.Line(slot, () => Spoken.Join(slot.model.ironmanDisplayName.Text, MetaParts.Rewards(slot.model)))
					.WithDetails(Details.Of(() => slot.model));
			b.PopContext();
			b.BeginStop("buttons");
			b.Button(popup.button);
		}
	}
}
