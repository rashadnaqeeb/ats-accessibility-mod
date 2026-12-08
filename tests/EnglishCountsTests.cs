using ATSAccessibility.Localization;
using Xunit;

namespace ATSAccessibility.Tests {
	public class EnglishCountsTests {
		[Theory]
		[InlineData("Complete 1 trade routes", "Complete 1 trade route")]
		[InlineData("Have at least 1 Hearths upgraded to level: Encampment (Level 1)", "Have at least 1 Hearth upgraded to level: Encampment (Level 1)")]
		[InlineData("discover 1 Dangerous or Forbidden Glades", "discover 1 Dangerous or Forbidden Glade")]
		[InlineData("Upgrade 4 building(s) to level 2", "Upgrade 4 buildings to level 2")]
		[InlineData("Maintain at least 1 stack(s) of it", "Maintain at least 1 stack of it")]
		[InlineData("Complete any 2 Dangerous or Forbidden Glade Event(s).", "Complete any 2 Dangerous or Forbidden Glade Events.")]
		[InlineData("fulfill the following need(s): Housing", "fulfill the following needs: Housing")]
		[InlineData("Complete 11 trade routes", "Complete 11 trade routes")]
		[InlineData("since Year 1 villagers left", "since Year 1 villagers left")]
		[InlineData("0.1 points", "0.1 points")]
		public void ANounFollowsItsNumber(string text, string spoken) => Assert.Equal(spoken, EnglishCounts.Fix(text));
	}
}
