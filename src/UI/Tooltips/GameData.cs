using System;
using Eremite;
using Eremite.Controller;
using GameSettings = Eremite.Model.Settings;

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>The few game-wide lookups every renderer needs, each safe to call at any moment:
	/// at the main menu, on the world map, inside a settlement.</summary>
	public static class GameData {
		/// <summary>The game's model database, or null before the game's controller exists.</summary>
		public static GameSettings Settings {
			get {
				var controller = MainController.Instance as MainController;
				return controller != null && controller.refs != null ? controller.Settings : null;
			}
		}

		/// <summary>True inside a running settlement, where the <c>GameMB</c> services exist.</summary>
		public static bool InSettlement => GameController.IsGameActive;

		/// <summary>A text of the game's own, by its key, in the game's language.</summary>
		public static string Text(string key) => MB.TextsService.GetLocaText(key);

		/// <summary>A text of the game's own with its placeholders filled. A text whose
		/// placeholders do not match comes back unfilled, as the game's own helper does.</summary>
		public static string Text(string key, params object[] args) {
			string format = Text(key);
			try {
				return string.Format(format, args);
			} catch (FormatException) {
				return format;
			}
		}

		/// <summary>True for what the game hands back when a model has no text: nothing, its
		/// "&gt;Missing key&lt;" marker, or the bare key ("HaulerUpgrade_Cart_Name"). Such a
		/// name is never spoken.</summary>
		public static bool IsMissing(string text) {
			if (string.IsNullOrWhiteSpace(text)) return true;
			text = text.Trim();
			if (text[0] == '>' && text[text.Length - 1] == '<') return true;
			if (text.IndexOf(' ') >= 0 || text.IndexOf('_') < 0) return false;
			foreach (char c in text)
				if (!char.IsLetterOrDigit(c) && c != '_') return false;
			return true;
		}

		/// <summary>Seconds as the game writes a duration: "02:30".</summary>
		public static string MinSec(float seconds) => MB.RichTextService.GetMinSecTimer(seconds);
	}
}
