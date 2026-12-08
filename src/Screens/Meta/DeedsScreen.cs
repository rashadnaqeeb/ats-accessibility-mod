using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.Goals;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The deeds (the game's GoalsPopup). Tab stops: the strip of windows and
	/// currencies, the deeds (where focus starts), the categories, the search field
	/// with the order of the list, Close.
	///
	/// A deed reads its name, its progress and what it asks. Enter claims a finished one, in the
	/// citadel. Right of it: whether it is tracked, then its rewards.
	///
	/// A claimed deed goes to the end of the list. Focus stays in its place, so the next deed
	/// to claim is under it.
	/// </summary>
	public sealed class DeedsScreen: PopupScreen<GoalsPopup> {
		public DeedsScreen() : base(titleKey: "meta.deeds.title", close: p => p.hideButton) { }

		public override object InitialFocusStop => "deeds";

		protected override void Build(GraphBuilder b, GoalsPopup popup) {
			b.TopMenu<CapitalGoalsButton>(popup);
			b.BeginStop("deeds");
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) Deed(b, slot);

			b.BeginStop("categories").PushContext(Loc.T("meta.categories"), Loc.T("common.role.list"));
			foreach (var slot in popup.categoriesSlots)
				b.Tab(slot.button, () => popup.currentCategorySlot == slot, () => slot.nameText.text);
			b.PopContext();

			b.BeginStop("search");
			b.TextField(popup.searchBar.inputField, () => Loc.T("meta.search"));
			b.Button(popup.searchBar.clearButton, () => Loc.T("meta.search.clear")).WithResult(() => Loc.T("common.search.cleared"));
			b.Dropdown(popup.searchBar.typeDropdown, () => Loc.T("meta.sort"));

			b.BeginStop("buttons");
			b.Close(popup.hideButton);
		}

		private static void Deed(GraphBuilder b, GoalSlot slot) {
			b.StartRow("deeds");
			// A deed that cannot be claimed now is a plain line, or most of the list would say "disabled".
			var node = slot.completeButton.CanInteract
				? ControlNodes.Button(slot.completeButton, () => slot.nameText.text)
					.WithResult(() => slot.nameText.text, name => Loc.T("meta.deeds.claimed", new { name }))
				: GraphNodes.Text(() => slot.nameText.text);
			b.AddItem(ControlNodes.Id(slot), node
				.WithValue(() => slot.counter.gameObject.activeSelf ? slot.counter.text : slot.lockedText.text)
				.WithValue(() => slot.descText.gameObject.activeSelf ? slot.descText.text : null)
				.WithValue(() => slot.achivMarker.activeSelf ? Loc.T("meta.deeds.achievement") : null)
				// Not WithThing, which says the objective: the game hides a locked deed's.
				.WithDetails(Details.Of(() => slot.model)));
			// With the deed's name: Up and Down in this column go from switch to switch. Not searched,
			// or every deed would be found twice.
			b.Toggle(slot.trackToggle, () => Spoken.Join(slot.nameText.text, Loc.T("meta.deeds.track"))).ExcludeFromSearch = true;
			foreach (var reward in slot.rewardsSlots.Where(GraphBuilderControls.Shown)) {
				var simple = reward.slot;
				string Name() => MetaParts.Reward(simple.model);
				// A reward the game can show more of carries a button that opens it.
				var line = GraphBuilderControls.Shown(simple.interactButton) ? ControlNodes.Button(simple.interactButton, Name) : GraphNodes.Text(Name);
				b.AddItem(ControlNodes.Id(reward), line.WithThing(() => simple.model));
			}
			b.EndRow();
		}
	}
}
