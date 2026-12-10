using System.Collections.Generic;
using ATSAccessibility.Screens.Economy;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The blueprint pick (the game's ReputationRewardsPopup). Two Tab stops: the blueprints on
	/// offer, then Reroll, the extra option and the Twitch poll.
	///
	/// A blueprint reads as its name, whether an order asks for it, and what it gives
	/// (<see cref="BuildingRenderer.Blueprint"/>). Space gives the building's page, with its cost and
	/// the recipes' ingredients. Right of a blueprint is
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
					.WithValue(() => Value(slot), live: false)
					.WithThing(() => slot.model)
					.WithPick(slot.button, slot, popup.IsShown, () => Names(popup), () => slot.nameText.text, () => Line(slot), () => First(popup))
					.WithRefusal(() => ChoiceParts.PollRefusal(GameMB.StateService.ReputationRewards.currentPick, slot.index));
				b.Button(slot.previewButton, () => Loc.T("choices.encyclopedia"));
				b.EndRow();
			}
			b.PopContext();

			b.BeginStop("buttons");
			// The game greys both while the warehouse lacks their price.
			b.Button(popup.rerollButton).WithPrice(popup.rerollPrice)
				.WithResult(popup.rerollButton, () => Names(popup)).ThenFocus(() => First(popup))
				.WithRefusal(() => GameMB.ReputationRewardsService.CanAffordReroll() ? null
					: EconomyParts.NotEnough(Spoken.GoodName(GameMB.ReputationRewardsService.GetRerollPrice())));
			// The extra option: its own header names it, and its page is the slot's explanation.
			b.Button(popup.extendSlot.button, () => ControlLabels.Inside(popup.extendSlot)?.text).WithPrice(popup.extendSlot.good)
				.WithControlDetails(popup.extendSlot)
				.WithResult(popup.extendSlot.button, () => Names(popup))
				.WithRefusal(() => GameMB.ReputationRewardsService.CanAffordExtend() ? null
					: EconomyParts.NotEnough(Spoken.GoodName(popup.extendSlot.good.good)));
			b.Poll(popup.pollPanel);
		}

		// The marker of a building an order asks for, and what the blueprint gives.
		private static string Value(ReputationRewardSlot slot) => Spoken.Join(new[] {
			slot.rewardAlert.activeSelf ? Loc.T("choices.blueprints.wanted") : null,
			BuildingRenderer.Blueprint(slot.model),
		});

		private static string Line(ReputationRewardSlot slot) => Spoken.Join(new[] { slot.nameText.text, Value(slot) });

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
