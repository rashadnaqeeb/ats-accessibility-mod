using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Input;
using ATSAccessibility.Settings;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The rules for giving an action a new key.
	///
	/// - Two actions of one category cannot share a key: both would fire. Nor can an action of any
	///   category share one with an "everywhere" action, since those are always live and the other
	///   would hide it. Between other categories a shared key is meant: the focused screen decides.
	/// - Taking a key from its owner takes its Shift and Ctrl variants too.
	/// - The menu keys and the key that opens the mod menu always keep one key, or the player could
	///   not get back here to repair them.
	/// - Menu keys cannot be letters or digits, which search in menus.
	/// </summary>
	internal static class KeyRebinding {
		/// <summary>The other actions that use this key and would clash with it on
		/// <paramref name="action"/>.</summary>
		public static List<InputAction> Owners(InputAction action, InputBinding key)
			=> InputManager.Actions.Where(a => a != action
				&& (a.Category == action.Category || a.Category == InputCategory.Global || action.Category == InputCategory.Global)
				&& Has(a, key)).ToList();

		/// <summary>Whether this action must keep at least one key.</summary>
		public static bool Essential(InputAction action) => action.Category == InputCategory.UI || action.Key == "mod.menu";

		/// <summary>Whether taking <paramref name="key"/> would leave an essential action with none.</summary>
		public static bool IsLastKey(InputAction owner, InputBinding key)
			=> Essential(owner) && owner.Bindings.All(b => SameCommand(b, key));

		/// <summary>Whether this key cannot be a menu key because it types a search. Space does not:
		/// it only continues a search.</summary>
		public static bool TypesSearch(InputAction action, InputBinding key)
			=> action.Category == InputCategory.UI && InputManager.TypesCharacter(key)
				&& ((KeyboardBinding)key).Key != UnityEngine.InputSystem.Key.Space;

		/// <summary>Give the action this key, in place of its keys or beside them, taking it from any
		/// other owner. A bare key brings the Shift and Ctrl variants the action has by default
		/// (Shift+Left is Left in large steps), where those are free.</summary>
		public static void Apply(BindingSetting setting, KeyboardBinding key, bool add) {
			var action = setting.Action;
			ModSettings.Batch(() => {
				foreach (var owner in Owners(action, key))
					foreach (var b in owner.Bindings.Where(b => SameCommand(b, key)).ToList()) owner.RemoveBinding(b);
				if (!add) action.ClearBindings();
				if (!Has(action, key)) action.AddBinding(key);
				if (key.Ctrl || key.Shift || key.Alt) return;
				foreach (var variant in Variants(setting)) {
					var mine = new KeyboardBinding(key.Key, variant.Ctrl, variant.Shift, variant.Alt);
					if (!Has(action, mine) && Owners(action, mine).Count == 0) action.AddBinding(mine);
				}
			});
		}

		/// <summary>Whether a binding is a key with modifiers whose bare key is in the list as well.</summary>
		public static bool IsVariant(InputBinding binding, IEnumerable<InputBinding> all)
			=> binding is KeyboardBinding k && (k.Ctrl || k.Shift || k.Alt)
				&& all.Any(b => b is KeyboardBinding bare && bare.Key == k.Key && !bare.Ctrl && !bare.Shift && !bare.Alt);

		// The modified forms of the first default key.
		private static IEnumerable<KeyboardBinding> Variants(BindingSetting setting) {
			var defaults = setting.Defaults.OfType<KeyboardBinding>().ToList();
			return defaults.Where(b => b.Key == defaults[0].Key && IsVariant(b, defaults));
		}

		// The same key, or a variant that goes with it when the bare key is taken.
		private static bool SameCommand(InputBinding binding, InputBinding key)
			=> binding.Chord == key.Chord || IsVariant(binding, new[] { key });

		private static bool Has(InputAction action, InputBinding key) => action.Bindings.Any(b => b.Chord == key.Chord);
	}
}
