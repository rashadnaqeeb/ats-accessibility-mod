using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The newcomers pick (the game's NewcomersPopup): the groups waiting at the gate, then the
	/// Twitch poll and Close. A group reads as its villagers by species and the goods it brings.
	/// Enter presses the group's own button.
	/// </summary>
	public sealed class NewcomersScreen: PopupScreen<NewcomersPopup> {
		public NewcomersScreen() : base(title: p => ChoiceParts.Header(p, "Header"), titleKey: "choices.newcomers.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, NewcomersPopup popup) {
			b.BeginStop("groups");
			b.Dialogue(popup.dialogueRect);
			bool first = true;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (first) b.SetStart(ControlNodes.Id(slot.button));
				first = false;
				b.Button(slot.button, () => Villagers(slot))
					.WithValue(() => Goods(slot))
					.WithDetails(Details.Of(() => slot.group))
					.WithPick(slot.button, slot, popup.IsShown, () => slot.group, () => Villagers(slot), () => Villagers(slot));
			}

			b.BeginStop("buttons");
			b.Poll(popup.pollPanel);
			b.Close(popup.hideButton);
		}

		// "3 Beavers, 2 Humans": the group the slot was set up with.
		private static string Villagers(NewcomersGroupSlot slot) {
			var parts = new List<string>();
			if (slot.group != null)
				foreach (var race in slot.group.races)
					parts.Add(GameData.Amount(race.Value, MB.Settings.GetRace(race.Key).GetDisplayNameFor(race.Value)));
			return ChoiceParts.Join(parts);
		}

		private static string Goods(NewcomersGroupSlot slot) {
			string goods = ChoiceParts.Goods(slot.goodsSlots);
			return goods == null ? null : Loc.T("choices.newcomers.goods", new { goods });
		}
	}
}
