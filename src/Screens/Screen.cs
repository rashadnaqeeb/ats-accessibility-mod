using System.Collections.Generic;
using ATSAccessibility.UI;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// Base for a navigable screen. A screen says when it is showing (<see cref="IsActive"/>, polled
	/// every frame against the live game), where it sits (<see cref="Layer"/>), and what it contains
	/// (<see cref="Build"/>, declared fresh from the live game on every render). Register one instance
	/// per screen with <see cref="ScreenManager.Register"/> from an area's registration class.
	///
	/// Lifecycle (dispatched by ScreenManager from the stack diff): OnPush (entered the stack), then
	/// OnFocus (became the focused screen); OnUnfocus, then OnPop on the way out. A covered screen
	/// gets OnUnfocus and, when uncovered, OnFocus without another OnPush, so its remembered focus
	/// survives.
	///
	/// Input is owned by the active Navigator (Navigation.Active), which ScreenManager attaches to
	/// the focused screen.
	/// </summary>
	public abstract class Screen {
		/// <summary>Screen-level actions (Back/Escape handlers and the like), dispatched by id.</summary>
		public virtual IEnumerable<ElementAction> GetActions() { yield break; }

		/// <summary>Find an advertised action by id and execute it. Returns true if found.</summary>
		public bool InvokeAction(string id) {
			foreach (var a in GetActions())
				if (a.Id == id) { a.Execute(); return true; }
			return false;
		}

		/// <summary>Stable identity used for stack diffing and the dev server ("popup.newcomers").</summary>
		public abstract string Key { get; }

		/// <summary>The screen's graph declaration — IMMEDIATE MODE: the navigator calls this on every
		/// render; declare controls fresh from live game state each call (no retained tree, no rebuild
		/// bookkeeping); focus persists by <see cref="ATSAccessibility.UI.Graph.ControlId"/> identity.
		/// Declare nothing while the screen's content doesn't exist yet (a raw-capture screen declares
		/// nothing at all).</summary>
		public virtual void Build(ATSAccessibility.UI.Graph.GraphBuilder b) { }

		/// <summary>Keep this screen's per-screen nav state (focus, stop memory, tree expansion) when it
		/// POPS off the stack. Default false: closing a window resets it, and reopening starts fresh.
		/// Override true where popping isn't really closing (a panel the game hides for a moment) or
		/// where resuming your place is the point (a history log).</summary>
		public virtual bool KeepStateOnPop => false;

		/// <summary>The Tab-stop initial focus lands on when the screen first gains a cursor (a screen
		/// opening on its content rather than a header that stays first in Tab order). Null = the
		/// graph's start node. Declarative, so unlike a FocusStop request it can't be lost to the
		/// attach that follows OnPush.</summary>
		public virtual object InitialFocusStop => null;

		/// <summary>What the look key (F2) describes on a line that is about nothing with a look: what
		/// the screen shows, the most fitting first.</summary>
		public virtual IEnumerable<object> LookThings { get { yield break; } }

		/// <summary>Whether F2 looks no further than this screen: the screens under it are not what
		/// the focused line is about (a details page over a window).</summary>
		public virtual bool LooksStopHere => false;

		/// <summary>Spoken when the screen gains focus. Null/empty = silent.</summary>
		public virtual string ScreenName => null;

		/// <summary>Stack layer: higher sits on top. 0 = base screens (main menu, settlement, world map),
		/// then panels and windows, then popups, then the mod's own menus. ScreenManager orders the
		/// active screens by layer; the highest is the focused one.</summary>
		public virtual int Layer => 0;

		/// <summary>Is this screen currently showing? Evaluated every frame.</summary>
		public abstract bool IsActive();

		/// <summary>When true, the screen starts with NO focused element: the arrows fall through to
		/// the screen's other categories (the map cursor), and Tab ENTERS the screen's element tree (the
		/// HUD). Tabbing past the ends, or Escape, returns to this unfocused state. Used by the
		/// settlement and world map screens.</summary>
		public virtual bool StartUnfocused => false;

		/// <summary>
		/// When true (and this is the focused screen), InputManager stops dispatching so raw
		/// keys reach the game (e.g. the key-binding capture dialog, which reads input itself).
		/// </summary>
		public virtual bool CapturesRawInput => false;

		/// <summary>Whether typing letters runs the type-ahead search over the focused region. Off where
		/// letters are map shortcuts.</summary>
		public virtual bool AllowsTypeahead => true;

		/// <summary>The screen is a line the player types into: typed characters are its text and fire
		/// no key binding (the question mark for help).</summary>
		public virtual bool TakesTypedText => false;

		private static readonly ATSAccessibility.Input.InputCategory[] UiOnly = { ATSAccessibility.Input.InputCategory.UI };

		/// <summary>The input categories this screen uses while it's the TOP screen, in priority order
		/// (an identical chord in two categories resolves to the earlier one). Default: plain UI
		/// navigation. The settlement screen adds Settlement and flips the order with HUD focus.</summary>
		public virtual System.Collections.Generic.IReadOnlyList<ATSAccessibility.Input.InputCategory> InputCategories => UiOnly;

		/// <summary>When true, this screen blocks the input categories of screens BELOW it in the stack:
		/// only its own <see cref="InputCategories"/> (plus Global) stay live — a true modal that owns the
		/// keyboard. Default false: a screen claims just its declared categories and lets lower screens'
		/// categories pass through.</summary>
		public virtual bool Exclusive => false;

		/// <summary>A category whose Shift-and-letter keys stay live while this screen is focused,
		/// though the category itself is not (the map's jumps into its HUD, Shift+O for orders, while
		/// a HUD list has the focus). Plain letters still go to the type-ahead. Null for none.</summary>
		public virtual ATSAccessibility.Input.InputCategory? JumpKeys => null;

		/// <summary>Whether a game input action (one of <c>MB.InputConfig</c>'s) still reaches the game
		/// while this screen has the keyboard. Focus mode blocks the game's keys; a screen lists the few
		/// it wants the game to keep handling. Default: none.</summary>
		public virtual bool AllowsGameAction(UnityEngine.InputSystem.InputAction action) => false;

		/// <summary>A window the player opens from the map (orders, trade, recipes): leaving it returns
		/// to the unfocused map, not to the HUD control that opened it.</summary>
		public virtual bool IsPlayerWindow => false;

		/// <summary>A window of the mod's own that takes over the screen (the mod menu, settings, the
		/// scanner's category editor). Opening and closing one plays the game's popup sounds. Not for a
		/// screen over a game view, where the game plays its own, nor for a reader, prompt or option list.</summary>
		public virtual bool IsModWindow => false;

		public virtual void OnPush() { }

		/// <summary>Whether Enter on a plain line does the one thing there is to do on this screen: it
		/// presses the only control, or with none goes back.</summary>
		public virtual bool EnterDoesOnlyOption => true;

		/// <summary>The control Enter on a plain line presses, when the screen has an obvious one among
		/// several. Null = none.</summary>
		public virtual ATSAccessibility.UI.Graph.ControlId DefaultOption => null;

		/// <summary>Whether the screen can be closed by something other than this control, its only
		/// one: then the control is a choice, and Enter on a plain line must not make it.</summary>
		public virtual bool HasCloseBeside(ATSAccessibility.UI.Graph.ControlId only) => false;

		/// <summary>On a map screen: the Tab stop focus was in has emptied, and nothing is focused now.</summary>
		public virtual void OnStopGone() { }

		public virtual void OnFocus() {
			// Screen-change announcement, queued after whatever was speaking. The navigator separately
			// announces the focused element within the screen.
			if (ScreenManager.ReturningFromChild) return; // back from its own list or details: no name again
			// Back from a popup or picker that was over it: the same, except for a screen that comes
			// back with nothing focused (a map), where the name is all there is to hear.
			if (ScreenManager.Regained && !StartUnfocused) return;
			if (!string.IsNullOrEmpty(ScreenName))
				Tts.Speak(ScreenName);
		}

		public virtual void OnUnfocus() { }
		public virtual void OnPop() { }
		/// <summary>Per-frame update for the ACTIVE (top) screen, dispatched by ScreenManager.</summary>
		public virtual void OnUpdate() { }

		// ---- child screen tree (mod-driven sub-screens within a screen) ----
		// A screen can host a single ActiveChild (which can host its own child, forming a chain): a
		// dropdown's choice list, a details reader, a drill-in. The focused screen is the chain's
		// deepest. The poll-driven OUTER stack lives in ScreenManager; these children are pushed/removed
		// imperatively by their parent. ScreenManager re-syncs focus each frame, so a push/remove here is
		// picked up automatically; removing an outer screen disposes its whole child subtree.

		/// <summary>The screen hosting this one as a child, or null for an outer (poll-driven) screen.</summary>
		public Screen ParentScreen { get; private set; }

		/// <summary>The screen that pushed this one as a child. Unlike <see cref="ParentScreen"/> it
		/// is kept after the child is removed, so the manager can tell where focus is returning from.</summary>
		public Screen OpenedFrom { get; private set; }

		/// <summary>This screen's single active child sub-screen, or null.</summary>
		public Screen ActiveChild { get; private set; }

		/// <summary>The deepest screen in this chain (this screen if it has no active child).</summary>
		public Screen DeepestActiveScreen() {
			var s = this;
			while (s.ActiveChild != null) s = s.ActiveChild;
			return s;
		}

		/// <summary>Push a sub-screen as this screen's active child (replacing any existing child). The
		/// child becomes the focused screen; ScreenManager re-syncs focus on its next tick.</summary>
		public void PushChild(Screen child) {
			if (child == null || child == ActiveChild) return;
			if (ActiveChild != null) RemoveChild(ActiveChild);
			child.ParentScreen = this;
			child.OpenedFrom = this;
			ActiveChild = child;
			ScreenManager.Safe(child.OnPush, child, "OnPush");
		}

		/// <summary>Remove this screen's active child, disposing its whole subtree first (deepest-first
		/// OnPop). Focus falls back to this screen on the next ScreenManager tick.</summary>
		public void RemoveChild(Screen child) {
			if (child == null || ActiveChild != child) return;
			if (child.ActiveChild != null) child.RemoveChild(child.ActiveChild); // recurse: grandchildren first
			// A throwing child still leaves: the unlink below always runs, so the chain never keeps a
			// half-removed screen.
			ScreenManager.Forget(child);
			ScreenManager.Safe(child.OnPop, child, "OnPop");
			ScreenManager.Safe(() => ATSAccessibility.UI.Navigation.ScreenClosed(child), child, "ScreenClosed");
			child.ParentScreen = null;
			ActiveChild = null;
		}
	}
}
