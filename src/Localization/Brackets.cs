using System.Text;
using System.Text.RegularExpressions;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// The game puts things in brackets: the second part of a label ("Clay Node (Large)"), a remark
	/// ("from a Warehouse (whichever is closer)"), a key ("Feedback [F11]"). Heard, brackets are only
	/// clutter, so they go just before the line is spoken, and a comma stands in where a pause
	/// belongs. They stay where commas would blur the sense. No game types, so it is unit tested.
	/// </summary>
	public static class Brackets {
		private static readonly Regex Round = new Regex(@"(?<=^|\s)\([^()]+\)", RegexOptions.Compiled);
		private static readonly Regex Wide = new Regex(@"（(?<inside>[^（）]+)）", RegexOptions.Compiled);
		private static readonly Regex Square = new Regex(@"(?<=^|\s)\[(?<inside>[^\[\]]{1,20})\]", RegexOptions.Compiled);
		private static readonly Regex Between = new Regex(@"^, [^,.;]*$", RegexOptions.Compiled);

		// More words than this are a remark, not a label's second part.
		private const int LabelWords = 3;

		public static string Drop(string text) {
			if (string.IsNullOrEmpty(text) || text.Length < 4) return text;
			if (text.IndexOf('[') >= 0) text = Square.Replace(text, "${inside}");
			if (text.IndexOf('（') >= 0) text = Wide.Replace(text, " ${inside}").Trim();
			if (text.IndexOf('(') < 0) return text;

			var found = Round.Matches(text);
			var spoken = new StringBuilder(text.Length);
			int done = 0;
			for (int i = 0; i < found.Count; i++) {
				int start = found[i].Index, end = start + found[i].Length;
				// "Jerky (3 stars), Pottery (1 star)": the commas already part the items.
				bool listed = i > 0 && Between.IsMatch(Gap(text, found[i - 1], found[i]))
					|| i + 1 < found.Count && Between.IsMatch(Gap(text, found[i], found[i + 1]));
				spoken.Append(text, done, start - done);
				Say(spoken, text, start, end, listed);
				done = end;
			}
			return spoken.Append(text, done, text.Length - done).ToString();
		}

		private static string Gap(string text, Match one, Match next)
			=> text.Substring(one.Index + one.Length, next.Index - one.Index - one.Length);

		private static void Say(StringBuilder spoken, string text, int start, int end, bool listed) {
			string inside = text.Substring(start + 1, end - start - 2).Trim();
			bool label = inside.Split(' ').Length <= LabelWords;
			int last = start - 1;
			while (last >= 0 && char.IsWhiteSpace(text[last])) last--;
			// A bracket that opens the line, or follows a finished sentence, stands by itself.
			bool opens = last < 0 || char.IsPunctuation(text[last]) && text[last] != ')' && text[last] != '%' && text[last] != '"';
			bool goesOn = end + 1 < text.Length && text[end] == ' ';

			if (inside.Length == 0 || opens) {
				spoken.Append(inside);
			} else if (listed || label && char.IsLower(inside[0]) && end < text.Length && text[end] == ',') {
				// Also "Tavern (blueprint owned), Forum".
				if (label) spoken.Append(inside);
				else spoken.Append(text, start, end - start);
			} else if (!label && inside.IndexOf(',') >= 0) {
				// "foods (jerky, skewers, pies, paste) give more"
				spoken.Append(text, start, end - start);
			} else if (label && goesOn && !char.IsLower(inside[0]) && !char.IsLower(text[WordStart(text, last)])) {
				// "Clay Node (Large) removed"
				spoken.Append(inside);
			} else {
				while (spoken.Length > 0 && char.IsWhiteSpace(spoken[spoken.Length - 1])) spoken.Length--;
				spoken.Append(", ").Append(inside);
				if (goesOn) spoken.Append(',');
			}
		}

		private static int WordStart(string text, int at) {
			while (at > 0 && !char.IsWhiteSpace(text[at - 1])) at--;
			return at;
		}
	}
}
