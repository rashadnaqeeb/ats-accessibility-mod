using System.Collections.Generic;
using ATSAccessibility.Screens.Economy;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.Model;
using Eremite.View.HUD;
using Eremite.View.Popups.CornerstonesLimitPick;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The cornerstone pick (the game's RewardPickPopup). Two Tab stops: the cornerstones on
	/// offer, then Reroll, the extra option, Skip with what skipping pays, and the Twitch
	/// poll.
	///
	/// A cornerstone reads as its name, its rarity and the card's own description; Space gives the effect's
	/// page. Picking one at the cornerstone limit opens the game's popup for removing one first
	/// (<see cref="CornerstonesLimitScreen"/>).
	/// </summary>
	public sealed class CornerstonesScreen: PopupScreen<RewardPickPopup> {
		public CornerstonesScreen() : base(titleKey: "choices.cornerstones.title", close: p => p.closeButton) { }

		protected override void Build(GraphBuilder b, RewardPickPopup popup) {
			b.BeginStop("options");
			b.Dialogue(popup.nameText.transform.parent);
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				var node = b.Button(slot.button, () => slot.nameText.text)
					.WithValue(() => Value(slot))
					.WithThing(() => slot.model);
				node.OnActivate = () => {
					CornerstonesLimitScreen.Asked = popup.ShouldLimitPick() ? slot.nameText.text : null;
					if (!Press.Left(slot.button)) ControlNodes.Refuse();
				};
				node.WithPick(slot, popup.IsShown, () => Names(popup), () => slot.nameText.text, () => Line(slot), () => First(popup))
					.WithRefusal(() => ChoiceParts.PollRefusal(GameMB.CornerstonesService.GetCurrentPick(), slot.index));
			}

			b.BeginStop("buttons");
			b.Button(popup.rerollButton).WithResult(popup.rerollButton, () => Names(popup)).ThenFocus(() => First(popup))
				.WithRefusal(() => GameMB.CornerstonesService.GetRerollsLeft() > 0 ? null : Loc.T("choices.cornerstones.no_rerolls"));
			b.Button(popup.extendSlot.button, () => ControlLabels.Inside(popup.extendSlot)?.text).WithPrice(popup.extendSlot.good)
				.WithControlDetails(popup.extendSlot)
				.WithResult(popup.extendSlot.button, () => Names(popup))
				// The game greys it while the warehouse lacks its price.
				.WithRefusal(() => GameMB.CornerstonesService.CanAffordExtend() ? null
					: EconomyParts.NotEnough(Spoken.GoodName(popup.extendSlot.good.good)));
			b.Button(popup.skipButton).WithPrice(popup.declineGoodSlot)
				.WithResult(popup.skipButton, () => popup.IsShown() ? Loc.T("choices.next_pick", new { options = Names(popup) }) : null)
				.ThenFocus(() => popup.IsShown() ? First(popup) : null);
			b.Poll(popup.pollPanel);
		}

		// The colour of the card's frame.
		internal static string Rarity(EffectModel model)
			=> model == null || model.rarity == EffectRarity.None ? null : model.rarity.Localize();

		// The card's rarity and description, and its marker for a cornerstone that does not last.
		private static string Value(RewardPickSlot slot) => Spoken.Join(new[] {
			Rarity(slot.model),
			slot.desc.text,
			slot.etherealMarker.activeSelf ? Loc.T("choices.cornerstones.ethereal") : null,
		});

		private static string Line(RewardPickSlot slot) => Spoken.Join(new[] { slot.nameText.text, Value(slot) });

		private static UnityEngine.Component First(RewardPickPopup popup) {
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) return slot.button;
			return null;
		}

		// The cornerstones on offer, by name: what a reroll, an extra option or a skip changed.
		private static string Names(RewardPickPopup popup) {
			var names = new List<string>();
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) names.Add(slot.nameText.text);
			return Spoken.Join(names);
		}
	}

	/// <summary>
	/// The popup the game shows when a cornerstone is picked at the cornerstone limit: the
	/// cornerstones the settlement has, one of which must go. Enter on one marks it (Enter again
	/// unmarks it), Confirm removes it and takes the new one, Cancel or Escape goes back to the
	/// pick with nothing changed. The game takes the new one the moment Confirm removes the old, so
	/// Confirm says both.
	/// </summary>
	public sealed class CornerstonesLimitScreen: PopupScreen<CornerstonesLimitPickPopup> {
		/// <summary>The cornerstone whose pick opened the popup, set by the two windows that open it
		/// (the cornerstone pick and the Forsaken Altar) just before the click.</summary>
		internal static string Asked;

		public CornerstonesLimitScreen() : base(titleKey: "choices.limit.title", close: p => p.cancelButton) { }

		protected override void Build(GraphBuilder b, CornerstonesLimitPickPopup popup) {
			b.BeginStop("cornerstones");
			b.Dialogue(popup, "Dialogue With Title");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.Choice(slot.button, () => popup.currentPerk == slot.state, () => Details.NameOf(slot.state))
					// The amount written on the cornerstone's icon ("+50%"), where it has one.
					.WithValue(() => slot.slot.model != null ? slot.slot.model.GetAmountText() : null)
					.WithValue(() => CornerstonesScreen.Rarity(slot.slot.model))
					.WithThing(() => slot.state)
					// Unmarking speaks too, which the shared node leaves silent.
					.WithResult(slot.button, () => Loc.T(popup.currentPerk == slot.state ? "common.state.selected" : "choices.limit.unmarked"));
			}

			b.BeginStop("buttons");
			b.Button(popup.confirmButton)
				.WithValue(() => popup.currentPerk != null ? Details.NameOf(popup.currentPerk) : null)
				.WithResult(popup.confirmButton, () => Details.NameOf(popup.currentPerk), name => Asked == null ? Loc.T("choices.limit.removed", new { name })
					: Loc.T("choices.limit.replaced", new { removed = name, picked = Asked }))
				.WithRefusal(() => popup.currentPerk == null ? Loc.T("common.pick.nothing") : null);
			b.Button(popup.cancelButton);
		}
	}
}
