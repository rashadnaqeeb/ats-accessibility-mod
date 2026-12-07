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
	///   would hide it. The keys live anywhere in a settlement or on the world map are the same for
	///   their own map, and may share a key with the other map's. Between other categories a shared
	///   key is meant: the focused screen decides.
	/// - Taking a key from its owner takes its Shift and Ctrl variants too.
	/// - The menu keys and the key that opens the mod menu always keep one key, or the player could
	///   not get back here to repair them.
	/// - Menu keys and "everywhere" keys cannot be letters or digits, which search in menus.
	/// </summary>
	internal static class KeyRebinding {
		/// <summary>The other actions that use this key and would clash with it on
		/// <paramref name="action"/>.</summary>
		public static List<InputAction> Owners(InputAction action, InputBinding key)
			=> InputManager.Actions.Where(a => a != action
				&& KeyClashes.Clash(a.Category, action.Category)
				&& Has(a, key)).ToList();

		/// <summary>Whether this action must keep at least one key.</summary>
		public static bool Essential(InputAction action) => action.Category == InputCategory.UI || action.Key == "mod.menu";

		/// <summary>Whether taking <paramref name="key"/> would leave an essential action with none.</summary>
		public static bool IsLastKey(InputAction owner, InputBinding key)
			=> Essential(owner) && owner.Bindings.All(b => SameCommand(owner, b, key));

		/// <summary>Whether this key cannot be this action's because it types a search in menus. Space
		/// can be a menu key: it only continues a search.</summary>
		public static bool TypesSearch(InputAction action, InputBinding key) {
			if (!InputManager.TypesCharacter(key)) return false;
			return KeyClashes.Covers(action.Category, InputCategory.UI) && action.Category != InputCategory.UI
				|| action.Category == InputCategory.UI && ((KeyboardBinding)key).Key != UnityEngine.InputSystem.Key.Space;
		}

		/// <summary>Give the action this key, in place of its keys or beside them, taking it from any
		/// other owner. A bare key brings the Shift and Ctrl variants the action has by default
		/// (Shift+Left is Left in large steps), where those are free.</summary>
		public static void Apply(BindingSetting setting, InputBinding key, bool add) {
			var action = setting.Action;
			ModSettings.Batch(() => {
				foreach (var owner in Owners(action, key)) Take(owner, key);
				if (!add) action.ClearBindings();
				if (!Has(action, key)) action.AddBinding(key);
				if (!(key is KeyboardBinding bare) || Modified(bare)) return;
				foreach (var variant in Variants(action)) {
					var mine = new KeyboardBinding(bare.Key, variant.Ctrl, variant.Shift, variant.Alt);
					if (!Has(action, mine) && Owners(action, mine).Count == 0) action.AddBinding(mine);
				}
			});
		}

		/// <summary>After these actions went back to their default keys: take those keys from any
		/// action the player had given them to meanwhile. An action that must keep a key and has lost
		/// its last one goes back to its defaults too.</summary>
		public static void TakeBack(IEnumerable<BindingSetting> reset) {
			var queue = new Queue<BindingSetting>(reset);
			var done = new HashSet<BindingSetting>();
			while (queue.Count > 0) {
				var setting = queue.Dequeue();
				if (!done.Add(setting)) continue;
				foreach (var key in setting.Action.Bindings.ToList())
					foreach (var owner in Owners(setting.Action, key)) {
						var theirs = SettingOf(owner);
						if (theirs == null || theirs.IsDefault) continue;
						Take(owner, key);
						if (!Essential(owner) || owner.Bindings.Count > 0) continue;
						theirs.ResetToDefault();
						queue.Enqueue(theirs);
					}
			}
		}

		/// <summary>After the saved keys have loaded: a default key of one action that the player has
		/// given to another gives way (<see cref="KeyClashes.GiveWay"/>). Rebinding never leaves such a
		/// pair, so it only comes with a new version's new default.</summary>
		public static void GiveWay() {
			var all = InputManager.Actions.Select(a => new KeyClashes.ActionKeys {
				Action = a.Key, Category = a.Category, Essential = Essential(a),
				Changed = SettingOf(a)?.IsDefault == false,
				Chords = a.Bindings.Select(b => b.Chord).ToList(),
			}).ToList();
			var losses = KeyClashes.GiveWay(all);
			if (losses.Count == 0) return;
			ModSettings.Batch(() => {
				foreach (var (key, chord) in losses) {
					var action = InputManager.Find(key);
					var binding = action.Bindings.FirstOrDefault(b => b.Chord == chord);
					if (binding == null) continue;
					action.RemoveBinding(binding);
					Main.Log?.Log("[keys] " + key + " gives up " + binding.Serialize() + ", which another action has too");
				}
			});
		}

		/// <summary>Whether a binding is one of the action's Shift and Ctrl variants of a bare key in
		/// <paramref name="all"/>. Only an action that has such variants by default does; elsewhere
		/// Alt+Page Down is a key like any other.</summary>
		public static bool IsVariant(InputAction action, InputBinding binding, IEnumerable<InputBinding> all)
			=> IsModifiedForm(binding, all) && Variants(action).Any(v => {
				var k = (KeyboardBinding)binding;
				return v.Ctrl == k.Ctrl && v.Shift == k.Shift && v.Alt == k.Alt;
			});

		// One default binding per modifier combination that goes with a bare default key.
		private static List<KeyboardBinding> Variants(InputAction action) {
			var defaults = SettingOf(action)?.Defaults.OfType<KeyboardBinding>().ToList() ?? new List<KeyboardBinding>();
			return defaults.Where(b => IsModifiedForm(b, defaults)).GroupBy(b => (b.Ctrl, b.Shift, b.Alt)).Select(g => g.First()).ToList();
		}

		private static bool IsModifiedForm(InputBinding binding, IEnumerable<InputBinding> all)
			=> binding is KeyboardBinding k && Modified(k) && all.Any(b => b is KeyboardBinding bare && bare.Key == k.Key && !Modified(bare));

		private static bool Modified(KeyboardBinding key) => key.Ctrl || key.Shift || key.Alt;

		private static BindingSetting SettingOf(InputAction action)
			=> ModSettings.GetSetting<BindingSetting>(KeyBindingsScreen.RootKey + "." + action.Category.ToString().ToLowerInvariant() + "." + action.Key);

		private static void Take(InputAction owner, InputBinding key) {
			foreach (var b in owner.Bindings.Where(b => SameCommand(owner, b, key)).ToList()) owner.RemoveBinding(b);
		}

		// The same key, or a variant that goes with it when the bare key is taken.
		private static bool SameCommand(InputAction owner, InputBinding binding, InputBinding key)
			=> binding.Chord == key.Chord || IsVariant(owner, binding, new[] { key });

		private static bool Has(InputAction action, InputBinding key) => action.Bindings.Any(b => b.Chord == key.Chord);
	}
}
