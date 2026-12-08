using System.Text.RegularExpressions;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// The game's English texts put a number in front of a fixed plural ("Complete 1 trade routes")
	/// or leave the choice to the reader ("Upgrade 4 building(s)"). This puts the noun right just
	/// before the line is spoken. It knows English only, and only the nouns the game counts. No game
	/// types, so it is unit tested.
	/// </summary>
	public static class EnglishCounts {
		// "4 building(s)", "any 2 Dangerous or Forbidden Glade Event(s)". With no number: the plural.
		private static readonly Regex Either = new Regex(@"(?:(?<![\d.,:])(?<n>\d+)(?<between> [^.,:;\d()]*?))?\b(?<noun>\w+)\(s\)", RegexOptions.Compiled);

		// One, then up to a few describing words, then a plural. Not the 1 of "Year 1" or "level 1".
		private static readonly Regex One = new Regex(
			@"(?<![\d.,:]|[Yy]ear |[Ll]evel )1 (?<between>(?:(?:more|other|new|additional|random|active|destroyed|starving|or|Dangerous|Forbidden|Glade|Abandoned|Blightrot|Rain|Reputation|Impatience|[Tt]rade) )*)"
			+ @"(?<noun>[Gg]lades|[Ee]vents|[Hh]earths|settlements|[Bb]uildings|[Rr]outes|[Vv]illagers|[Cc]ysts|[Ee]ngines|[Cc]aches|[Rr]uins|[Tt]raders|[Pp]oints|[Dd]ecisions|decorations|workers|trees|items|units|times|years|minutes|seconds|stacks)\b",
			RegexOptions.Compiled);

		public static string Fix(string text) {
			if (string.IsNullOrEmpty(text)) return text;
			if (text.IndexOf("(s)", System.StringComparison.Ordinal) >= 0)
				text = Either.Replace(text, m => m.Groups["n"].Value + m.Groups["between"].Value + m.Groups["noun"].Value + (m.Groups["n"].Value == "1" ? "" : "s"));
			if (text.IndexOf("1 ", System.StringComparison.Ordinal) >= 0)
				text = One.Replace(text, m => "1 " + m.Groups["between"].Value + m.Groups["noun"].Value.Substring(0, m.Groups["noun"].Length - 1));
			return text;
		}
	}
}
