using System.Collections.Generic;
using ATSAccessibility.Looks;
using Xunit;

namespace ATSAccessibility.Tests {
	public class LookTextTests {
		private static LookText House() {
			var look = new LookText();
			look.States["level"] = new List<string> { "0", "1", "2" };
			look.States["storm"] = new List<string> { "no", "yes" };
			look.Slots.Add(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(null, "A hall.") });
			look.Slots.Add(new List<KeyValuePair<string, string>> {
				new KeyValuePair<string, string>("level=0", "The gable is bare."),
				new KeyValuePair<string, string>("level=1,2&storm=yes", "A wet skull hangs there."),
			});
			return look;
		}

		[Theory]
		[InlineData(null, null, "A hall. The gable is bare.")]
		[InlineData("2", "yes", "A hall. A wet skull hangs there.")]
		[InlineData("2", "no", "A hall.")]
		public void ASlotSaysTheSentenceOfTheStateNow(string level, string storm, string said) =>
			Assert.Equal(said, House().Say(state => state == "level" ? level : storm));
	}
}
