using ATSAccessibility.Localization;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>Durations in clock digits become words only in the languages whose voices read them as
	/// a time of day.</summary>
	public class SpokenTimersTests {
		private static string Rewrite(string text, string language)
			=> SpokenTimers.Rewrite(text, language, (h, m, s) => "[" + h + " " + m + " " + s + "]");

		[Theory]
		[InlineData("en")]
		[InlineData("de")]
		[InlineData("ko")]
		[InlineData(null)]
		public void OtherLanguagesKeepTheDigits(string language) {
			Assert.Equal("Planks in 02:30", Rewrite("Planks in 02:30", language ?? ""));
		}

		[Theory]
		[InlineData("02:30", "[0 2 30]")]
		[InlineData("0:30", "[0 0 30]")]
		[InlineData("残り02:30です", "残り[0 2 30]です")]
		[InlineData("01:15 (00:45)", "[0 1 15] ([0 0 45])")]
		[InlineData("11:59:08", "[11 59 8]")]
		[InlineData("2:05:10:00", "[53 10 0]")]
		public void DurationsBecomeWords(string text, string spoken) {
			foreach (string language in new[] { "ja", "zh-CN", "zh-CT" }) Assert.Equal(spoken, Rewrite(text, language));
		}

		[Theory]
		[InlineData("木材: 30")]
		[InlineData("木材:30")]
		[InlineData("3:1")]
		[InlineData("12:345")]
		[InlineData("Mon 07 Dec 2026 14:30")]
		[InlineData("")]
		public void OtherColonsStay(string text) {
			Assert.Equal(text, Rewrite(text, "ja"));
		}

		[Fact]
		public void NoTextIsNoText() => Assert.Null(Rewrite(null, "ja"));
	}
}
