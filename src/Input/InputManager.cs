using System;
using System.Collections.Generic;
using System.Text;

namespace ATSAccessibility.Input {
	/// <summary>
	/// Registry and per-frame poll of the mod's actions, ticked from the module's Tick. Actions live in
	/// CATEGORIES (<see cref="InputCategory"/>): each frame the live categories are the union of every
	/// active screen's declared list, walked focus-first (the focused screen's deepest child down to the
	/// base screen) so a deeper screen's categories take priority, until an
	/// <see cref="ATSAccessibility.Screens.Screen.Exclusive"/> screen, which blocks everything below
	/// it; plus Global. An identical chord in two live categories resolves to the higher-priority one
	/// (the lower twin is SHADOWED). UI-category presses dispatch into the active navigator first;
	/// every other press fires its handler directly. With focus mode off only Global is live, so the
	/// game keeps its own keys.
	///
	/// The dev server drives the same dispatch point with <see cref="Inject"/>: the game window never
	/// has focus during automated tests, so no physical key ever reaches the game there.
	/// </summary>
	public static class InputManager {
		private static readonly List<InputAction> _actions = new List<InputAction>();
		public static IReadOnlyList<InputAction> Actions => _actions;

		/// <summary>Set by the layer that knows the game's text fields: true while the player is typing
		/// in one, so the mod stands down and the keys reach the field. Null means never.</summary>
		public static Func<bool> TypingInGameField;

		/// <summary>True while a mod-driven text entry owns the keyboard; the mod stands down.</summary>
		public static bool SuppressInput;

		/// <summary>True while an injected action is being dispatched (dev server). Code that reads
		/// physical key state to decide what a press means (the type-ahead's held arrows) checks this.</summary>
		public static bool Injecting { get; private set; }

		/// <summary>Register an action. <paramref name="labelKey"/> is the string-table key of its
		/// spoken name, in the registering area's table. A duplicate <paramref name="key"/> is a
		/// programming error and throws, so it fails the module load visibly.</summary>
		public static InputAction Register(string key, string labelKey, InputCategory category, Action onPerformed = null) {
			for (int i = 0; i < _actions.Count; i++)
				if (_actions[i].Key == key) throw new InvalidOperationException("input action registered twice: " + key);
			var action = new InputAction(key, labelKey) { Category = category };
			if (onPerformed != null) action.Performed += onPerformed;
			_actions.Add(action);
			return action;
		}

		/// <summary>The action with this key, or null.</summary>
		public static InputAction Find(string key) {
			for (int i = 0; i < _actions.Count; i++)
				if (_actions[i].Key == key) return _actions[i];
			return null;
		}

		// The frame's live state, rebuilt at the top of Tick.
		private static readonly List<InputCategory> _activeCats = new List<InputCategory>();
		private static readonly HashSet<InputBinding> _live = new HashSet<InputBinding>();
		private static readonly Dictionary<string, int> _chordRank = new Dictionary<string, int>();

		/// <summary>This frame's live categories in priority order (Global last unless a screen lists it).</summary>
		public static IReadOnlyList<InputCategory> ActiveCategories => _activeCats;

		/// <summary>Whether a category is live this frame.</summary>
		public static bool IsLive(InputCategory category) => _activeCats.Contains(category);

		/// <summary>Whether the action with this key is held through a LIVE (unshadowed, active-category)
		/// binding, for per-frame polling such as a held cursor key. A held key stops counting the
		/// instant a higher claim takes the chord.</summary>
		public static bool Held(string key) {
			var a = Find(key);
			return a != null && HeldLive(a);
		}

		private static bool JustPressedLive(InputAction a) {
			for (int i = 0; i < a.Bindings.Count; i++)
				if (_live.Contains(a.Bindings[i]) && a.Bindings[i].JustPressed()) return true;
			return false;
		}

		private static bool HeldLive(InputAction a) {
			for (int i = 0; i < a.Bindings.Count; i++)
				if (_live.Contains(a.Bindings[i]) && a.Bindings[i].Held()) return true;
			return false;
		}

		// Live categories = the union of every active screen's declaration, walked focus-first (so a
		// deeper screen's categories rank higher), stopping at the first Exclusive screen, plus Global;
		// focus mode off = Global only. Then walk categories in priority order marking bindings live,
		// shadowing any identical chord already claimed by a higher-priority category. Same-category
		// duplicates are both live (the rebind capture prevents them; first wins).
		private static void RebuildLive() {
			_activeCats.Clear();
			if (FocusMode.Active) {
				foreach (var screen in ATSAccessibility.Screens.ScreenManager.FocusedFirst()) {
					var cats = screen.InputCategories;
					if (cats != null)
						foreach (var c in cats)
							if (!_activeCats.Contains(c)) _activeCats.Add(c);
					if (screen.Exclusive) break;
				}
			}
			if (!_activeCats.Contains(InputCategory.Global)) _activeCats.Add(InputCategory.Global);

			_live.Clear();
			_chordRank.Clear();
			for (int rank = 0; rank < _activeCats.Count; rank++) {
				var cat = _activeCats[rank];
				for (int i = 0; i < _actions.Count; i++) {
					var a = _actions[i];
					if (a.Category != cat) continue;
					for (int j = 0; j < a.Bindings.Count; j++) {
						var b = a.Bindings[j];
						var chord = b.Chord;
						if (_chordRank.TryGetValue(chord, out int owner)) {
							if (owner < rank) continue; // shadowed by a higher category
						} else _chordRank[chord] = rank;
						_live.Add(b);
					}
				}
			}
		}

