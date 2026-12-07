using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Input;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The keys that do something at this moment, taken from the registered actions, the dispatcher's
	/// own live set and the focused control. Nothing here names a screen or a feature, so an action
	/// another thread registers shows up by itself.
	/// </summary>
	internal static class KeyHelp {
		/// <summary>The live keys of one category, as lines.</summary>
		public sealed class Section {
			public string Title;
			public readonly List<string> Lines = new List<string>();
		}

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
				foreach (var action in InputManager.Actions) {
					if (action.Category != category) continue;
					if (category == InputCategory.UI && !MenuKeyWorks(action.Key, screen, node, tab)) continue;
					var live = action.Bindings.Where(InputManager.IsLive).ToList();
					if (live.Count > 0) section.Lines.Add(Line(action.DisplayLabel, Keys(action, live)));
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
			return string.Join(", ", bindings.Where(b => !KeyRebinding.IsVariant(action, b, bindings)).Select(b => b.DisplayName));
		}

		private static string Line(string action, string keys) => Loc.T("mod.help.line", new { action, keys });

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
