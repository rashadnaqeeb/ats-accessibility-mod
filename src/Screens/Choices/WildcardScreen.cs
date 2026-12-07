using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using ATSAccessibility.UI.Tooltips.Renderers;
using Eremite.View.HUD;

namespace ATSAccessibility.Screens.Choices {
	/// <summary>
	/// The wildcard blueprint pick (the game's WildcardPopup): any blueprints of the player's
	/// choice, as many as the popup says. Three Tab stops:
	///
	/// - the filter: the category dropdown, the search field and its clear button;
	/// - the buildings the filter leaves, each a switch (Enter marks or unmarks it; Space gives
	///   the building's page; Right is the card's encyclopedia button). Typing a name jumps to it;
	/// - Confirm, which the game enables once the marked count is the count asked for, with the
	///   popup's own "picked n of m" text, and Close.
	/// </summary>
	public sealed class WildcardScreen: PopupScreen<WildcardPopup> {
		public WildcardScreen() : base(titleKey: "choices.wildcard.title", close: p => p.hideButton) { }

		public override object InitialFocusStop => "buildings";

		protected override void Build(GraphBuilder b, WildcardPopup popup) {
			var search = popup.searchBar;
			b.BeginStop("filter");
			b.Dropdown(search.dropdown, () => Loc.T("choices.wildcard.category"));
			b.TextField(search.inputField, () => Loc.T("choices.wildcard.search"));
			b.Button(search.clearButton, () => Loc.T("choices.wildcard.clear"));

			b.BeginStop("buildings");
			b.Dialogue(popup, "Dialogue");
			bool first = true;
			foreach (var slot in popup.slots) {
				if (!GraphBuilderControls.Shown(slot)) continue;
				if (first) b.SetStart(ControlNodes.Id(slot.button));
				first = false;
				b.StartRow();
				b.Toggle(slot.button, () => popup.picks.Contains(slot.model), () => slot.nameText.text)
					.WithValue(() => slot.rewardAlert.activeSelf ? Loc.T("choices.blueprints.wanted") : null)
					.WithValue(() => BuildingRenderer.NewProducts(slot.model), live: false)
					.WithDetails(Details.Of(() => slot.model));
				b.Button(slot.previewButton, () => Loc.T("choices.encyclopedia"));
				b.EndRow();
			}

			b.BeginStop("buttons");
			b.Button(popup.confirmButton).WithValue(() => popup.picksText.text)
				.WithResult(popup.confirmButton, () => Loc.T("choices.wildcard.done"));
			b.Close(popup.hideButton);
		}
	}
}
