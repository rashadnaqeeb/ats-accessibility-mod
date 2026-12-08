namespace ATSAccessibility.Localization {
	/// <summary>A length of time in words: "2 minutes 30 seconds".</summary>
	public static class Durations {
		/// <summary>Hours, minutes and seconds, leaving out the parts that are zero.</summary>
		public static string Words(int hours, int minutes, int seconds) {
			string hoursPart = Plurals.Text("settlement.time.hours", hours, new { count = hours });
			string minutesPart = Plurals.Text("settlement.time.minutes", minutes, new { count = minutes });
			string secondsPart = Plurals.Text("settlement.time.seconds", seconds, new { count = seconds });
			string rest = minutes == 0 ? secondsPart
				: seconds == 0 ? minutesPart
				: Loc.T("settlement.time.both", new { minutes = minutesPart, seconds = secondsPart });
			if (hours == 0) return rest;
			return minutes == 0 && seconds == 0 ? hoursPart : Loc.T("settlement.time.with_hours", new { hours = hoursPart, rest });
		}
	}
}
