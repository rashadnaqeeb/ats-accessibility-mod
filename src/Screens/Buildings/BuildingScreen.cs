using ATSAccessibility.UI.Graph;
using Eremite.Buildings;
using Eremite.Buildings.UI;
using UnityEngine;

namespace ATSAccessibility.Screens.Buildings {
	/// <summary>
	/// The one screen over the game's building panel: every subclass of <c>BuildingPanel</c>
	/// (workshop, camp, farm, hearth, storage and the rest). The game keeps one panel object per
	/// class and shows one at a time, held in <c>PreviewPanel.currentPreview</c>; this screen is
	/// active while that is a building panel.
	///
	/// What it contains comes from <see cref="BuildingSections"/>: the layouts registered for the
	/// panel's class and its base classes, each section one Tab stop. This class knows no building.
	///
	/// The first line is the building's name with its state, so the screen has no separate title:
	/// opening a panel speaks that line once. When the game puts another building into the panel
	/// that is already up (the panel's own previous and next buttons), the line is spoken again.
	/// </summary>
	public sealed class BuildingScreen: ViewScreen<BuildingPanel> {
		// The building the panel was last heard showing: only to notice that it changed.
		private Building _heard;

		public override string Key => "view.buildingpanel";

		/// <summary>Opened from the map: closing it lands on the map.</summary>
		public override bool IsPlayerWindow => true;

		// The game holds the panel that is up in a static; reading it costs nothing, and it is a
		// different object for each kind of building, so it is asked every frame.
		protected override BuildingPanel Resolve() => PreviewPanel.currentPreview as BuildingPanel;

		protected override BuildingPanel Locate() => PreviewPanel.currentPreview as BuildingPanel;

		protected override bool IsShown(BuildingPanel panel) => panel.IsActive() && BuildingPanel.currentBuilding != null;

		protected override void Build(GraphBuilder b, BuildingPanel panel) => BuildingSections.Build(b, panel);

		// The panel has no close button. The game's Escape goes to the panel through its back
		// list (PreviewPanel is an IBackable), which calls Back; so does this.
		protected override Component CloseControl(BuildingPanel panel) => null;

		protected override void Close(BuildingPanel panel) => panel.Back();

		public override void OnPush() {
			_heard = BuildingPanel.currentBuilding;
		}

		public override void OnPop() {
			_heard = null;
		}

		public override void OnUpdate() {
			var building = BuildingPanel.currentBuilding;
			if (View == null || building == null || ReferenceEquals(building, _heard)) return;
			_heard = building;
			// The game changed the building under the focus: queued, like any change it makes.
			Tts.Speak(CommonSections.Heading(View));
		}
	}
}
