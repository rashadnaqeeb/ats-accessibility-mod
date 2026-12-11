using ATSAccessibility.Input;
using ATSAccessibility.Map;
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

		// The town's name. A daily or training expedition has none: the game makes one up for its
		// history when the game is over. The tutorials' towns have only a label, "Tutorial I Town".
		public override string ScreenName {
			get {
				if (!SettlementMap.Loaded || GameMB.ConditionsService.IsNotRegularGame()) return base.ScreenName;
				var place = GameMB.StateService.Conditions.worldMapField;
				if (!MB.WorldStateService.Fields.TryGetValue(place, out var town)
					|| (town.hasStaticName && town.name != null && town.name.StartsWith("Tutorial_"))) return base.ScreenName;
				string name = MB.WorldStateService.GetDisplayNameFor(place);
				return UI.Tooltips.GameData.IsMissing(name) ? base.ScreenName : name;
			}
		}

		protected override CameraFollow Camera => SettlementMap.Camera;

		public override void OnUpdate() {
			base.OnUpdate();
			SpeciesStop.FollowFocus();
			BuildStop.FollowFocus();
		}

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

		protected override object CursorPlace => SettlementMap.Loaded ? (object)SettlementMap.Cursor.Position : null;

		protected override bool IsWorld => false;
	}
}
