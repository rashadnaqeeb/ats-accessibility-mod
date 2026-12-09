using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Input;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The keys that do something at this moment, taken from the registered actions, the dispatcher's
	/// own live set and the focused control. Nothing here names a screen or a feature, so an action
	/// another area registers shows up by itself.
	/// </summary>
	internal static class KeyHelp {
		/// <summary>The live keys of one category, as lines.</summary>
		public sealed class Section {
			public string Title;
			public readonly List<string> Lines = new List<string>();
		}

		// Keys left out of the list: F9's speech reset is a way out for a developer, not a command.
		private static readonly HashSet<string> Unlisted = new HashSet<string> { "speech.reset" };

		// The game's name for Escape in its input config.
		private const string GameCancel = "Cancel";

		/// <summary>Read the keys now, before the help itself takes the keyboard.</summary>
		public static List<Section> Capture() {
			var sections = new List<Section>();
			var screen = ScreenManager.Current;
			var navigator = Navigation.Active as GraphNavigator;
			var render = navigator?.CurrentRender;
			var node = render?.NodeAt(navigator.FocusedNodeId);
			// Tab moves between stops, or from the map into its HUD.
			bool tab = node == null || render.Order.Select(n => n.StopKey).Distinct().Skip(1).Any();

			foreach (var category in InputManager.ActiveCategories) {
				var section = new Section { Title = CategoryName(category) };
				var said = new HashSet<string>(); // the lines already given
				foreach (var action in InputManager.Actions) {
					if (action.Category != category || Unlisted.Contains(action.Key)) continue;
					if (category == InputCategory.UI && !MenuKeyWorks(action.Key, screen, node, tab)) continue;
					// Actions that belong together (the four arrows, the ten numbered bookmarks) are one line.
					if (!said.Add(action.HelpKey)) continue;
					var keys = Together(InputManager.Actions.Where(a => a.Category == category && a.HelpKey == action.HelpKey));
					if (keys.Count > 0) section.Lines.Add(Line(Loc.T(action.HelpKey), Short(keys)));
				}
				if (category == InputCategory.UI && navigator != null && navigator.TypeaheadLive)
					section.Lines.Add(Line(Loc.T("mod.help.search"), Loc.T("mod.help.letters")));
				if (section.Lines.Count > 0) sections.Add(section);
			}
			if (screen != null && screen.AllowsGameAction(GameCancel)) {
				var game = new Section { Title = Loc.T("mod.help.game") };
				game.Lines.Add(Line(Loc.T("mod.help.game.cancel"), KeyboardBinding.KeyName(UnityEngine.InputSystem.Key.Escape)));
				sections.Add(game);
			}
			return sections;
		}

		/// <summary>An input category's spoken name.</summary>
		// loc-used: common.settings.input.*
		public static string CategoryName(InputCategory category)
			=> Loc.T("common.settings.input." + category.ToString().ToLowerInvariant());

		/// <summary>An action's keys as a list. A key's Shift and Ctrl variants are not said:
		/// those are the same command in larger steps or with the game's modifier.</summary>
		public static string Keys(InputAction action, IReadOnlyList<InputBinding> bindings) {
			if (bindings.Count == 0) return Loc.T("common.key.none");
			return string.Join(", ", Main(action, bindings).Select(b => b.DisplayName));
		}

		private static IEnumerable<InputBinding> Main(InputAction action, IReadOnlyList<InputBinding> bindings)
			=> bindings.Where(b => !KeyRebinding.IsVariant(action, b, bindings));

		// The live keys of actions that share a line: the first key of each, then the second of each
		// (the numpad's).
		private static List<InputBinding> Together(IEnumerable<InputAction> actions)
			=> actions.SelectMany(a => Main(a, a.Bindings.Where(InputManager.IsLive).ToList()).Select((key, place) => (key, place)))
				.OrderBy(k => k.place).Select(k => k.key).ToList();

		private static string Line(string action, string keys) => Loc.T("mod.help.line", new { action, keys });

		// The keys of one line. All four arrows with the same modifiers are "Ctrl+arrow keys", digits
		// with the same modifiers are runs ("Ctrl+0 to 9", or "Ctrl+0 to 4, Ctrl+6 to 9"), anything
		// else is named one by one.
		private static string Short(List<InputBinding> keys) {
			var parts = new List<string>();
			var digits = new List<KeyboardBinding>();
			var arrows = keys.OfType<KeyboardBinding>().Where(IsArrow).GroupBy(k => (k.Ctrl, k.Shift, k.Alt))
				.Where(g => g.Select(k => k.Key).Distinct().Count() == 4).Select(g => g.ToList()).ToList();
			foreach (var four in arrows) parts.Add(four[0].Named(Loc.T("common.key.arrows")));
			foreach (var key in keys) {
				if (arrows.Any(four => four.Contains(key))) continue;
				if (key is KeyboardBinding kb && DigitOf(kb.Key) >= 0) digits.Add(kb);
				else parts.Add(key.DisplayName);
			}
			foreach (var group in digits.GroupBy(d => (d.Ctrl, d.Shift, d.Alt, IsNumpad(d.Key)))) {
				var sorted = group.OrderBy(d => DigitOf(d.Key)).ToList();
				int start = 0;
				for (int i = 1; i <= sorted.Count; i++) {
					if (i < sorted.Count && DigitOf(sorted[i].Key) == DigitOf(sorted[i - 1].Key) + 1) continue;
					var first = sorted[start];
					var last = sorted[i - 1];
					parts.Add(i - 1 - start >= 2
						? Loc.T("mod.help.range", new { first = first.DisplayName, last = KeyboardBinding.KeyName(last.Key) })
						: string.Join(", ", sorted.GetRange(start, i - start).Select(d => d.DisplayName)));
					start = i;
				}
			}
			return string.Join(", ", parts);
		}

		private static bool IsArrow(KeyboardBinding key)
			=> key.Key == UnityEngine.InputSystem.Key.UpArrow || key.Key == UnityEngine.InputSystem.Key.DownArrow
				|| key.Key == UnityEngine.InputSystem.Key.LeftArrow || key.Key == UnityEngine.InputSystem.Key.RightArrow;

		private static bool IsNumpad(UnityEngine.InputSystem.Key key)
			=> key >= UnityEngine.InputSystem.Key.Numpad0 && key <= UnityEngine.InputSystem.Key.Numpad9;

		// 0 to 9 for a digit key of the main row or the numpad, else -1.
		private static int DigitOf(UnityEngine.InputSystem.Key key) {
			if (key == UnityEngine.InputSystem.Key.Digit0) return 0;
			if (key >= UnityEngine.InputSystem.Key.Digit1 && key <= UnityEngine.InputSystem.Key.Digit9) return key - UnityEngine.InputSystem.Key.Digit1 + 1;
			if (IsNumpad(key)) return key - UnityEngine.InputSystem.Key.Numpad0;
			return -1;
		}

		// The shared menu keys are registered everywhere; what they would do depends on the control.
		private static bool MenuKeyWorks(string key, Screen screen, GraphNode node, bool tab) {
			switch (key) {
				case "ui.back": return screen != null && screen.GetActions().Any(a => a.Id == ActionIds.Back);
				case "ui.next":
				case "ui.prev": return tab;
				case "ui.activate": return node != null && (node.Vtable.OnActivate != null || node.Expandable);
				case "ui.secondary": return node?.Vtable.OnSecondary != null;
				case "ui.details": return node?.Vtable.OnDetails != null;
				case "ui.regionPrev":
				case "ui.regionNext": return node?.RegionKey != null;
				case "ui.up":
				case "ui.down":
				case "ui.left":
				case "ui.right":
				case "ui.home":
				case "ui.end": return node != null;
				default: return true; // a screen's own key
			}
		}
	}
}
