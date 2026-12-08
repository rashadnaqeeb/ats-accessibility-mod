using System;
using System.Text.RegularExpressions;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// Durations written as clock digits ("02:30"), by the game and by the mod: every line has them put
	/// into words just before it is spoken. No game types, so it is unit tested.
	/// </summary>
	public static class SpokenTimers {
		// m:ss, mm:ss, h:mm:ss or d:hh:mm:ss. Not after a year: that is a date with a real time of
		// day, which the game's news can have. Nor before "PM" or a time zone.
		private static readonly Regex Timer = new Regex(
			@"(?<![\d:]|[12]\d{3} )(?:(?:(?<d>\d+):)?(?<h>\d+):)?(?<m>\d{1,3}):(?<s>\d{2})(?!:?\d| ?(?:[AaPp]\.?[Mm]|UTC|GMT|CES?T|[EP][SD]?T)\b)", RegexOptions.Compiled);

		/// <summary>The text with its durations in words. <paramref name="words"/> says hours, minutes and seconds.</summary>
		public static string Rewrite(string text, Func<int, int, int, string> words) {
			if (text == null || text.IndexOf(':') < 0) return text;
			return Timer.Replace(text, m => words(Number(m, "d") * 24 + Number(m, "h"), Number(m, "m"), Number(m, "s")));
		}

		private static int Number(Match match, string group) => int.TryParse(match.Groups[group].Value, out int number) ? number : 0;
	}
}
