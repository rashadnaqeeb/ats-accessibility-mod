using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;
using Eremite;
using Eremite.Controller;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// The settlement, whenever one is loaded: the base screen everything in a settlement sits on.
	/// The tile cursor has the keyboard; Tab enters the HUD. The behaviour is
	/// <see cref="MapScreen"/>'s; the parts are <see cref="SettlementMap"/>'s.
	/// </summary>
	public sealed class SettlementScreen: MapScreen {
		public SettlementScreen()
			: base(SettlementMap.Hud, SettlementMap.Modes, SettlementMap.Keys, InputCategory.Settlement, InputCategory.Placement) { }

		public override string Key => "settlement.map";
		protected override string ArrivalName => Loc.T("map.settlement.name");
		protected override CameraFollow Camera => SettlementMap.Camera;

		public override bool IsActive() => SettlementMap.Loaded;

		protected override object MapIdentity => SettlementMap.Loaded ? GameController.Instance : null;

		private static Eremite.View.Cameras.CameraController GameCamera {
			get {
				var controller = GameController.Instance;
				var camera = controller != null ? controller.CameraController : null;
				return camera != null ? camera : null; // a destroyed camera reads as none
			}
		}

		protected override Transform CameraRig => GameCamera?.transform;

		protected override bool CameraTaken {
			get {
				var camera = GameCamera;
				return camera == null || camera.target != null
					|| MB.InputService.IsWorldDragging(MB.ClientPrefsService.CameraMovementMouseButton.Value);
			}
		}

		protected override bool CameraLocked => GameCamera == null || GameCamera.MovementLock.IsLocked();

		// PLACEHOLDER stop, shown only until a real stop is registered: proves Tab into the HUD and
		// the build menu's way into placement.
		protected override void BuildPlaceholder(GraphBuilder b) {
			b.BeginStop("placeholder").PushContext(Loc.T("map.placeholder.hud"));
			b.AddItem(ControlId.Structural("map:placeholder:text"), GraphNodes.Text(() => Loc.T("map.placeholder.hud.text")));
			b.AddItem(ControlId.Structural("map:placeholder:place"),
				GraphNodes.Button(() => Loc.T("map.placeholder.hud.place"), () => SettlementMap.BeginPlacement(null)));
			b.PopContext();
		}
	}
}