		// Why the mod is not reading keys this frame, or null when it is.
		private static string StandDownReason() {
			bool typing = false;
			try {
				typing = TypingInGameField != null && TypingInGameField();
			} catch (Exception e) {
				Main.Log?.Error("[input] TypingInGameField threw: " + e.Message);
			}
			if (typing) return "typing in a game text field";
			if (SuppressInput) return "a mod text entry owns the keyboard";
			var current = ATSAccessibility.Screens.ScreenManager.Current;
			if (current != null && current.CapturesRawInput) return "screen " + current.Key + " captures raw input";
			return null;
		}

		public static void Tick() {
			TypedText.Tick();
			RebuildLive(); // this frame's category claims and chord shadowing

			string standDown = StandDownReason();
			DrainInjection(standDown);
			if (standDown != null) return;

			// Typematic repeat: fire once, pause, then repeat while held, at the user's own OS
			// keyboard delay and rate.
			float now = UnityEngine.Time.unscaledTime;
			float initialDelay = OsKeyboard.InitialDelay;
			float repeatInterval = OsKeyboard.RepeatInterval;
			for (int i = 0; i < _actions.Count; i++) {
				var action = _actions[i];
				bool held = HeldLive(action);

				bool fire = false;
				if (JustPressedLive(action)) {
					fire = true;
					action.NextRepeatTime = now + initialDelay;
				} else if (action.Repeats && held && action.NextRepeatTime > 0f && now >= action.NextRepeatTime) {
					// Held past the delay: auto-repeat, at most one step per frame. The
					// NextRepeatTime > 0 guard repeats only an action that was actually pressed this
					// hold, not one that became held because a shared key's modifier was released
					// (releasing Shift while holding Tab must not fire a stray forward Tab).
					fire = true;
					action.NextRepeatTime = now + repeatInterval;
				}
				if (!held) action.NextRepeatTime = 0f;

				if (fire) Dispatch(action);
			}
		}

		// The one dispatch point for a press, real or injected: UI presses go to the navigator first;
		// whatever it does not consume fires the action's handler. Returns true when the navigator took it.
		private static bool Dispatch(InputAction action) {
			bool consumed = false;
			try {
				consumed = action.Category == InputCategory.UI
					&& ATSAccessibility.UI.Navigation.DispatchJustPressed(action);
				if (!consumed) action.InvokePerformed();
			} catch (Exception e) {
				Main.Log?.Error("[input] " + action.Key + " threw: " + e);
			}
			return consumed;
		}

		// ---- injection (dev server) ----

		private static readonly Queue<string> _injected = new Queue<string>();

		/// <summary>The outcome of the most recently drained injected action.</summary>
		public static string LastInjectOutcome { get; private set; }

		/// <summary>Injected actions queued but not yet dispatched.</summary>
		public static int PendingInjections => _injected.Count;

		/// <summary>Queue an action key (for example "ui.down") to be dispatched as if one of its keys
		/// had just been pressed. The queue drains one action per frame inside <see cref="Tick"/>, at the
		/// production dispatch point, under the same live-category and shadowing rules as a real key.
		/// Returns "queued", or for an unknown key a message listing every registered action key; the
		/// outcome of a queued action lands in <see cref="LastInjectOutcome"/> once dispatched:
		/// "consumed by navigator", "performed", "not live (category X not active)", "not live
		/// (shadowed by Y)", or "standing down: ...".</summary>
		public static string Inject(string actionKey) {
			if (Find(actionKey) == null) {
				var sb = new StringBuilder("unknown action: " + actionKey + "\nregistered:");
				foreach (var a in _actions) sb.Append(' ').Append(a.Key);
				return sb.ToString();
			}
			_injected.Enqueue(actionKey);
			return "queued";
		}

		/// <summary>Feed characters to the type-ahead's typed-text source, as if typed this frame.</summary>
		public static void InjectText(string chars) => TypedText.Inject(chars);

		private static void DrainInjection(string standDown) {
			if (_injected.Count == 0) return;
			string key = _injected.Dequeue();
			var action = Find(key);
			if (action == null) { LastInjectOutcome = "unknown action: " + key; return; }
			if (standDown != null) { LastInjectOutcome = "standing down: " + standDown; return; }
			if (!IsLive(action.Category)) {
				LastInjectOutcome = "not live (category " + action.Category + " not active)";
				return;
			}
			string shadow = ShadowOwner(action);
			if (shadow != null) {
				LastInjectOutcome = "not live (shadowed by " + shadow + ")";
				return;
			}
			Injecting = true;
			try {
				LastInjectOutcome = Dispatch(action) ? "consumed by navigator" : "performed";
			} finally {
				Injecting = false;
			}
		}

		// An action whose every binding is shadowed would never fire from a real key: name the action
		// that owns its chord. An action with no bindings is live by category alone.
		private static string ShadowOwner(InputAction action) {
			if (action.Bindings.Count == 0) return null;
			for (int i = 0; i < action.Bindings.Count; i++)
				if (_live.Contains(action.Bindings[i])) return null;
			string chord = action.Bindings[0].Chord;
			foreach (var a in _actions)
				foreach (var b in a.Bindings)
					if (b.Chord == chord && _live.Contains(b)) return a.Key;
			return "another category";
		}

		/// <summary>Forget every action, hook and queued injection, and drop the keyboard subscription.
		/// Called from module Dispose, so loading the module again cannot register anything twice.</summary>
		public static void Reset() {
			_actions.Clear();
			_activeCats.Clear();
			_live.Clear();
			_chordRank.Clear();
			_injected.Clear();
			LastInjectOutcome = null;
			TypingInGameField = null;
			SuppressInput = false;
			Injecting = false;
			TypedText.Shutdown();
		}
	}
}
