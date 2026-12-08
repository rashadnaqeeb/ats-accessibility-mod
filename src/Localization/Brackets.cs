using System.Text.RegularExpressions;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// The game sets a label's second part in brackets: "Meat production (Proficiency)", "Clay Node
	/// (Large)", "Feedback [F11]". Heard, the brackets are only clutter, so they go just before the
	/// line is spoken. A remark inside a sentence keeps them. No game types, so it is unit tested.
	/// </summary>
	public static class Brackets {
		// Up to three words that do not start in lower case, after a space or at the start.
		private static readonly Regex Round = new Regex(
			@"(?<before>^|\S\s+|(?=（))[(（](?<inside>(?!\p{Ll})[^\s()（）]+(?:\s[^\s()（）]+){0,2})[)）]", RegexOptions.Compiled);

		private static readonly Regex Square = new Regex(@"(?<=^|\s)\[(?<inside>[^\[\]]{1,20})\]", RegexOptions.Compiled);

		private static readonly Regex LastWord = new Regex(@"\S+\s*$", RegexOptions.Compiled);

		public static string Drop(string text) {
			if (string.IsNullOrEmpty(text) || text.Length < 4) return text;
			if (text.IndexOf('[') >= 0) text = Square.Replace(text, "${inside}");
			if (text.IndexOf('(') < 0 && text.IndexOf('（') < 0) return text;
			string line = text;
			return Round.Replace(line, m => {
				string before = m.Groups["before"].Value, inside = m.Groups["inside"].Value;
				int open = m.Groups["inside"].Index - 1, after = m.Index + m.Length;
				// "pollution (Blightrot) is generated": in the middle of a sentence.
				bool ends = after >= line.Length || char.IsPunctuation(line[after]) || char.IsControl(line[after]);
				string word = LastWord.Match(line.Substring(0, open)).Value;
				if (!ends && word.Length > 0 && char.IsLower(word[0])) return m.Value;
				// "2 (3 stars)" must not become "2 3 stars".
				if (before.Length > 1 && char.IsDigit(before[0]) && char.IsDigit(inside[0])) return before[0] + ", " + inside;
				return before + (before.Length == 0 && open > 0 ? " " : "") + inside;
			});
		}
	}
}
