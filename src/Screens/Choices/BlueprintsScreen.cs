using System.Collections.Generic;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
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
			b.BeginStop("options").PushContext("", hint: SectionHints.Of(popup.content));
			b.Dialogue(popup.textTyper.transform.parent, popup);
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.StartRow();
				b.Button(slot.button, () => slot.nameText.text)
					.WithValue(() => Value(slot))
					.WithValue(() => BuildingRenderer.NewProducts(slot.model), live: false)
					.WithDetails(Details.Of(() => slot.model))
					.WithPick(slot.button, slot, popup.IsShown, () => Names(popup), () => slot.nameText.text, () => Line(slot), () => First(popup));
				b.Button(slot.previewButton, () => Loc.T("choices.encyclopedia"));
				b.EndRow();
			}
			b.PopContext();

			b.BeginStop("buttons");
			b.Button(popup.rerollButton).WithPrice(popup.rerollPrice)
				.WithResult(popup.rerollButton, () => Names(popup)).ThenFocus(() => First(popup));
			// The extra option: its own header names it, and its page is the slot's explanation.
			b.Button(popup.extendSlot.button, () => ControlLabels.Inside(popup.extendSlot)?.text).WithPrice(popup.extendSlot.good)
				.WithDetails(Details.OfControl(popup.extendSlot))
				.WithResult(popup.extendSlot.button, () => Names(popup));
			b.Poll(popup.pollPanel);
			b.Close(popup.hideButton);
		}

		// What the card says under the name, and the marker of a building an order asks for.
		private static string Value(ReputationRewardSlot slot) => Spoken.Join(new[] {
			// Sentences, with more after them: without the last full stop.
			TextUtil.StripRichText(slot.descText.text)?.TrimEnd().TrimEnd('.'),
			slot.rewardAlert.activeSelf ? Loc.T("choices.blueprints.wanted") : null,
		});

		private static string Line(ReputationRewardSlot slot) => Spoken.Join(new[] { slot.nameText.text, Value(slot), BuildingRenderer.NewProducts(slot.model) });

		private static UnityEngine.Component First(ReputationRewardsPopup popup) {
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) return slot.button;
			return null;
		}

		// The blueprints on offer, by name: what a reroll or an extra option changed.
		private static string Names(ReputationRewardsPopup popup) {
			var names = new List<string>();
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) names.Add(slot.nameText.text);
			return Spoken.Join(names);
		}
	}
}
