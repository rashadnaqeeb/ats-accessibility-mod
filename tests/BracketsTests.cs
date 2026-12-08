using ATSAccessibility.Localization;
using Xunit;

namespace ATSAccessibility.Tests {
	public class BracketsTests {
		[Theory]
		[InlineData("Specialization bonus: Warmth (Comfortable), Meat production (Proficiency)", "Specialization bonus: Warmth Comfortable, Meat production Proficiency")]
		[InlineData("Can produce: Jerky (3 stars), Pottery (1 star).", "Can produce: Jerky 3 stars, Pottery 1 star.")]
		[InlineData("Clay Node (Large) marked", "Clay Node Large marked")]
		[InlineData("Engine I (1/3), set to 2", "Engine I 1/3, set to 2")]
		[InlineData("Level 2 (3 stars)", "Level 2, 3 stars")]
		[InlineData("(Stormforged)", "Stormforged")]
		[InlineData("Feedback [F11]", "Feedback F11")]
		[InlineData("Hold [SHIFT] when removing buildings", "Hold SHIFT when removing buildings")]
		[InlineData("粘土（大）", "粘土 大")]
		[InlineData("less pollution (Blightrot) is generated", "less pollution (Blightrot) is generated")]
		[InlineData("Planks (made from wood), bricks", "Planks (made from wood), bricks")]
		[InlineData("a Warehouse (depending on whichever is closer).", "a Warehouse (depending on whichever is closer).")]
		[InlineData("building(s)", "building(s)")]
		[InlineData("(", "(")]
		public void ALabelLosesItsBrackets(string text, string spoken) => Assert.Equal(spoken, Brackets.Drop(text));
	}
}
