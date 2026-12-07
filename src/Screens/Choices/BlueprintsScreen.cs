using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The blueprint pick (the game's ReputationRewardsPopup). Two Tab stops: the blueprints on
	/// offer, then Reroll, the extra option, the Twitch poll and Close.
	///
	/// A blueprint reads as its name and the card's own description (for a workshop, what it
	/// makes), and says when an order asks for it. Space gives the building's page, where each
	/// recipe says whether it is new or better than what the player has. Right of a blueprint is
	/// the card's button for its encyclopedia page, where the card has one.
	/// </summary>
	public sealed class BlueprintsScreen: PopupScreen<ReputationRewardsPopup> {
		public BlueprintsScreen() : base(titleKey: "choices.blueprints.title", close: p => p.hideButton) { }

		protected override void Build(GraphBuilder b, ReputationRewardsPopup popup) {
			b.BeginStop("options");
			b.Text(popup.textTyper.textMesh);
			bool first = true;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (first) b.SetStart(ControlNodes.Id(slot.button));
				first = false;
				b.StartRow();
				b.Button(slot.button, () => slot.nameText.text)
					.WithValue(() => Value(slot))
					.WithDetails(Details.Of(() => slot.model))
					.WithPick(slot.button, popup.IsShown, () => slot.model, () => slot.nameText.text, () => Line(slot));
				b.Button(slot.previewButton, () => Loc.T("choices.encyclopedia"));
				b.EndRow();
			}

			b.BeginStop("buttons");
			b.Button(popup.rerollButton).WithPrice(popup.rerollPrice)
				.WithResult(popup.rerollButton, () => Names(popup));
			b.Button(popup.extendSlot.button, () => Loc.T("choices.extend")).WithPrice(popup.extendSlot.good)
				.WithResult(popup.extendSlot.button, () => Names(popup));
			b.Poll(popup.pollPanel);
			b.Button(popup.hideButton);
		}

		// What the card says under the name, and the marker of a building an order asks for.
		private static string Value(ReputationRewardSlot slot) => ChoiceParts.Join(new[] {
			slot.descText.text,
			slot.rewardAlert.activeSelf ? Loc.T("choices.blueprints.wanted") : null,
		});

		private static string Line(ReputationRewardSlot slot) => ChoiceParts.Join(new[] { slot.nameText.text, Value(slot) });

		// The blueprints on offer, by name: what a reroll or an extra option changed.
		private static string Names(ReputationRewardsPopup popup) {
			var names = new List<string>();
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) names.Add(slot.nameText.text);
			return ChoiceParts.Join(names);
		}
	}
}
