using System;
using System.Text.RegularExpressions;
using ATSAccessibility.Input;
using Eremite;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// The game's tooltips tell the player which mouse button does what ("LMB to change", "RMB
	/// to dismiss"). In this mod the left click is the press key and the right click is the
	/// secondary key, so in details the game's words for the two buttons are replaced by the
	/// keys bound to those actions now. Only in details: elsewhere (the game's own key binding
	/// screen) the words name the buttons themselves.
	/// </summary>
	public static class InputHints {
		public static string Rewrite(string spoken) {
			if (string.IsNullOrEmpty(spoken) || GameData.Settings == null) return spoken;
			try {
				var input = MB.InputService;
				if (input == null) return spoken;
				spoken = Swap(spoken, input.GetLMBText(), "ui.activate");
				spoken = Swap(spoken, input.GetRMBText(), "ui.secondary");
			} catch (Exception e) {
				Main.Log?.Error("[details] input hints: " + e.Message);
			}
			return spoken;
		}

		private static string Swap(string text, string button, string actionKey) {
			if (string.IsNullOrEmpty(button) || text.IndexOf(button, StringComparison.Ordinal) < 0) return text;
			var action = InputManager.Find(actionKey);
			if (action == null || action.Bindings.Count == 0) return text;
			string key = action.Bindings[0].DisplayName;
			// Whole words only: the button's name inside a longer word is something else.
			return Regex.Replace(text, @"(?<![\p{L}\p{N}])" + Regex.Escape(button) + @"(?![\p{L}\p{N}])", key.Replace("$", "$$"));
		}
	}
}
