using System.Linq;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite.WorldMap.UI;
using Eremite.WorldMap.UI.Goals;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The deeds (the game's GoalsPopup). Tab stops: the
	/// currencies, the deeds (where focus starts), the categories, the order
	/// of the list.
	///
	/// A deed is one line: its name, its progress, what it asks and its rewards. Enter claims a
	/// finished one, in the citadel, and switches tracking on any other. Space reads its rewards.
	///
	/// A claimed deed goes to the end of the list. Focus stays in its place, so the next deed
	/// to claim is under it.
	/// </summary>
	public sealed class DeedsScreen: PopupScreen<GoalsPopup> {
		public DeedsScreen() : base(titleKey: "meta.deeds.title", close: p => p.hideButton) { }

		public override object InitialFocusStop => "deeds";

		protected override void Build(GraphBuilder b, GoalsPopup popup) {
			MetaParts.Owned(b);
			b.BeginStop("deeds");
			foreach (var slot in popup.slots)
				if (GraphBuilderControls.Shown(slot)) Deed(b, slot);

			b.BeginStop("categories").PushContext(Loc.T("meta.categories"), Loc.T("common.role.list"));
			foreach (var slot in popup.categoriesSlots)
				b.Tab(slot.button, () => popup.currentCategorySlot == slot, () => slot.nameText.text);
			b.PopContext();

			b.BeginStop("sort");
			b.Dropdown(popup.searchBar.typeDropdown, () => Loc.T("meta.sort"));
		}

		// One line a deed: its name, progress, what it asks and its rewards. Enter claims a finished
		// one; on any other it is the deed's tracking switch, which says "tracked" while on. Space
		// reads the deed with its rewards.
		private static void Deed(GraphBuilder b, GoalSlot slot) {
			NodeVtable node;
			if (slot.completeButton.CanInteract)
				node = ControlNodes.Button(slot.completeButton, () => slot.nameText.text)
					.WithResult(() => slot.nameText.text, name => Loc.T("meta.deeds.claimed", new { name }));
			else if (GraphBuilderControls.Shown(slot.trackToggle)) {
				var toggle = slot.trackToggle;
				// Its tooltip only names the switch ("Track"): no description.
				node = ControlNodes.Toggle(toggle, () => slot.nameText.text).NoDescription().SaysTracked(() => toggle.isOn);
				// Off is every deed's usual state: only "tracked" is said.
				var parts = new System.Collections.Generic.List<NodeAnnouncement>(node.Announcements);
				int state = parts.FindIndex(part => part.Kind == AnnouncementKinds.Value);
				var tracked = GraphNodes.ValuePart(() => toggle.isOn ? Loc.T("common.state.tracked") : null);
				if (state >= 0) parts[state] = tracked;
				else parts.Add(tracked);
				node.Announcements = parts;
			} else
				node = GraphNodes.Text(() => slot.nameText.text);
			b.AddItem(ControlNodes.Id(slot), node
				.WithValue(() => slot.counter.gameObject.activeSelf ? slot.counter.text : slot.lockedText.text)
				.WithValue(() => slot.descText.gameObject.activeSelf ? slot.descText.text : null)
				.WithValue(() => {
					string rewards = Spoken.Join(slot.rewardsSlots.Where(GraphBuilderControls.Shown).Select(reward => MetaParts.Reward(reward.slot.model)));
					return string.IsNullOrEmpty(rewards) ? null : Loc.T("choices.orders.rewards", new { rewards });
				}, live: false)
				.WithValue(() => slot.achivMarker.activeSelf ? Loc.T("meta.deeds.achievement") : null)
				// Not WithThing, which says the objective: the game hides a locked deed's.
				.WithDetails(Details.Of(() => slot.model)));
		}
	}
}
