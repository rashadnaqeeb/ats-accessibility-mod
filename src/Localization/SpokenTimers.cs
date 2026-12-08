using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// Durations written as clock digits ("02:30"), by the game and by the mod. Most voices read them
	/// well enough. The voices of some languages may say a time of day, "half past two" (on the
	/// translators' word; nobody has listened to them all): there every line has its
	/// durations put into words just before it is spoken. No game types, so it is unit tested.
	/// </summary>
	public static class SpokenTimers {
		// The languages this is done in. The one place to change it.
		private static readonly HashSet<string> MisreadIn = new HashSet<string> { "ja", "zh-CN", "zh-CT" };

		// m:ss, mm:ss, h:mm:ss or d:hh:mm:ss. Not after a year: that is a date with a real time of
		// day, which the game's news can have.
		private static readonly Regex Timer = new Regex(
			@"(?<![\d:]|[12]\d{3} )(?:(?:(?<d>\d+):)?(?<h>\d+):)?(?<m>\d{1,3}):(?<s>\d{2})(?![\d:])", RegexOptions.Compiled);

		/// <summary>The text with its durations in words, in a language that needs it; else the text
		/// as it is. <paramref name="words"/> says hours, minutes and seconds.</summary>
		public static string Rewrite(string text, string language, Func<int, int, int, string> words) {
			if (text == null || text.IndexOf(':') < 0 || !MisreadIn.Contains(language)) return text;
			return Timer.Replace(text, m => words(Number(m, "d") * 24 + Number(m, "h"), Number(m, "m"), Number(m, "s")));
		}

		private static int Number(Match match, string group) => int.TryParse(match.Groups[group].Value, out int number) ? number : 0;
	}
}
