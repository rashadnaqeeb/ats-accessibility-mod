using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Buildings;
using Eremite.Buildings.UI;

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

		// The game leaves the panel up while its building is being moved (the panel's own Move
		// button) and while a building asked for from the panel is being placed (a farm's "Farm
		// Field"). Both are done on the map, so the screen stands aside for that time and the map
		// has the keyboard; it comes back when the game's mode ends with the panel still up.
		protected override bool IsShown(BuildingPanel panel) {
			if (!panel.IsActive() || BuildingPanel.currentBuilding == null) return false;
			var modes = GameMB.ModeService;
			return !modes.BuildingMovingMode.Value && !modes.BuildingConstructionMode.Value;
		}

		protected override void Build(GraphBuilder b, BuildingPanel panel) => BuildingSections.Build(b, panel);

		// Escape: the panel has no close button; the base sends it the game's own Back().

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
			// The panel turns to another building only when its previous or next button is
			// pressed, so this answers the player's key: it interrupts, and a quick run of
			// presses leaves no trail of old names.
			Tts.Speak(CommonSections.Heading(View), interrupt: true);
		}
	}
}
