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
			return _pairs.Replace(text, m => {
				string number = m.Groups["n"].Value, name = m.Groups["name"].Value;
				if (!int.TryParse(number, out int count)) return m.Value;
				string counted = Plurals.Counted("good", _models[name], name, count, number);
				// "3/10 Amber" and "+10 Amber": the number cannot leave its place, as it does in
				// the languages that put it after the name.
				bool bound = m.Index > 0 && "/+-".IndexOf(text[m.Index - 1]) >= 0;
				return bound && !counted.StartsWith(number, StringComparison.Ordinal) ? m.Value : counted;
			});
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
				+ string.Join("|", models.Keys.OrderByDescending(name => name.Length).Select(Regex.Escape)) + @")(?![\w-])");
			return _pairs != null;
		}
	}
}
