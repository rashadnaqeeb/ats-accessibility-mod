using Eremite;
using Eremite.View.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace ATSAccessibility.UI.Controls {
	/// <summary>The game's three click modifiers, by the names of its input actions. The keys are
	/// the player's to rebind: by default More is Shift, Control is Ctrl, Alternative is Alt.</summary>
	public enum ClickModifier { None, More, Control, Alternative }

	/// <summary>
	/// Presses the game's live controls with a real pointer click sent through Unity's event
	/// system, so the control's own handlers run: its listeners, its click and failed-click
	/// sounds, its tutorial locks. This is the mod's only way to activate a game control; a screen
	/// never calls the service the control would have called.
	///
	/// What each kind of control does with the click:
	/// - Unity's Button and Toggle act on a left click when shown and interactable.
	/// - The game's ButtonAdv ignores Unity's interactable flag and the mouse button. It asks its
	///   own <c>CanInteract</c>: when that is false it plays its failed-click sound and raises its
	///   failed-click event, so a refusing ButtonAdv is still clicked.
	/// - MultiButton has left, right and middle listeners and checks its own interactable flag.
	/// - AmountButton (the trade amount steps) acts on pointer up.
	/// - ChargedButton needs the pointer held down: see <see cref="Hold"/>.
	///
	/// <see cref="Left"/> and <see cref="Right"/> answer whether the control could be used, so the
	/// caller can speak the refusal when it could not.
	/// </summary>
	public static class Press {
		/// <summary>Left click. False when the control could not be used (see <see cref="CanPress"/>).</summary>
		public static bool Left(Component control) => Click(control, PointerEventData.InputButton.Left);

		/// <summary>Left click as if the player held one of the game's click modifiers. The game's
		/// click handlers ask its input service, at the moment of the click, whether Shift, Ctrl or
		/// Alt is down (ten at a time on a recipe limit, "everywhere" on a priority, the next
		/// priority on an ingredient). For the length of this click the service answers yes for
		/// that one modifier (<see cref="Simulates"/>, read by the mod's patch on the service), so
		/// the game's own handler takes its modified path. Nothing is pressed for real and no
		/// game state is written by the mod.</summary>
		public static bool Left(Component control, ClickModifier modifier) {
			_modifier = modifier;
			try {
				return Left(control);
			} finally {
				_modifier = ClickModifier.None;
			}
		}

		private static ClickModifier _modifier;

		/// <summary>True for the length of a click sent with a modifier. The game's modifiers are
		/// then answered from <see cref="Simulates"/> alone, whatever keys are really held.</summary>
		public static bool SendingModified => _modifier != ClickModifier.None;

		/// <summary>Whether this is one of the game's three click modifier actions.</summary>
		public static bool IsModifier(UnityEngine.InputSystem.InputAction action) {
			var config = MB.InputConfig;
			return action == config.InputModifierMore || action == config.InputModifierControl || action == config.InputModifierAlternative;
		}

		/// <summary>Whether this modifier action of the game's counts as held right now because the
		/// mod is sending a modified click.</summary>
		public static bool Simulates(UnityEngine.InputSystem.InputAction action) {
			var config = MB.InputConfig;
			switch (_modifier) {
				case ClickModifier.More: return action == config.InputModifierMore;
				case ClickModifier.Control: return action == config.InputModifierControl;
				case ClickModifier.Alternative: return action == config.InputModifierAlternative;
				default: return false;
			}
		}

		/// <summary>Right click, for controls that have one (MultiButton).</summary>
		public static bool Right(Component control) => Click(control, PointerEventData.InputButton.Right);

		/// <summary>Whether a click would do the control's job now: it exists, is shown and enabled,
		/// nothing above it blocks it, and its own gate is open (Unity's interactable chain, a
		/// ButtonAdv's <c>CanInteract</c>).</summary>
		public static bool CanPress(Component control) {
			if (!CanReceive(control)) return false;
			if (control is ButtonAdv adv) return adv.CanInteract;
			var selectable = control as Selectable ?? control.GetComponent<Selectable>();
			if (selectable is ButtonAdv inner) return inner.CanInteract;
			return selectable == null || selectable.IsInteractable();
		}

		/// <summary>The enabled state a node over this control says: it can be used, or the game is
		/// not showing it at all. A control the game has just hidden is going away with the next
		/// render and must not be read as "disabled" until then. Use this, not <see cref="CanPress"/>,
		/// for a node's enabled part.</summary>
		public static bool Usable(Component control) => !GraphBuilderControls.Shown(control) || CanPress(control);

		/// <summary>Whether Unity would deliver a click to the control at all: it exists, its object
		/// is shown, the component is enabled (some views disable the Button component instead of
		/// its interactable flag), and no CanvasGroup above it has switched interaction or raycasts
		/// off (the tutorial does that to lock the interface).</summary>
		public static bool CanReceive(Component control) {
			if (control == null || !control.gameObject.activeInHierarchy) return false;
			if (control is Behaviour behaviour && !behaviour.isActiveAndEnabled) return false;
			for (Transform t = control.transform; t != null; t = t.parent) {
				var group = t.GetComponent<CanvasGroup>();
				if (group == null || !group.enabled) continue;
				if (!group.interactable || !group.blocksRaycasts) return false;
				if (group.ignoreParentGroups) break;
			}
			return true;
		}

		/// <summary>Send pointer down, up and click to the control's GameObject. Returns whether the
		/// control could be used. A control that cannot be used gets no click, except a ButtonAdv
		/// that can receive one: it answers with its own failed-click sound and event.</summary>
		public static bool Click(Component control, PointerEventData.InputButton button) {
			bool usable = CanPress(control);
			if (!usable && !(CanReceive(control) && AsButtonAdv(control) != null)) return false;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return false;

			var target = control.gameObject;
			var data = Pointer(eventSystem, target, button);
			ExecuteEvents.Execute(target, data, ExecuteEvents.pointerDownHandler);
			ExecuteEvents.Execute(target, data, ExecuteEvents.pointerUpHandler);
			ExecuteEvents.Execute(target, data, ExecuteEvents.pointerClickHandler);
			ClearSelection(eventSystem);
			return usable;
		}

		private static ButtonAdv AsButtonAdv(Component control) => control as ButtonAdv ?? control.GetComponent<ButtonAdv>();

		// Pointer down selects a Selectable, and the game's UI module sends Enter to the selected
		// object later in the same frame. The key that caused this press must not press anything
		// again: not this control, and not one the click handler selected in its place. A text
		// field the click put the caret in keeps its selection.
		private static void ClearSelection(EventSystem eventSystem) {
			if (eventSystem.currentSelectedGameObject != null && !GameState.TypingInField) eventSystem.SetSelectedGameObject(null);
		}

		private static PointerEventData Pointer(EventSystem eventSystem, GameObject target, PointerEventData.InputButton button) {
			return new PointerEventData(eventSystem) {
				button = button,
				clickCount = 1,
				position = ScreenCentre(target),
				pointerPress = target,
				rawPointerPress = target,
				pointerClick = target,
				selectedObject = target,
				eligibleForClick = true,
				pointerCurrentRaycast = new RaycastResult { gameObject = target },
				pointerPressRaycast = new RaycastResult { gameObject = target },
			};
		}

		private static Vector2 ScreenCentre(GameObject target) {
			var rect = target.transform as RectTransform;
			if (rect == null) return Vector2.zero;
			var canvas = target.GetComponentInParent<Canvas>();
			Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
			return RectTransformUtility.WorldToScreenPoint(camera, rect.TransformPoint(rect.rect.center));
		}

		// ---- the pointer over a control ----

		/// <summary>Tell an object the pointer has come over it, through Unity's event system, as
		/// the mouse would. For the game's views that act on what the mouse is over (the goods ring
		/// marks the good under the pointer).</summary>
		public static void PointerEnter(Component target) => Hover(target, ExecuteEvents.pointerEnterHandler);

		/// <summary>Tell an object the pointer has left it.</summary>
		public static void PointerExit(Component target) => Hover(target, ExecuteEvents.pointerExitHandler);

		private static void Hover<T>(Component target, ExecuteEvents.EventFunction<T> handler) where T : IEventSystemHandler {
			var eventSystem = EventSystem.current;
			if (target == null || eventSystem == null || !target.gameObject.activeInHierarchy) return;
			ExecuteEvents.Execute(target.gameObject, Pointer(eventSystem, target.gameObject, PointerEventData.InputButton.Left), handler);
		}

		// ---- hold to confirm (ChargedButton) ----

		private static ChargedButton _held;
		private static PointerEventData _heldPointer;
		private static bool _heldUntilDone;

		/// <summary>Start holding a ChargedButton (a button the game makes the player hold down,
		/// about a second, before it acts). The pointer goes down now and stays down while the
		/// player keeps the press key held; the button fires by itself when charged. Letting go
		/// early releases the pointer, which cancels the charge as it does for the mouse. With
		/// <paramref name="untilDone"/> the pointer stays down until the button fires, whatever the
		/// key does. Returns false when the button cannot be used.</summary>
		public static bool Hold(ChargedButton button, bool untilDone = false) {
			Release();
			if (!CanPress(button)) return false;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return false;
			_held = button;
			_heldPointer = Pointer(eventSystem, button.gameObject, PointerEventData.InputButton.Left);
			_heldUntilDone = untilDone;
#if DEBUG
			// An injected press has no key to keep down.
			_heldUntilDone |= ATSAccessibility.Input.InputManager.Injecting;
#endif
			ExecuteEvents.Execute(button.gameObject, _heldPointer, ExecuteEvents.pointerDownHandler);
			ClearSelection(eventSystem);
			return true;
		}

		/// <summary>Per frame: end a hold when the button fired, went away, or the player let go.</summary>
		public static void Tick() {
			if (_held == null && _heldPointer == null) return;
			bool charging = _held != null && _held.isActiveAndEnabled && _held.isCharging;
			bool keyDown = _heldUntilDone || ATSAccessibility.Input.InputManager.Held("ui.activate");
			if (!charging || !keyDown) Release();
		}

		/// <summary>Let go of a held button. Also called on module unload.</summary>
		public static void Release() {
			var button = _held;
			var pointer = _heldPointer;
			_held = null;
			_heldPointer = null;
			if (button != null && pointer != null) ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerUpHandler);
		}
	}
}
