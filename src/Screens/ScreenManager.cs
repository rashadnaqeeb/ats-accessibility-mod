using System;
using System.Collections.Generic;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// Resolves the active screen stack each frame by polling every registered screen's
	/// <see cref="Screen.IsActive"/> against the live game (poll and diff: no game events to miss,
	/// nothing cached), and dispatches lifecycle events. The stack is ordered bottom to top by
	/// <see cref="Screen.Layer"/>; the focused screen is the top one's deepest child
	/// (<see cref="Screen.PushChild"/>). Ticked from the module's Tick.
	/// </summary>
	public static class ScreenManager {
		private static readonly List<Screen> _registered = new List<Screen>();
		private static List<Screen> _stack = new List<Screen>();
		private static Screen _focused; // the deepest screen the navigator is currently attached to

		/// <summary>True while focus is coming back to a screen from a child it opened (a dropdown's
		/// list, the details reader): the player never left the screen, so its name is not repeated.</summary>
		public static bool ReturningFromChild { get; private set; }

		/// <summary>True while focus is coming back to a screen that stayed on the stack while
		/// something over it had the focus: a popup or a picker opened from it has closed. The player
		/// never left the screen, so its name is not said again; the control focus returns to is.</summary>
		public static bool Regained { get; private set; }

		// The screens that have had the focus since they came onto the stack.
		private static readonly HashSet<Screen> _hadFocus = new HashSet<Screen>();

		/// <summary>A screen left the stack, or a child screen was removed: next time it is new.</summary>
		internal static void Forget(Screen screen) => _hadFocus.Remove(screen);

		/// <summary>The focused screen: the deepest active child of the top outer screen (the top itself
		/// when no child screens are pushed).</summary>
		public static Screen Current => _stack.Count > 0 ? _stack[_stack.Count - 1].DeepestActiveScreen() : null;

		/// <summary>The outer screens, bottom to top.</summary>
		public static IReadOnlyList<Screen> Stack => _stack;

		/// <summary>Every registered screen, in registration order.</summary>
		public static IReadOnlyList<Screen> Registered => _registered;

		/// <summary>Active screens in focus-priority order: the focused screen first (the top outer
		/// screen's deepest child), then outward and down to the base screen. The input layer walks this
		/// order, so a deeper screen's categories shadow a shallower one's.</summary>
		public static IEnumerable<Screen> FocusedFirst() {
			var into = new List<Screen>();
			FocusedFirst(into);
			return into;
		}

		/// <summary><see cref="FocusedFirst()"/> into a list the caller keeps, which is cleared
		/// first: it is asked every frame, and must not make garbage.</summary>
		public static void FocusedFirst(List<Screen> into) {
			into.Clear();
			for (int i = _stack.Count - 1; i >= 0; i--) {
				int start = into.Count;
				for (var s = _stack[i]; s != null; s = s.ActiveChild) into.Add(s); // outer to deepest
				into.Reverse(start, into.Count - start);                             // deepest to outer
			}
		}

		/// <summary>While this answers true no screen is active, whatever each screen says: the game is
		/// showing something over everything (its loading screen). Set by the module at load.</summary>
		public static Func<bool> Suspended;

		/// <summary>The lowest layer that may be active this frame, or null for no limit. Screens on a
		/// lower layer count as inactive. Set by the popup layer: while the game shows a popup no mod
		/// screen covers, every screen under it stands aside, so the game keeps its own keys there
		/// instead of the mod holding the keyboard over something it cannot read.</summary>
		public static Func<int> Floor;

		private static int _arrivalFrame = -1;
		private static readonly List<Screen> _restart = new List<Screen>();

		/// <summary>Start a screen afresh in place, from next tick on: its navigation state is
		/// dropped, it is popped and pushed again, and when focused it is focused again, so its name
		/// is spoken and focus goes to the top. The screens under it are not touched. For a view
		/// that turned to a new subject.</summary>
		internal static void Restart(Screen screen) {
			if (screen != null && !_restart.Contains(screen)) _restart.Add(screen);
		}

		private static void ApplyRestarts() {
			if (_restart.Count == 0) return;
			var due = new List<Screen>(_restart);
			_restart.Clear();
			foreach (var s in due) {
				if (!_stack.Contains(s)) continue;
				bool focused = _focused != null && ReferenceEquals(s, OuterOf(_focused));
				if (focused) {
					var f = _focused;
					Safe(() => f.OnUnfocus(), f, "OnUnfocus");
					ATSAccessibility.UI.Navigation.Attach(null); // the next attach is a new screen
					_focused = null;
				}
				Safe(() => PopTree(s), s, "pop");
				ATSAccessibility.UI.Navigation.ScreenClosed(s); // even a screen that keeps its state
				Safe(() => s.OnPush(), s, "OnPush");
			}
		}

		private static Screen OuterOf(Screen s) {
			while (s.ParentScreen != null) s = s.ParentScreen;
			return s;
		}

		/// <summary>A view screen's view has just appeared and the screen counts from next frame
		/// (the game is still filling the view in). Called from that screen's IsActive.</summary>
		internal static void NoteArrival() => _arrivalFrame = UnityEngine.Time.frameCount;

		/// <summary>Add a screen to the poll. Call from an area's RegisterScreens. A screen that is only
		/// ever pushed as a child (<see cref="Screen.PushChild"/>) is not registered.</summary>
		public static void Register(Screen screen) {
			if (screen == null) return;
			foreach (var r in _registered)
				if (r.Key == screen.Key) {
					Main.Log?.Error("ScreenManager: screen key registered twice: " + screen.Key);
					return;
				}
			_registered.Add(screen);
		}

		public static void Tick() {
			Safe(UI.Controls.Press.Tick, null, "Press.Tick");         // a held button: fired, or let go
			Safe(UI.Controls.TextEntry.Tick, null, "TextEntry.Tick"); // typing in a game text field
			var desired = Resolve(); // poll the outer (game-driven) screens
			// A view screen is in its frame of waiting (see NoteArrival): the stack and the focus
			// stay as they were for this frame, and next frame's diff does it all at once.
			bool held = _arrivalFrame == UnityEngine.Time.frameCount;
			if (!held) {
				ApplyDiff(desired); // push/pop on the persistent stack
				ApplyRestarts();    // screens whose view turned to a new subject
				SyncFocus();        // focus the deepest screen
			}
			var cur = Current;
			// In a held frame the focused screen may be one whose view has already gone: it gets no
			// update, only its removal next frame.
			if (cur != null && held) {
				var outer = cur;
				while (outer.ParentScreen != null) outer = outer.ParentScreen;
				if (!desired.Contains(outer)) cur = null;
			}
			if (cur != null) Safe(() => cur.OnUpdate(), cur, "OnUpdate"); // may push/remove child screens
			SyncFocus();          // re-sync if OnUpdate (or this frame's input) changed the child tree
			Safe(WindowSounds, null, "WindowSounds");
			// Once the focused screen has built its content (some build lazily in OnUpdate),
			// make sure something is focused. No-op when focus already exists or the screen is meant to start
			// unfocused (the map). Also announces focus changes and watches live values.
			// In a held frame a focused screen whose view has gone is not watched either: its controls
			// are going away with it, and "disabled" must not be read for them.
			if (!held || cur != null) ATSAccessibility.UI.Navigation.EnsureFocus();
		}

		/// <summary>Active screens, ordered bottom (low layer) to top (high layer). The sort is stable,
		/// so screens on the same layer keep their registration order. A screen whose IsActive or
		/// Layer throws counts as inactive this frame.</summary>
		private static List<Screen> Resolve() {
			var active = _desired;
			active.Clear();
			_layers.Clear();
			if (SafeSuspended()) return active;
			int floor = SafeFloor();
			_underFloor.Clear();
			for (int i = 0; i < _registered.Count; i++) {
				var s = _registered[i];
				if (!SafeIsActive(s)) continue;
				int layer;
				try {
					layer = s.Layer;
				} catch (Exception e) {
					LogOnce("Screen.Layer threw for '" + s.Key + "': " + e.Message);
					continue;
				}
				if (layer < floor) { _underFloor.Add(s); continue; } // still showing, only standing aside
				// Insertion keeps the sort stable: after every screen of the same layer or lower.
				int at = active.Count;
				while (at > 0 && _layers[at - 1] > layer) at--;
				active.Insert(at, s);
				_layers.Insert(at, layer);
			}
			return active;
		}

		// Resolve's answer, kept from frame to frame so the poll makes no garbage, and its layers.
		private static readonly List<Screen> _desired = new List<Screen>();
		private static readonly List<int> _layers = new List<int>();

		private static bool SameAsStack(List<Screen> desired) {
			if (desired.Count != _stack.Count) return false;
			for (int i = 0; i < desired.Count; i++)
				if (!ReferenceEquals(desired[i], _stack[i])) return false;
			return true;
		}

		// Screens that are showing but stand aside under the floor this frame. One that leaves the
		// stack for that reason keeps its place: it comes back on the control the player left.
		private static readonly HashSet<Screen> _underFloor = new HashSet<Screen>();

		// The polls run every frame: a poll that keeps throwing is logged once, not sixty times a second.
		private static readonly HashSet<string> _logged = new HashSet<string>();

		private static void LogOnce(string message) {
			if (_logged.Count < 256 && _logged.Add(message)) Main.Log?.Error(message);
		}

		private static int SafeFloor() {
			try {
				return Floor != null ? Floor() : int.MinValue;
			} catch (Exception e) {
				LogOnce("ScreenManager.Floor threw: " + e.Message);
				return int.MinValue;
			}
		}

		private static bool SafeSuspended() {
			try {
				return Suspended != null && Suspended();
			} catch (Exception e) {
				LogOnce("ScreenManager.Suspended threw: " + e.Message);
				return false;
			}
		}

		// Read one screen property, logging a throw. False when it threw (value is then default).
		private static bool SafeRead<T>(Func<T> read, Screen s, string what, out T value) {
			try {
				value = read();
				return true;
			} catch (Exception e) {
				LogOnce("Screen." + what + " threw for '" + (s?.Key ?? "?") + "': " + e.Message);
				value = default(T);
				return false;
			}
		}

		private static bool SafeIsActive(Screen s) {
			try {
				return s.IsActive();
			} catch (Exception e) {
				LogOnce("Screen.IsActive threw for '" + s.Key + "': " + e.Message);
				return false;
			}
		}

		// Diff the polled active set against the persistent stack: pop outer screens that went inactive
		// (each with its whole child subtree, top to bottom) and push newly active ones (bottom to top).
		// The new stack is committed even when a hook throws, so the same screens never pop or push
		// again next frame.
		private static void ApplyDiff(List<Screen> desired) {
			if (SameAsStack(desired)) return;
			desired = new List<Screen>(desired); // Resolve's list is reused next frame
			try {
				for (int i = _stack.Count - 1; i >= 0; i--)
					if (!desired.Contains(_stack[i])) { var s = _stack[i]; Safe(() => PopTree(s), s, "pop"); }
				for (int i = 0; i < desired.Count; i++)
					if (!_stack.Contains(desired[i])) { var s = desired[i]; Safe(() => s.OnPush(), s, "OnPush"); }
			} finally {
				_stack = desired;
			}
		}

		// An outer screen leaving the stack disposes its child subtree (deepest first), then OnPops itself.
		private static void PopTree(Screen s) {
			if (s.ActiveChild != null) s.RemoveChild(s.ActiveChild);
			Forget(s);
			Safe(() => s.OnPop(), s, "OnPop");
			// Closing a screen clears its nav state (reopening starts fresh), except screens that opt out.
			SafeRead(() => s.KeepStateOnPop, s, "KeepStateOnPop", out bool keep);
			if (!keep && !_underFloor.Contains(s)) ATSAccessibility.UI.Navigation.ScreenClosed(s);
		}

		// Re-attach the navigator whenever the deepest (focused) screen changes, from an outer push/pop
		// or a child push/remove. Idempotent.
		private static void SyncFocus() {
			var cur = Current;
			if (ReferenceEquals(cur, _focused)) return;
			var prev = _focused;
			if (prev != null) Safe(() => prev.OnUnfocus(), prev, "OnUnfocus");
			ReturningFromChild = false;
			for (var s = prev; s != null && cur != null; s = s.OpenedFrom)
				if (ReferenceEquals(s.OpenedFrom, cur)) { ReturningFromChild = true; break; }
			// A screen that has had the focus since it came onto the stack is getting it back.
			Regained = cur != null && !_hadFocus.Add(cur);
			_focused = cur;
			if (cur != null) Safe(() => cur.OnFocus(), cur, "OnFocus"); // speaks the screen name
			// Bind the navigator; EnsureFocus announces the landing once content exists.
			ATSAccessibility.UI.Navigation.Attach(cur);
			// Closing a window the player opened from the map lands back on the map, not on the HUD
			// control that opened it.
			if (cur != null && prev != null
				&& SafeRead(() => cur.StartUnfocused, cur, "StartUnfocused", out bool unfocused) && unfocused
				&& SafeRead(() => prev.IsPlayerWindow, prev, "IsPlayerWindow", out bool window) && window)
				ATSAccessibility.UI.Navigation.Blur();
		}

		// The mod windows that were open after the last tick.
		private static List<Screen> _windows = new List<Screen>();

		// The game's popup sound when a mod window opens, its button click when one closes (the game
		// has no closing sound: what is heard there is the close button). The windows are compared once
		// a frame, so one key plays one sound however many windows it opens or closes. A window that
		// went only because what it stood on went (a loading screen, the map) is silent.
		private static void WindowSounds() {
			FocusedFirst(_focusedNow);
			var windows = _windowsSpare;
			windows.Clear();
			foreach (var s in _focusedNow)
				if (s.IsModWindow) windows.Add(s);
			var before = _windows;
			_windows = windows;
			_windowsSpare = before;
			if (AnyNotIn(windows, before))
				Eremite.MB.SoundsManager.PlaySoundEffect(Eremite.MB.Sounds.PopupShow);
			else if (!SafeSuspended() && AnyClosedAlone(before, windows))
				Eremite.MB.SoundsManager.PlayButtonSound();
		}

		// The lists WindowSounds swaps from frame to frame, so it makes no garbage.
		private static List<Screen> _windowsSpare = new List<Screen>();
		private static readonly List<Screen> _focusedNow = new List<Screen>();

		private static bool AnyNotIn(List<Screen> these, List<Screen> those) {
			foreach (var s in these)
				if (!those.Contains(s)) return true;
			return false;
		}

		// A window that closed by itself: it was not opened from a screen that has gone too.
		private static bool AnyClosedAlone(List<Screen> before, List<Screen> now) {
			foreach (var s in before)
				if (!now.Contains(s) && (s.OpenedFrom == null || _focusedNow.Contains(s.OpenedFrom))) return true;
			return false;
		}

		/// <summary>Run one screen hook, logging a throw instead of letting it escape the tick. Also
		/// used by <see cref="Screen"/> for its child screens' hooks.</summary>
		internal static void Safe(Action a, Screen s, string hook) {
			try { a(); } catch (Exception e) {
				// The stack is only written out for a new fault, not on every frame it repeats.
				string what = "Screen." + hook + " threw for '" + (s?.Key ?? "?") + "': ";
				if (_logged.Count < 256 && _logged.Add(what + UI.Graph.GraphErrors.Brief(e))) Main.Log?.Error(what + e);
			}
		}

		/// <summary>Pop every screen (children first, then top to bottom), unfocus, and forget every
		/// registration. Called from module Dispose, so the next Load registers into an empty manager.</summary>
		public static void Reset() {
			if (_focused != null) { var f = _focused; Safe(() => f.OnUnfocus(), f, "OnUnfocus"); }
			for (int i = _stack.Count - 1; i >= 0; i--) PopTree(_stack[i]);
			_stack = new List<Screen>();
			_windows = new List<Screen>();
			_windowsSpare = new List<Screen>();
			_desired.Clear();
			_layers.Clear();
			_registered.Clear();
			_focused = null;
			ReturningFromChild = false;
			Regained = false;
			_arrivalFrame = -1;
			_restart.Clear();
			_hadFocus.Clear();
			_underFloor.Clear();
			_logged.Clear();
			Suspended = null;
			Floor = null;
			Safe(UI.Controls.TextEntry.Reset, null, "TextEntry.Reset");
			Safe(UI.Controls.Press.Release, null, "Press.Release");
		}
	}
}
