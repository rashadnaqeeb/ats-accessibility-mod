using System.Collections.Generic;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Controls;
using ATSAccessibility.UI.Graph;
using ATSAccessibility.UI.Tooltips;
using Eremite;
using Eremite.Voting;

namespace ATSAccessibility.Screens.Meta {
	/// <summary>
	/// The profiles (the game's ProfilesPopup). Tab stops: the two tabs (normal profiles and the
	/// Queen's Hand trials), the shown tab's slots.
	///
	/// A profile reads its name, "selected" on the one in play, a trial's status and losses, and
	/// when it was made. Enter switches to it. Right opens what else can be done with it: rename,
	/// reset its progress, delete it. The game asks before the last two. Enter on an empty slot
	/// makes a new profile there, which can then be renamed.
	/// </summary>
	public sealed class ProfilesScreen: PopupScreen<ProfilesPopup> {
		public ProfilesScreen() : base(titleKey: "meta.profiles.title", close: p => p.closeButton) { }

		public override object InitialFocusStop => "profiles";

		protected override void Build(GraphBuilder b, ProfilesPopup popup) {
			var tabs = popup.ironmanTab.GetComponentInParent<Eremite.View.UI.TabsPanel>();
			b.BeginStop("tabs");
			if (tabs != null)
				foreach (var tab in tabs.buttons) {
					var node = b.Tab(tab);
					// The game greys the trial's tab until the trial is unlocked.
					if (tab == popup.ironmanTab)
						node.WithRefusal(() => MB.ProfilesService.IsIronmanUnlocked() ? null : Loc.T("meta.profiles.trial_locked"));
				}

			b.BeginStop("profiles");
			Slots(b, popup.slots);
			Slots(b, popup.ironmanSlots);
		}

		private static void Slots<T>(GraphBuilder b, List<T> slots) where T : ProfileSlot {
			foreach (var slot in slots)
				if (GraphBuilderControls.Shown(slot)) Slot(b, slot);
		}

		private static void Slot(GraphBuilder b, ProfileSlot slot) {
			var id = ControlNodes.Id(slot);
			if (slot.profile == null) {
				b.AddItem(id, ControlNodes.Button(slot.newButton, () => Loc.T("meta.profiles.new"))
					.WithResult(() => slot.profile != null ? Loc.T("meta.profiles.created", new { name = slot.nameInput.text }) : null));
				return;
			}

			// The profile in play has no button to pick it.
			var node = GraphBuilderControls.Shown(slot.pickButton)
				? ControlNodes.Button(slot.pickButton, () => slot.nameInput.text)
				: GraphNodes.Group(() => slot.nameInput.text);
			node.With(GraphNodes.SelectedPart(() => slot.profile == MB.ProfilesService.Current));
			if (slot is IronmanProfileSlot trial)
				node.WithValue(() => Spoken.Join(trial.status.text, Loc.T("meta.profiles.losses", new { count = trial.losses.text })))
					.WithControlDetails(trial.lossesTrigger)
					// A trial that is over cannot be picked: its status says how it ended.
					.WithRefusal(() => trial.IsPickable() ? null : trial.status.text);
			node.WithValue(() => slot.dateText.text);

			b.BeginGroup(id, node);
			b.TextField(slot.nameInput, () => Loc.T("meta.name"));
			b.Button(slot.clearButton, () => GameData.Text("GameUI_GameMenu_ResetProgress"));
			b.Button(slot.removeButton, () => Loc.T("meta.profiles.delete")).WithRefusal(slot.GetRemoveTooltipDesc);
			b.EndGroup();
		}
	}
}
