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

		/// <summary>Whether the running game has this type of its own ("Eremite.Buildings.UI.
		/// HaulersPriorityPanel"). The demo is an older version that lacks a few: code that names one
		/// sits in a method of its own (not inlined), called only when this says yes, so the rest of
		/// its screen still works.</summary>
		public static bool Has(string type) => typeof(GameController).Assembly.GetType(type) != null;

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

		/// <summary>True for a game text with nothing to say once its markup is gone: empty, or
		/// what <see cref="IsMissing"/> rejects.</summary>
		public static bool IsBlank(string text) => IsMissing(TextUtil.StripRichText(text));

		/// <summary>A whole number that can be below zero (a priority), with the minus in the
		/// language's own form: some voices leave a bare "-" out.</summary>
		public static string Signed(int value)
			=> value < 0 ? Loc.T("common.value.negative", new { value = -value }) : value.ToString();

		/// <summary>The same for a number as a view shows it.</summary>
		public static string Signed(string value) => int.TryParse(value, out int number) ? Signed(number) : value;

		/// <summary>How dangerous a glade or a glade event is, in a word.</summary>
		public static string Danger(Eremite.Model.DangerLevel level)
			=> Loc.T(level >= Eremite.Model.DangerLevel.Forbidden ? "tooltips.danger.forbidden"
				: level >= Eremite.Model.DangerLevel.Dangerous ? "tooltips.danger.dangerous"
				: "tooltips.danger.regular");

		/// <summary>"3 Beavers": villagers of one species.</summary>
		public static string Villagers(int count, Eremite.Model.RaceModel race)
			=> Loc.T("tooltips.villagers_of", new { count, species = race.GetDisplayNameFor(count) });

		/// <summary>The same with the count as a view shows it.</summary>
		public static string Villagers(string counter, Eremite.Model.RaceModel race)
			=> Loc.T("tooltips.villagers_of", new { count = counter, species = race.GetDisplayNameFor(int.TryParse(counter, out int count) ? count : 2) });

		/// <summary>"5 Wood": an amount of something, in the mod's one wording for it.</summary>
		public static string Amount(object amount, string name) => Loc.T("tooltips.amount_of", new { amount, name });

		/// <summary>The effect with this model name. In a settlement the settlement's own model
		/// service is asked, as the game's slots do: effects made during a game (crafted perks)
		/// are known only to it. Null when there is none.</summary>
		public static Eremite.Model.EffectModel Effect(string name) {
			if (string.IsNullOrEmpty(name)) return null;
			if (InSettlement) return Eremite.GameMB.GameModelService.GetEffect(name);
			var settings = Settings;
			return settings != null && settings.ContainsEffect(name) ? settings.GetEffect(name) : null;
		}

		/// <summary>A label the game writes all in capitals, as a word: "THREAT" becomes
		/// "Threat". Text with any lower-case letter is left alone.</summary>
		public static string Calm(string text) {
			if (string.IsNullOrEmpty(text) || text.Length < 2) return text;
			bool letters = false;
			foreach (char c in text) {
				if (char.IsLower(c)) return text;
				if (char.IsUpper(c)) letters = true;
			}
			if (!letters) return text;
			return char.ToUpperInvariant(text[0]) + text.Substring(1).ToLowerInvariant();
		}

		/// <summary>Seconds as the game writes a duration: "02:30".</summary>
		public static string MinSec(float seconds) => MB.RichTextService.GetMinSecTimer(seconds);
	}
}
