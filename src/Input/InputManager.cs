using System;
using System.Collections.Generic;

namespace ATSAccessibility.Input {
	/// <summary>
	/// Registry and per-frame poll of the mod's actions, ticked from the module's Tick. Actions live in
	/// CATEGORIES (<see cref="InputCategory"/>): each frame the live categories are the union of every
	/// active screen's declared list, walked focus-first (the focused screen's deepest child down to the
	/// base screen) so a deeper screen's categories take priority, until an
	/// <see cref="ATSAccessibility.Screens.Screen.Exclusive"/> screen, which blocks everything below
	/// it; plus the loaded map's "anywhere" category and Global. An identical chord in two live categories resolves to the higher-priority one
	/// (the lower twin is SHADOWED). UI-category presses dispatch into the active navigator first;
	/// every other press fires its handler directly. With focus mode off only Global is live, so the
	/// game keeps its own keys.
	///
	/// Type-ahead letters shadow too: while the navigator's type-ahead is live, a key that types a
	/// character belongs to the search, so a lower category's binding on that key stands aside (see
	/// <see cref="TypesCharacter"/>).
	///
	/// In debug builds the dev server drives the same dispatch point with Inject: the game window
	/// never has focus during automated tests, so no physical key ever reaches the game there. Release
	/// builds contain no injection code.
	/// </summary>
	public static class InputManager {
		private static readonly List<InputAction> _actions = new List<InputAction>();
		public static IReadOnlyList<InputAction> Actions => _actions;

		/// <summary>Set by the layer that knows the game's text fields: true while the player is typing
		/// in one, so the mod stands down and the keys reach the field. Null means never.</summary>
		public static Func<bool> TypingInGameField;

		/// <summary>Set by the layer that knows the maps: the "anywhere" category of the map that is
		/// loaded, or null with none. Live whatever screen is up, while focus mode is on.</summary>
		public static Func<InputCategory?> MapAnywhere;

		/// <summary>True while a mod-driven text entry owns the keyboard; the mod stands down.</summary>
		public static bool SuppressInput;

#if DEBUG
		/// <summary>True while an injected action is being dispatched (dev server). Code that reads
		/// physical key state to decide what a press means (the type-ahead's held arrows) checks this.</summary>
		public static bool Injecting { get; private set; }
#endif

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

		/// <summary>The name of the first key an action has now ("Enter"), for a sentence that tells the
		/// player what to press. The localized "none" when it has no key.</summary>
		public static string KeyOf(string actionKey) {
			var action = Find(actionKey);
			return action == null || action.Bindings.Count == 0 ? Loc.T("common.key.none") : action.Bindings[0].DisplayName;
		}

		/// <summary><see cref="KeyOf"/> for several actions, as a list ("Up, Down, Left, Right").</summary>
		public static string KeysOf(params string[] actionKeys) => string.Join(", ", Array.ConvertAll(actionKeys, KeyOf));

		// The frame's live state, rebuilt at the top of Tick.
		private static readonly List<InputCategory> _activeCats = new List<InputCategory>();
		private static readonly HashSet<InputBinding> _live = new HashSet<InputBinding>();
		private static readonly Dictionary<string, int> _chordRank = new Dictionary<string, int>();

		/// <summary>This frame's live categories in priority order (Global last unless a screen lists it).</summary>
		public static IReadOnlyList<InputCategory> ActiveCategories => _activeCats;

		/// <summary>Whether a category is live this frame.</summary>
		public static bool IsLive(InputCategory category) => _activeCats.Contains(category);

		/// <summary>Whether a binding would fire its action this frame: its category is live and no
		/// higher claim has taken the chord.</summary>
		public static bool IsLive(InputBinding binding) => _live.Contains(binding);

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
		// deeper screen's categories rank higher), stopping at the first Exclusive screen, plus the loaded
		// map's "anywhere" category and Global;
		// focus mode off = Global only. Then walk categories in priority order marking bindings live,
		// shadowing any identical chord already claimed by a higher-priority category. Same-category
		// duplicates are both live (the rebind capture prevents them; first wins).
		//
		// The type-ahead rule: while the type-ahead is live (the navigator has focus on a screen that
		// allows it), every category ranked below UI loses its bindings on keys that type a character,
		// bare or with Shift alone, exactly as if UI had bound them: typing S searches and does not
		// also fire a map shortcut on S. Global ranks last unless a screen lists it, so the rule
		// covers it too. Ctrl and Alt chords and non-printing keys (F-keys, arrows, Enter) are untouched.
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
				var anywhere = LoadedMap();
				if (anywhere != null) _activeCats.Add(anywhere.Value);
			}
			if (!_activeCats.Contains(InputCategory.Global)) _activeCats.Add(InputCategory.Global);

