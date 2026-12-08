using ATSAccessibility.Localization;
using Xunit;

namespace ATSAccessibility.Tests {
	/// <summary>Durations in clock digits become words; a time of day stays.</summary>
	public class SpokenTimersTests {
		private static string Rewrite(string text)
			=> SpokenTimers.Rewrite(text, (h, m, s) => "[" + h + " " + m + " " + s + "]");

		[Theory]
		[InlineData("02:30", "[0 2 30]")]
		[InlineData("0:30", "[0 0 30]")]
		[InlineData("In 00:44: Curse", "In [0 0 44]: Curse")]
		[InlineData("00:44 to go", "[0 0 44] to go")]
		[InlineData("残り02:30です", "残り[0 2 30]です")]
		[InlineData("01:15 (00:45)", "[0 1 15] ([0 0 45])")]
		[InlineData("11:59:08", "[11 59 8]")]
		[InlineData("2:05:10:00", "[53 10 0]")]
		public void DurationsBecomeWords(string text, string spoken) {
			Assert.Equal(spoken, Rewrite(text));
		}

		[Theory]
		[InlineData("木材: 30")]
		[InlineData("木材:30")]
		[InlineData("3:1")]
		[InlineData("12:345")]
		[InlineData("Mon 07 Dec 2026 14:30")]
		[InlineData("Live at 18:00 UTC or 6:00 PM")]
		[InlineData("")]
		public void OtherColonsStay(string text) {
			Assert.Equal(text, Rewrite(text));
		}

		[Fact]
		public void NoTextIsNoText() => Assert.Null(Rewrite(null));
	}
}
