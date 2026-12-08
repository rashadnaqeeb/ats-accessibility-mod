using ATSAccessibility.Localization;
using Xunit;

namespace ATSAccessibility.Tests {
	public class BracketsTests {
		[Theory]
		[InlineData("Clay Node (Large)", "Clay Node, Large")]
		[InlineData("Clay Node (Large), 1 Beaver", "Clay Node, Large, 1 Beaver")]
		[InlineData("Clay Node (Large). 10e, 5n", "Clay Node, Large. 10e, 5n")]
		[InlineData("Clay Node (Large) removed", "Clay Node Large removed")]
		[InlineData("Engine I (1/3), set to 2", "Engine I, 1/3, set to 2")]
		[InlineData("Specialization bonus: Meat production (Proficiency)", "Specialization bonus: Meat production, Proficiency")]
		// Items of a list
		[InlineData("Specialization bonus: Warmth (Comfortable), Meat production (Proficiency)", "Specialization bonus: Warmth Comfortable, Meat production Proficiency")]
		[InlineData("Can produce: Jerky (3 stars), Pottery (1 star), Incense (1 star).", "Can produce: Jerky 3 stars, Pottery 1 star, Incense 1 star.")]
		[InlineData("Planks (made out of wood), bricks (made out of clay)", "Planks (made out of wood), bricks (made out of clay)")]
		[InlineData("at: Tavern (blueprint owned), Forum, Guild House", "at: Tavern blueprint owned, Forum, Guild House")]
		// Remarks
		[InlineData("or a Warehouse (depending on whichever is closer).", "or a Warehouse, depending on whichever is closer.")]
		[InlineData("less pollution (Blightrot) is generated", "less pollution, Blightrot, is generated")]
		[InlineData("Processed foods (jerky, skewers, pies, paste) give more", "Processed foods (jerky, skewers, pies, paste) give more")]
		[InlineData("will be destroyed. (Hold [SHIFT] to skip this popup)", "will be destroyed. Hold SHIFT to skip this popup")]
		[InlineData("(Stormforged)", "Stormforged")]
		[InlineData("Feedback [F11]", "Feedback F11")]
		[InlineData("粘土（大）", "粘土 大")]
		[InlineData("building(s)", "building(s)")]
		[InlineData("(", "(")]
		public void BracketsAreNotSpoken(string text, string spoken) => Assert.Equal(spoken, Brackets.Drop(text));
	}
}
