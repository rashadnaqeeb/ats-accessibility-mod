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
	/// the screen's name, then what it unlocked, then Close. One popup object serves each level in
	/// turn, so the screen starts afresh with each.
	///
	/// The game opens the popup empty, adds the rewards one by one, half a second apart, and shows
	/// Close after the last. The screen waits for none of it: focus lands on the first line as soon
	/// as there is one, the rest can be read as it comes, and Close is the last line once it
	/// exists. Before that Escape is refused. A player still on the first line when the last
	/// reward has come hears how many there are.
	/// </summary>
	public sealed class LevelUpScreen: PopupScreen<MetaLevelUpPopup> {
		public LevelUpScreen() : base(title: p => p.levelText, close: p => p.closeButton) { }

		// Each request brings its own task.
		protected override object Subject(MetaLevelUpPopup popup) => popup.task;

		protected override void Build(GraphBuilder b, MetaLevelUpPopup popup) {
			b.NewUpgrades(popup.upgradesSlot)
				.WithValue(() => popup.closeButton.gameObject.activeSelf ? MetaParts.Count(popup.rewardsSlots) : null);
			foreach (var slot in popup.rewardsSlots) b.Reward(slot);
			b.Close(popup.closeButton);
		}
	}

	/// <summary>
	/// Experience and rewards granted on the world map and in the city, for deeds mostly (the
	/// game's MetaRewardsPopup): the experience gained, the level and its progress, what was
	/// unlocked, then Close.
	///
	/// The game opens it by itself the moment anything is due, also right after loading and also
	/// while it is already up, when it fills it again from the start: the screen then starts
	/// afresh too. It adds the rewards one by one and counts the experience up, and shows Close
	/// before the rewards of new levels. The screen waits for none of it. A player still on the
	/// first line hears each new level, and at the end how many rewards there are.
	/// </summary>
	public sealed class RewardsScreen: PopupScreen<MetaRewardsPopup> {
		public RewardsScreen() : base(close: p => p.closeButton) { }

		// The game copies the player's level anew each time it fills the popup, and counts the copy up.
		protected override object Subject(MetaRewardsPopup popup) => popup.cachedState;

		protected override void Build(GraphBuilder b, MetaRewardsPopup popup) {
			b.Text(popup.gainedExpText)
				.WithValue(() => popup.levelText.text)
				.WithValue(() => Done(popup) ? MetaParts.Count(popup.rewardsSlots) : null);
			b.Line(popup.levelText, () => Spoken.Join(popup.levelText.text,
				GraphBuilderControls.Shown(popup.expText) ? popup.expText.text : null));
			b.NewUpgrades(popup.upgradesSlot);
			foreach (var slot in popup.rewardsSlots) b.Reward(slot);
			b.Close(popup.closeButton);
		}

		// Whether the game has finished filling the popup: Close is there, and the copy has caught
		// up with the player's real level. Only for saying the count, never to hold anything back:
		// two fillings at once can leave the copy behind for good.
		private static bool Done(MetaRewardsPopup popup) => popup.closeButton.gameObject.activeSelf
			&& popup.cachedState.level == popup.SavedState.level && popup.cachedState.exp == popup.SavedState.exp;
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
