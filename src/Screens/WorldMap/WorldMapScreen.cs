using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Screens.WorldMap {
	/// <summary>
	/// The world map, whenever it is loaded: the base screen everything on the world map sits on.
	/// The hex cursor has the keyboard; Tab enters the HUD. The behaviour is
	/// <see cref="MapScreen"/>'s; the parts are <see cref="HexMap"/>'s.
	/// </summary>
	public sealed class WorldMapScreen: MapScreen {
		public WorldMapScreen() : base(HexMap.Hud, HexMap.Modes, HexMap.Keys, InputCategory.WorldMap, null) { }

		public override string Key => "worldmap.map";
		protected override string ArrivalName => Loc.T("map.world.name");
		protected override CameraFollow Camera => HexMap.Camera;

		public override bool IsActive() => HexMap.Loaded;

		protected override object MapIdentity => HexMap.Loaded ? WorldController.Instance : null;

		private static Eremite.View.Cameras.WorldCameraController GameCamera {
			get {
				var controller = WorldController.Instance;
				var camera = controller != null ? controller.CameraController : null;
				return camera != null ? camera : null; // a destroyed camera reads as none
			}
		}

		protected override Transform CameraRig => GameCamera?.transform;

		protected override bool CameraTaken
			=> GameCamera == null || MB.InputService.IsWorldDragging(MB.ClientPrefsService.CameraMovementMouseButton.Value);

		protected override bool CameraLocked => GameCamera == null || GameCamera.MovementLock.IsLocked();

		// PLACEHOLDER stop, shown only until a real stop is registered: proves Tab into the HUD.
		protected override void BuildPlaceholder(GraphBuilder b) {
			b.BeginStop("placeholder").PushContext(Loc.T("map.placeholder.hud"));
			b.AddItem(ControlId.Structural("map:placeholder:text"), GraphNodes.Text(() => Loc.T("map.placeholder.hud.text")));
			b.PopContext();
		}
	}
}
