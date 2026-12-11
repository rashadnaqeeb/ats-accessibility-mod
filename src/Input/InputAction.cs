using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Input {
	/// <summary>
	/// A named mod command with one or more bindings. The dispatcher routes a UI press into the active navigator and
	/// fires <see cref="Performed"/> for a press the navigator didn't consume.
	/// </summary>
	public class InputAction {
		/// <summary>Stable identity ("ui.down"): the dispatch, injection and settings key.</summary>
		public string Key { get; }

		/// <summary>The string-table key of the action's spoken name ("common.bind.ui.down"). Lives in
		/// the table of the area that registers the action.</summary>
		public string LabelKey { get; }

		/// <summary>The string-table key of the line this action shares with others in the key help
		/// ("Game speed 1x, 1.5x, 2x, 3x", for the four speed keys). Actions with the same label share a
		/// line by themselves.</summary>
		public string HelpKey => _helpKey ?? LabelKey;
		private string _helpKey;

		/// <summary>Share one line of the key help with the other actions given this key. The keys
		/// are listed in the order the actions are registered.</summary>
		public InputAction HelpAs(string helpKey) { _helpKey = helpKey; return this; }

		/// <summary>The player cannot change its keys: the menu keys and what else moves the player
		/// about with arrows, Tab, Home, End and the Page keys. It is not in the key bindings list,
		/// and no action that could be live with it in the same place can take its keys
		/// (<see cref="KeyClashes"/>).</summary>
		public bool IsFixed { get; private set; }

		public InputAction Fixed() { IsFixed = true; return this; }

		/// <summary>The action's name in the player's language. Use for anything spoken or shown.</summary>
		public string DisplayLabel => Loc.T(LabelKey);

		/// <summary>The input layer this action lives in (decides when it's live and how identical
		/// chords across categories resolve; see <see cref="InputCategory"/>).</summary>
		public InputCategory Category { get; internal set; } = InputCategory.Global;

		private readonly List<InputBinding> _bindings = new List<InputBinding>();
		public IReadOnlyList<InputBinding> Bindings => _bindings;

		/// <summary>Fired on JustPressed when not consumed by the navigator.</summary>
		public event Action Performed;

		/// <summary>Fired whenever the binding set changes (add/clear); BindingSetting saves on this.</summary>
		public event Action BindingsChanged;

		/// <summary>Every binding as spoken, comma-separated, or the localized "none".</summary>
		public string BindingsDisplay =>
			_bindings.Count == 0 ? Loc.T("common.key.none") : string.Join(", ", _bindings.Select(b => b.DisplayName));

		public InputAction(string key, string labelKey) {
			Key = key;
			LabelKey = labelKey;
		}

		public InputAction AddBinding(InputBinding binding) {
			_bindings.Add(binding);
			BindingsChanged?.Invoke();
			return this;
		}

		/// <summary>Add a default key combo.</summary>
		public InputAction AddBinding(Key key, bool ctrl = false, bool shift = false, bool alt = false)
			=> AddBinding(new KeyboardBinding(key, ctrl, shift, alt));

		/// <summary>Drop all bindings (a rebind replaces them, or a saved config reloads them).</summary>
		public void ClearBindings() {
			_bindings.Clear();
			BindingsChanged?.Invoke();
		}

		/// <summary>Remove one binding (the rebind capture stealing a within-category conflict).</summary>
		public void RemoveBinding(InputBinding binding) {
			if (_bindings.Remove(binding)) BindingsChanged?.Invoke();
		}

		/// <summary>Whether this action auto-repeats while held (directions, Tab). Set via
		/// Repeating().</summary>
		public bool Repeats => _repeats || (_repeatWhen != null && _repeatWhen());
		private bool _repeats;
		private Func<bool> _repeatWhen;
		// Seconds of holding still to go before the next auto-repeat, and whether this hold began
		// with a real press of this action (so it may repeat at all).
		internal float RepeatCountdown;
		internal bool RepeatArmed;

		public InputAction Repeating() { _repeats = true; return this; }

		/// <summary>Auto-repeat while held only while <paramref name="condition"/> answers true, asked
		/// each frame the key is held. For a key whose meaning depends on where focus is: Backspace
		/// repeats where it deletes typed text and not where it is the right click.</summary>
		public InputAction RepeatingWhen(Func<bool> condition) { _repeatWhen = condition; return this; }

		internal void InvokePerformed() => Performed?.Invoke();
	}
}
