using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The wildcard blueprint pick (the game's WildcardPopup): any blueprints of the player's
	/// choice, as many as the popup says. Three Tab stops:
	///
	/// - the category dropdown;
	/// - its buildings, each a switch (Enter marks or unmarks it; Space gives
	///   the building's page; Right is the card's encyclopedia button). Typing a name jumps to it;
	/// - Confirm, which the game enables once the marked count is the count asked for, with the
	///   popup's own "picked n of m" text.
	/// </summary>
	public sealed class WildcardScreen: PopupScreen<WildcardPopup> {
		public WildcardScreen() : base(titleKey: "choices.wildcard.title", close: p => p.hideButton) { }

		public override object InitialFocusStop => "buildings";

		protected override void Build(GraphBuilder b, WildcardPopup popup) {
			b.BeginStop("filter");
			b.Dropdown(popup.searchBar.dropdown, () => Loc.T("choices.wildcard.category"));

			b.BeginStop("buildings").PushContext("", hint: SectionHints.Of(popup.content));
			b.Dialogue(popup, "Dialogue");
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				b.StartRow();
				var node = b.Toggle(slot.button, () => popup.picks.Contains(slot.model), () => slot.nameText.text)
					.WithValue(() => slot.rewardAlert.activeSelf ? Loc.T("choices.blueprints.wanted") : null)
					.WithValue(() => BuildingRenderer.Blueprint(slot.model), live: false)
					.WithThing(() => slot.model);
				// How many are marked now, after each one.
				var state = node.StateText;
				node.StateText = () => {
					string now = state?.Invoke();
					return string.IsNullOrEmpty(now) ? now : Spoken.Join(now, popup.picksText.text);
				};
				b.Button(slot.previewButton, () => Loc.T("choices.encyclopedia"));
				b.EndRow();
			}
			b.PopContext();

			b.BeginStop("buttons");
			// The game takes exactly as many as the player has picks: its count ("Picked 1/2") says so.
			b.Button(popup.confirmButton).WithValue(() => popup.picksText.text)
				.WithResult(popup.confirmButton, () => Loc.T("choices.wildcard.done"))
				.WithRefusal(() => popup.picks.Count != GameMB.EffectsService.GetWildcardPicksLeft() ? popup.picksText.text : null);
		}
	}
}