			_live.Clear();
			_chordRank.Clear();
			_typeaheadShadowed.Clear();
			int uiRank = _activeCats.IndexOf(InputCategory.UI);
			bool typeahead = uiRank >= 0 && TypeaheadLive();
			bool charactersFree = CharactersFree();
			for (int rank = 0; rank < _activeCats.Count; rank++) {
				var cat = _activeCats[rank];
				for (int i = 0; i < _actions.Count; i++) {
					var a = _actions[i];
					if (a.Category != cat) continue;
					for (int j = 0; j < a.Bindings.Count; j++) {
						var b = a.Bindings[j];
						if (b is CharBinding && !charactersFree) continue; // it is text being typed
						if (typeahead && rank > uiRank && TypesCharacter(b)) {
							_typeaheadShadowed.Add(b);
							continue; // claimed by the type-ahead
						}
						var chord = b.Chord;
						if (_chordRank.TryGetValue(chord, out int owner)) {
							if (owner < rank) continue; // shadowed by a higher category
						} else _chordRank[chord] = rank;
						_live.Add(b);
					}
				}
			}
			AddJumpKeys();
		}

		// The focused screen's jump keys (Screen.JumpKeys): the Shift-and-letter keys of one more
		// category, live where no live key holds the chord.
		private static void AddJumpKeys() {
			if (!FocusMode.Active) return;
			InputCategory? jump = null;
			try {
				jump = ATSAccessibility.Screens.ScreenManager.Current?.JumpKeys;
			} catch (Exception e) {
				Main.Log?.Error("[input] JumpKeys threw: " + e.Message);
			}
			if (jump == null || _activeCats.Contains(jump.Value)) return;
			int rank = _activeCats.Count;
			foreach (var a in _actions) {
				if (a.Category != jump.Value) continue;
				foreach (var b in a.Bindings) {
					if (!(b is KeyboardBinding kb) || !kb.Shift || kb.Ctrl || kb.Alt) continue;
					if (kb.Key < UnityEngine.InputSystem.Key.A || kb.Key > UnityEngine.InputSystem.Key.Z) continue;
					if (_chordRank.ContainsKey(b.Chord)) continue;
					_chordRank[b.Chord] = rank;
					_live.Add(b);
				}
			}
		}

		/// <summary>True while the mod is not reading keys: the player is typing in a game text field, a
		/// mod text entry owns the keyboard, or the focused screen captures raw input. The same test
		/// <see cref="Tick"/> stands down on, for code outside the dispatch that also reads keys (the
		/// type-ahead's typed letters).</summary>
		public static bool StandingDown => StandDownReason() != null;

		// Bindings this frame's type-ahead rule took out of the live set.
		private static readonly HashSet<InputBinding> _typeaheadShadowed = new HashSet<InputBinding>();

		private static InputCategory? LoadedMap() {
			try {
				return MapAnywhere?.Invoke();
			} catch (Exception e) {
				Main.Log?.Error("[input] MapAnywhere threw: " + e.Message);
				return null;
			}
		}

		// Whether a typed character may fire a binding: not while the focused screen is a line the
		// player types into, nor in the middle of a type-ahead search.
		private static bool CharactersFree() {
			var screen = ATSAccessibility.Screens.ScreenManager.Current;
			if (screen != null && screen.TakesTypedText) return false;
			return !(ATSAccessibility.UI.Navigation.Active is ATSAccessibility.UI.GraphNavigator nav && nav.Searching);
		}

		private static bool TypeaheadLive() {
			try {
				return ATSAccessibility.UI.Navigation.Active is ATSAccessibility.UI.GraphNavigator nav && nav.TypeaheadLive;
			} catch (Exception e) {
				Main.Log?.Error("[input] type-ahead check threw: " + e.Message);
				return false;
			}
		}

		/// <summary>Whether a live binding claims Shift with this letter: the character it types is
		/// then not a search letter.</summary>
		public static bool ShiftLetterBound(char letter) {
			char upper = char.ToUpperInvariant(letter);
			if (upper < 'A' || upper > 'Z') return false;
			var key = UnityEngine.InputSystem.Key.A + (upper - 'A');
			foreach (var binding in _live)
				if (binding is KeyboardBinding kb && kb.Key == key && kb.Shift && !kb.Ctrl && !kb.Alt) return true;
			return false;
		}

		/// <summary>Whether a binding is a key that types a character (a letter, a digit, Space, or a
		/// punctuation key of the main block, including the layout-specific OEM keys), bare or with
		/// Shift alone. Such a binding in a category below UI stands aside while the type-ahead is
		/// live. The numpad is left out: it doubles as a navigation pad.</summary>
		public static bool TypesCharacter(InputBinding binding) {
			if (!(binding is KeyboardBinding kb) || kb.Ctrl || kb.Alt) return false;
			var k = kb.Key;
			// Shift with a letter is a jump key of the mod's own where one is bound (the map's
			// Shift+O for orders, live over the settlement's HUD too); the type-ahead takes only
			// the Shift letters that have none (see ShiftLetterBound).
			if (kb.Shift && k >= UnityEngine.InputSystem.Key.A && k <= UnityEngine.InputSystem.Key.Z) return false;
			return k == UnityEngine.InputSystem.Key.Space
				|| (k >= UnityEngine.InputSystem.Key.Backquote && k <= UnityEngine.InputSystem.Key.Equals)
				|| (k >= UnityEngine.InputSystem.Key.A && k <= UnityEngine.InputSystem.Key.Z)
				|| (k >= UnityEngine.InputSystem.Key.Digit1 && k <= UnityEngine.InputSystem.Key.Digit0)
				|| (k >= UnityEngine.InputSystem.Key.OEM1 && k <= UnityEngine.InputSystem.Key.OEM5);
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

		// The most held time one frame may count towards a key repeat, in seconds.
		private const float MaxRepeatStep = 0.1f;

		public static void Tick() {
			TypedText.Tick();
			RebuildLive(); // this frame's category claims and chord shadowing

			string standDown = StandDownReason();
#if DEBUG
			DrainInjection(standDown);
#endif
			if (standDown != null) return;

			// A typed character that is a binding is the whole press. The key that types it may have a
			// command of its own by its place on the keyboard (the question mark is Shift and the Minus
			// key on a German one): that one must not run as well.
			var typed = TypedAction();
			if (typed != null) {
				Dispatch(typed);
				return;
			}

			// Typematic repeat: fire once, pause, then repeat while held, at the user's own OS
			// keyboard delay and rate. The pause is counted in held time, a frame at a time, and one
			// frame counts for at most MaxRepeatStep: a single long frame (a screen that is slow to
			// build on the very key press being handled) must not look like the key was held for
			// that long and fire a repeat the player never asked for.
			float step = UnityEngine.Mathf.Min(UnityEngine.Time.unscaledDeltaTime, MaxRepeatStep);
			float initialDelay = OsKeyboard.InitialDelay;
			float repeatInterval = OsKeyboard.RepeatInterval;
			for (int i = 0; i < _actions.Count; i++) {
				var action = _actions[i];
				bool held = HeldLive(action);

				bool fire = false;
				if (JustPressedLive(action)) {
					fire = true;
					action.RepeatArmed = true;
					action.RepeatCountdown = initialDelay;
				} else if (action.Repeats && held && action.RepeatArmed) {
					// Held past the delay: auto-repeat, at most one step per frame. RepeatArmed
					// repeats only an action that was actually pressed this hold, not one that
					// became held because a shared key's modifier was released (releasing Shift
					// while holding Tab must not fire a stray forward Tab).
					action.RepeatCountdown -= step;
					if (action.RepeatCountdown <= 0f) {
						fire = true;
						action.RepeatCountdown = repeatInterval;
					}
				}
				if (!held) action.RepeatArmed = false;

				if (fire) Dispatch(action);
			}
		}

		// The action whose live character binding was typed this frame, or null. Takes the character.
		private static InputAction TypedAction() {
			for (int i = 0; i < _actions.Count; i++)
				for (int j = 0; j < _actions[i].Bindings.Count; j++)
					if (_actions[i].Bindings[j] is CharBinding c && _live.Contains(c) && c.JustPressed()) return _actions[i];
			return null;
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

#if DEBUG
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
				var sb = new System.Text.StringBuilder("unknown action: " + actionKey + "\nregistered:");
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
			for (int i = 0; i < action.Bindings.Count; i++)
				if (_typeaheadShadowed.Contains(action.Bindings[i])) return "type-ahead";
			string chord = action.Bindings[0].Chord;
			foreach (var a in _actions)
				foreach (var b in a.Bindings)
					if (b.Chord == chord && _live.Contains(b)) return a.Key;
			return "another category";
		}
#endif

		/// <summary>Forget every action, hook and queued injection, and drop the keyboard subscription.
		/// Called from module Dispose, so loading the module again cannot register anything twice.</summary>
		public static void Reset() {
			_actions.Clear();
			_activeCats.Clear();
			_live.Clear();
			_chordRank.Clear();
			_typeaheadShadowed.Clear();
#if DEBUG
			_injected.Clear();
			LastInjectOutcome = null;
			Injecting = false;
#endif
			TypingInGameField = null;
			MapAnywhere = null;
			SuppressInput = false;
			TypedText.Shutdown();
			KeyTaps.Shutdown();
		}
	}
}
