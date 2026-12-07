using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>
	/// Presses the game's live controls with a real pointer click sent through Unity's event
	/// system, so the control's own handlers run: its listeners, its click and failed-click
	/// sounds, its tutorial locks. This is the mod's only way to activate a game button; a screen
	/// never calls the service the button would have called.
	///
	/// Covers Unity's Button, the game's ButtonAdv (a Button that decides for itself between a
	/// click and a failed click) and MultiButton (left, right and middle listeners).
	/// </summary>
	public static class Press {
		/// <summary>Left click.</summary>
		public static bool Left(Component control) => Click(control, PointerEventData.InputButton.Left);

		/// <summary>Right click, for controls that have one (MultiButton, ButtonAdv).</summary>
		public static bool Right(Component control) => Click(control, PointerEventData.InputButton.Right);

		/// <summary>Whether a click can reach the control at all: it exists, is shown, and Unity
		/// lets it interact (its own flag and every CanvasGroup above it). A ButtonAdv that is
		/// interactable but refuses the click answers with its own failed-click sound and event,
		/// so that case is still pressed.</summary>
		public static bool CanPress(Component control) {
			if (control == null || !control.gameObject.activeInHierarchy) return false;
			var selectable = control as Selectable ?? control.GetComponent<Selectable>();
			return selectable == null || selectable.IsInteractable();
		}

		/// <summary>Send pointer down, up and click to the control's GameObject. Returns false when
		/// nothing was sent: no control, hidden, or no event system.</summary>
		public static bool Click(Component control, PointerEventData.InputButton button) {
			if (control == null) return false;
			var target = control.gameObject;
			if (!target.activeInHierarchy) return false;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return false;

			var data = new PointerEventData(eventSystem) {
				button = button,
				clickCount = 1,
				position = ScreenCentre(target),
				pointerPress = target,
				rawPointerPress = target,
				pointerClick = target,
				eligibleForClick = true,
				pointerCurrentRaycast = new RaycastResult { gameObject = target },
				pointerPressRaycast = new RaycastResult { gameObject = target },
			};
			ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
			ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
			ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
			// Pointer down selects a Selectable, and the game's UI module sends Enter to the selected
			// object later in the same frame. The key that caused this press must not press anything
			// again: not this control, and not one the click handler selected in its place. A text
			// field the click put the caret in keeps its selection.
			if (eventSystem.currentSelectedGameObject != null && !GameState.TypingInField) eventSystem.SetSelectedGameObject(null);
			return true;
		}

		private static Vector2 ScreenCentre(GameObject target) {
			var rect = target.transform as RectTransform;
			if (rect == null) return Vector2.zero;
			var canvas = target.GetComponentInParent<Canvas>();
			Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
			return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
		}
	}
}
