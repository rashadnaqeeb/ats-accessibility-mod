using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.UI.Controls;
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
	/// that is already up (the panel's own previous and next buttons), the screen starts afresh on
	/// that line.
	/// </summary>
	public sealed class BuildingScreen: ViewScreen<BuildingPanel> {
		public override string Key => "view.buildingpanel";

		/// <summary>Opened from the map: closing it lands on the map.</summary>
		public override bool IsPlayerWindow => true;

		private static readonly InputCategory[] PanelKeys = { InputCategory.UI, InputCategory.BuildingPanel };
		private static readonly InputCategory[] MenuKeys = { InputCategory.UI };

		// The panel's own keys stop while another screen is over it.
		public override IReadOnlyList<InputCategory> InputCategories => ScreenManager.Current == this ? PanelKeys : MenuKeys;

		/// <summary>Period and Comma press the panel's next and previous building buttons, as they go
		/// from building to building on the map.</summary>
		public static void RegisterKeys() {
			InputManager.Register("buildings.next", "buildings.status.next", InputCategory.BuildingPanel, () => Turn(true))
				.AddBinding(UnityEngine.InputSystem.Key.Period);
			InputManager.Register("buildings.previous", "buildings.status.previous", InputCategory.BuildingPanel, () => Turn(false))
				.AddBinding(UnityEngine.InputSystem.Key.Comma);
			// The map's worker keys, on the building the panel shows. They take the map's path to the
			// villagers service here too, though the worker slots are on show: one key, one path
			// (docs/design.md lists the exception).
			Bracket("buildings.workerNext", "maptools.bind.workerNext", "maptools.bind.workerEither", UnityEngine.InputSystem.Key.RightBracket, +1, false);
			Bracket("buildings.workerPrevious", "maptools.bind.workerPrevious", "maptools.bind.workerEither", UnityEngine.InputSystem.Key.LeftBracket, -1, false);
			Bracket("buildings.workerAdd", "maptools.bind.workerAdd", "maptools.bind.workerChange", UnityEngine.InputSystem.Key.RightBracket, +1, true);
			Bracket("buildings.workerRemove", "maptools.bind.workerRemove", "maptools.bind.workerChange", UnityEngine.InputSystem.Key.LeftBracket, -1, true);
		}

		private static void Bracket(string key, string name, string help, UnityEngine.InputSystem.Key bracket, int direction, bool shift) {
			InputManager.Register(key, name, InputCategory.BuildingPanel, () => {
				if (BuildingPanel.currentBuilding != null) ATSAccessibility.Map.Tools.WorkerKeys.Bracket(BuildingPanel.currentBuilding, direction, shift);
			}).HelpAs(help).AddBinding(bracket, shift: shift);
		}

		private static void Turn(bool next) {
			var panel = PreviewPanel.currentPreview as BuildingPanel;
			if (panel == null) return;
			// The new building's first line answers the key.
			if (Press.Left(next ? panel.nextButton : panel.prevButton)) Tts.Stop();
			else ControlNodes.Refuse(() => OnlyOne(BuildingPanel.currentBuilding));
		}

		// The game hides both buttons while the building is the only one of its kind
		// (ConstructionService.CanMoveBetween).
		private static string OnlyOne(Building building) {
			var model = building != null ? building.BuildingModel : null;
			return model != null && model.canBeMovedBetween && GameMB.ConstructionService.GetAggregatedAmount(model) <= 1
				? Loc.T("buildings.status.only_one") : null;
		}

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

		protected override object Subject(BuildingPanel panel) => BuildingPanel.currentBuilding;

		protected override void Build(GraphBuilder b, BuildingPanel panel) => BuildingSections.Build(b, panel);

		// Escape: the panel has no close button; the base sends it the game's own Back(). The game
		// plays the panel's closing sound only for a right click, so Escape plays it here.
		// The map's cursor comes to the building the panel shows last, where Period and Comma
		// went on to another one.
		protected override void Close(BuildingPanel panel) {
			var building = BuildingPanel.currentBuilding;
			var map = ATSAccessibility.Map.SettlementMap.Cursor;
			var tile = map?.Tile;
			if (map != null && building != null && (tile == null || tile.Hidden || !ReferenceEquals(tile.Building, building)))
				map.JumpTo(ATSAccessibility.Map.Tools.Footprint.Landing(building), announce: false);
			base.Close(panel);
			if (!IsShown(panel)) panel.PlayHideSound();
		}
	}
}
