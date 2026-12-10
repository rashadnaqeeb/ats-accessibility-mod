using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The newcomers pick (the game's NewcomersPopup): the groups waiting at the gate, then the
	/// Twitch poll. A group reads as its villagers by species and the goods it brings.
	/// Enter presses the group's own button.
	/// </summary>
	public sealed class NewcomersScreen: PopupScreen<NewcomersPopup> {
		public NewcomersScreen() : base(titleKey: "choices.newcomers.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, NewcomersPopup popup) {
			b.BeginStop("groups");
			b.Dialogue(popup.dialogueRect);
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.Button(slot.button, () => Details.NameOf(slot.group))
					.WithValue(() => Goods(slot))
					.WithThing(() => slot.group)
					.WithPick(slot.button, slot, popup.IsShown, null, () => Details.NameOf(slot.group), () => Details.NameOf(slot.group))
					.WithRefusal(() => ChoiceParts.PollRefusal(GameMB.StateService.Newcomers, slot.index));
			}

			b.BeginStop("buttons");
			b.Poll(popup.pollPanel);
		}

		private static string Goods(NewcomersGroupSlot slot) {
			string goods = Spoken.Goods(slot.goodsSlots);
			return goods == null ? null : Loc.T("choices.newcomers.goods", new { goods });
		}
	}
}
