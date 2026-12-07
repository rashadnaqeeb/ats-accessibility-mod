using UnityEngine.InputSystem;

namespace ATSAccessibility.Input {
	/// <summary>
	/// The Global and UI actions: the keys every menu shares, and the few that work everywhere.
	/// Areas register their own categories' actions from their registration classes.
	/// </summary>
	internal static class CoreInput {
		public static void Register() {
			// ---- Global: always live ----
			InputManager.Register("speech.reset", "common.bind.speech.reset", InputCategory.Global, Speech.SpeechManager.ResetToPrism)
				.AddBinding(Key.F9);
			// Filled by the mod menu thread.
			InputManager.Register("mod.menu", "common.bind.mod.menu", InputCategory.Global)
				.AddBinding(Key.M, ctrl: true);
			// Filled by the help thread: lists the keys live right now.
			InputManager.Register("help.keys", "common.bind.help.keys", InputCategory.Global)
				.AddBinding(Key.F12);

			// ---- UI: menu navigation, dispatched into the active navigator ----
			InputManager.Register("ui.up", "common.bind.ui.up", InputCategory.UI).AddBinding(Key.UpArrow).Repeating();
			InputManager.Register("ui.down", "common.bind.ui.down", InputCategory.UI).AddBinding(Key.DownArrow).Repeating();
			InputManager.Register("ui.left", "common.bind.ui.left", InputCategory.UI).AddBinding(Key.LeftArrow).Repeating();
			InputManager.Register("ui.right", "common.bind.ui.right", InputCategory.UI).AddBinding(Key.RightArrow).Repeating();
			InputManager.Register("ui.next", "common.bind.ui.next", InputCategory.UI).AddBinding(Key.Tab).Repeating();
			InputManager.Register("ui.prev", "common.bind.ui.prev", InputCategory.UI).AddBinding(Key.Tab, shift: true).Repeating();
			// Enter presses the focused control (the left click) and flips a toggle.
			// With Shift or Ctrl held it is the same press: the game reads the held modifier itself
			// at the moment of the click (Shift and click a worker slot assigns all, Ctrl and click a
			// recipe limit steps by five), so the mod only has to let the key through.
			InputManager.Register("ui.activate", "common.bind.ui.activate", InputCategory.UI)
				.AddBinding(Key.Enter).AddBinding(Key.NumpadEnter)
				.AddBinding(Key.Enter, shift: true).AddBinding(Key.NumpadEnter, shift: true)
				.AddBinding(Key.Enter, ctrl: true).AddBinding(Key.NumpadEnter, ctrl: true);
			// Backspace is the right click, where the control has one. Shift and Ctrl as for Enter.
			InputManager.Register("ui.secondary", "common.bind.ui.secondary", InputCategory.UI)
				.AddBinding(Key.Backspace).AddBinding(Key.Backspace, shift: true).AddBinding(Key.Backspace, ctrl: true);
			// Space or F1 reads the focused control's details. While a type-ahead search is live, Space
			// extends the search instead, so F1 still reads details.
			InputManager.Register("ui.details", "common.bind.ui.details", InputCategory.UI)
				.AddBinding(Key.Space).AddBinding(Key.F1);
			// Plus and Minus change a number; with Shift, a large step. They work inside tables, where
			// Left and Right move between columns.
			// With Ctrl held it is the same step: where the step clicks one of the game's buttons, the
			// game sees Ctrl and applies its own "by five".
			InputManager.Register("ui.increase", "common.bind.ui.increase", InputCategory.UI)
				.AddBinding(Key.Equals).AddBinding(Key.NumpadPlus)
				.AddBinding(Key.Equals, ctrl: true).AddBinding(Key.NumpadPlus, ctrl: true).Repeating();
			InputManager.Register("ui.decrease", "common.bind.ui.decrease", InputCategory.UI)
				.AddBinding(Key.Minus).AddBinding(Key.NumpadMinus)
				.AddBinding(Key.Minus, ctrl: true).AddBinding(Key.NumpadMinus, ctrl: true).Repeating();
			InputManager.Register("ui.increaseLarge", "common.bind.ui.increaseLarge", InputCategory.UI)
				.AddBinding(Key.Equals, shift: true).AddBinding(Key.NumpadPlus, shift: true).Repeating();
			InputManager.Register("ui.decreaseLarge", "common.bind.ui.decreaseLarge", InputCategory.UI)
				.AddBinding(Key.Minus, shift: true).AddBinding(Key.NumpadMinus, shift: true).Repeating();
			// Home and End: first and last item (a tree's current depth; a live search's first and last hit).
			InputManager.Register("ui.home", "common.bind.ui.home", InputCategory.UI).AddBinding(Key.Home);
			InputManager.Register("ui.end", "common.bind.ui.end", InputCategory.UI).AddBinding(Key.End);
			InputManager.Register("ui.back", "common.bind.ui.back", InputCategory.UI).AddBinding(Key.Escape);
			// Ctrl+Up and Ctrl+Down jump between the regions of a table (only when focus is inside one).
			InputManager.Register("ui.regionPrev", "common.bind.ui.regionPrev", InputCategory.UI)
				.AddBinding(Key.UpArrow, ctrl: true).Repeating();
			InputManager.Register("ui.regionNext", "common.bind.ui.regionNext", InputCategory.UI)
				.AddBinding(Key.DownArrow, ctrl: true).Repeating();
		}
	}
}
