using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using ATSAccessibility.UI.Tooltips;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// An amount and a good, in the game's texts and the mod's, is the number and the good's one fixed
	/// name: "12 Pack of Crops", "1 Planks". Just before a line is spoken each such pair takes the
	/// form for its number from <c>plurals.json</c> (<c>plurals.good.&lt;model name&gt;</c>). A good
	/// with no entry in the player's language stays as it is.
	/// </summary>
	public static class CountedGoods {
		private static string _language;
		private static Regex _pairs;
		private static Dictionary<string, string> _models;

		public static string Rewrite(string text) {
			if (string.IsNullOrEmpty(text) || !text.Any(char.IsDigit) || !Ready()) return text;
			return _pairs.Replace(text, m => int.TryParse(m.Groups["n"].Value, out int count)
				? Plurals.Counted("good", _models[m.Groups["name"].Value], m.Groups["name"].Value, count, m.Groups["n"].Value)
				: m.Value);
		}

		private static bool Ready() {
			if (_language == LocalizationManager.Language) return _pairs != null;
			var goods = GameData.Settings?.Goods;
			if (goods == null) return false;
			var models = new Dictionary<string, string>();
			foreach (var good in goods) {
				string name = good != null ? TextUtil.StripRichText(good.displayName.Text) : null;
				if (!GameData.IsMissing(name) && !models.ContainsKey(name) && Plurals.Has("good", good.Name)) models[name] = good.Name;
			}
			_language = LocalizationManager.Language;
			_models = models;
			// The longest first, so that a name is not taken for a shorter one it starts with.
			_pairs = models.Count == 0 ? null : new Regex(@"(?<![\d.,])(?<n>\d+) (?<name>"
				+ string.Join("|", models.Keys.OrderByDescending(name => name.Length).Select(Regex.Escape)) + @")(?!\w)");
			return _pairs != null;
		}
	}
}
