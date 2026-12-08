using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ATSAccessibility {
	// The stand-in for the game's icon names (the module implements this in src/UI/Tooltips).
	public static partial class TextUtil {
		internal static readonly Dictionary<string, string> TestIcons = new Dictionary<string, string> {
			{ "[mat raw] wood", "Wood" },
			{ "[valuable] amber", "Amber" },
			{ "amber_a", "Amber" },
			{ "grade2", "2 stars" },
			{ "arrow", "to" },
			{ "arrow_green_right", "to" },
			{ "dangerous", "Dangerous" },
			{ "seal_fragments", "Seal Fragments" },
			{ "coats_de", "Mäntel" },
			{ "coats_pl", "Płaszcze" },
			{ "wood_ru", "Древесина" },
			{ "coats_zh", "外衣" },
			{ "[packs] pack of trade goods", "Pack of Trade Goods" },
		};

		static partial void ResolveIcon(string name, ref string spoken) {
			TestIcons.TryGetValue(name.ToLowerInvariant(), out spoken);
		}
	}
}

namespace ATSAccessibility.Tests {
	public class TextUtilTests {
		[Theory]
		[InlineData(null, null)]
		[InlineData("", "")]
		[InlineData("Plain text", "Plain text")]
		[InlineData("<color=#fff>W</color>ood", "Wood")]
		[InlineData("<b>Bold</b> and <i>italic</i>", "Bold and italic")]
		[InlineData("<#FF0000>Red</color>", "Red")]
		[InlineData("<style=N1>Narration</style>", "Narration")]
		[InlineData("<style=\"link>Broken quote</style>", "Broken quote")]
		[InlineData("<link=\"discord\">Discord</link>", "Discord")]
		[InlineData("H<sub>2</sub>O", "H2O")]
		[InlineData("  several   spaces\tand\ttabs  ", "several spaces and tabs")]
		[InlineData("line one\nline two", "line one line two")]
		[InlineData("line one<br>line two", "line one line two")]
		public void TagsGoAndContentStays(string raw, string spoken) {
			Assert.Equal(spoken, TextUtil.StripRichText(raw));
		}

		[Theory]
		[InlineData("a < b", "a < b")]
		[InlineData("3 > 2", "3 > 2")]
		[InlineData("x < 5 and y > 2", "x < 5 and y > 2")]
		public void ABareAngleBracketIsNotATag(string raw, string spoken) {
			Assert.Equal(spoken, TextUtil.StripRichText(raw));
		}

		[Theory]
		// An amount with only the icon: the icon is the name.
		[InlineData("5 <sprite name=[mat raw] wood>", "5 Wood")]
		[InlineData("5 <sprite name=\"[mat raw] wood\">", "5 Wood")]
		[InlineData("5<sprite name=[mat raw] wood>", "5 Wood")]
		[InlineData("0.45 <sprite name=\"amber_a\">", "0.45 Amber")]
		[InlineData("0.45<sprite name=\"amber_a\">.", "0.45 Amber.")]
		// The game's "icon, name" pair: the name is said once.
		[InlineData("<sprite name=\"[mat raw] wood\"> Wood", "Wood")]
		[InlineData("+10 to <sprite name=\"[mat raw] wood\"> Wood production.", "+10 to Wood production.")]
		[InlineData("<sprite name=\"[mat raw] wood\"> <color=#fff>Wood</color>", "Wood")]
		[InlineData("Trees give <sprite name=\"[mat raw] wood\"> more wood.", "Trees give more wood.")]
		// The name inside a longer word does not count as said.
		[InlineData("<sprite name=\"[mat raw] wood\"> for Woodcutters", "Wood for Woodcutters")]
		// Each icon is judged against the text up to the next one.
		[InlineData("2 <sprite name=[mat raw] wood> 3 <sprite name=\"[valuable] amber\"> Amber", "2 Wood 3 Amber")]
		[InlineData("Planks<sprite name=grade2>", "Planks 2 stars")]
		[InlineData("Planks (<sprite name=grade2>)", "Planks (2 stars)")]
		[InlineData("<sprite name=grade2 tint=1>", "2 stars")]
		[InlineData("<sprite tint=1 name=\"grade2\">", "2 stars")]
		[InlineData("3 <sprite name=\"arrow_green_right\"> 5", "3 to 5")]
		public void AnIconBecomesItsName(string raw, string spoken) {
			Assert.Equal(spoken, TextUtil.StripRichText(raw));
		}

		[Theory]
		// The word first, the icon after it.
		[InlineData("Dangerous Glades (<sprite name=\"dangerous\">) is increased", "Dangerous Glades is increased")]
		[InlineData("10 Seal Fragments <sprite name=seal_fragments>", "10 Seal Fragments")]
		[InlineData("石工（<sprite name=\"no_such_icon\">）で熟練", "石工で熟練")]
		[InlineData("<color=red>Seal Fragments</color>: 3 <sprite name=seal_fragments>", "Seal Fragments: 3")]
		// Too far back to be the icon's own word.
		[InlineData("Dangerous storms reduce the yield of glades (<sprite name=\"dangerous\">)", "Dangerous storms reduce the yield of glades (Dangerous)")]
		// An inflected form of the name.
		[InlineData("Bedürfnis nach <sprite name=\"coats_de\"> Mänteln", "Bedürfnis nach Mänteln")]
		[InlineData("<sprite name=\"coats_pl\"> Płaszczy", "Płaszczy")]
		[InlineData("больше <sprite name=\"wood_ru\"> древесины", "больше древесины")]
		// Each word of the name in another form: a plural inside the name.
		[InlineData("<sprite name=\"[packs] pack of trade goods\"> Packs of trade goods are worth 25% more.", "Packs of trade goods are worth 25% more.")]
		[InlineData("3 <sprite name=\"[packs] pack of trade goods\"> for a pack", "3 Pack of Trade Goods for a pack")]
		[InlineData("<sprite name=\"[mat raw] wood\"> Woods", "Woods")]
		// A script without spaces: the name runs into the next word.
		[InlineData("<sprite name=\"coats_zh\">外衣需求得到满足", "外衣需求得到满足")]
		[InlineData("5 <sprite name=\"coats_zh\">", "5 外衣")]
		public void AnIconBesideItsOwnWordIsDropped(string raw, string spoken) {
			Assert.Equal(spoken, TextUtil.StripRichText(raw));
		}

		[Theory]
		[InlineData("Press <sprite name=ig_buttonSouth> to confirm", "Press to confirm")]
		[InlineData("Info <sprite name=\"ui_info\">", "Info")]
		[InlineData("Cost (<sprite name=unknown>)", "Cost")]
		[InlineData("Done <sprite name=unknown>.", "Done.")]
		public void AnIconWithNoNameIsDropped(string raw, string spoken) {
			Assert.Equal(spoken, TextUtil.StripRichText(raw));
		}

		[Theory]
		[InlineData("‑5", "-5")]              // non-breaking hyphen, the game's "+0;‑0" format
		[InlineData("–10 %", "-10 %")]   // en dash and a non-breaking space before the percent
		[InlineData("well‑known", "well‑known")] // a real hyphen between letters stays
		[InlineData("1–5", "1-5")]            // a range reads as one too
		[InlineData("a​b", "ab")]
		[InlineData("• first", "first")]
		[InlineData("low -> high", "low to high")]
		[InlineData("low → high", "low to high")]
		[InlineData("<color=#a9a9a9>low</color> -> <color=#adff2f>high</color>", "low to high")]
		public void SymbolsASynthesizerSkipsAreReplaced(string raw, string spoken) {
			Assert.Equal(spoken, TextUtil.StripRichText(raw));
		}

		[Fact]
		public void ParagraphsSplitOnLineBreaksAndDropBlankLines() {
			var parts = TextUtil.Paragraphs("<b>First</b>\n\n  Second <sprite name=grade2>\n<color=red></color>\n• Third<br>Fourth").ToList();
			Assert.Equal(4, parts.Count);
			Assert.Equal("<b>First</b>", parts[0]); // markup stays for link finding
			Assert.Equal("Second 2 stars", TextUtil.StripRichText(parts[1]));
			Assert.Equal("Third", TextUtil.StripRichText(parts[2]));
			Assert.Equal("Fourth", TextUtil.StripRichText(parts[3]));
		}

		[Fact]
		public void IconsInListsSpriteNamesInOrder() {
			var names = TextUtil.IconsIn("5 <sprite name=[mat raw] wood>, <sprite name=\"grade2\"> and <b>bold</b>").ToList();
			Assert.Equal(new[] { "[mat raw] wood", "grade2" }, names);
			Assert.Empty(TextUtil.IconsIn("no icons"));
			Assert.Empty(TextUtil.IconsIn(null));
		}

		[Fact]
		public void DiacriticsFold() {
			Assert.Equal("Seance", TextUtil.RemoveDiacritics("Séance"));
			Assert.Equal("oeuvre", TextUtil.RemoveDiacritics("œuvre"));
		}

        [Theory]
        [InlineData("Sell 5 goods. Any trader will do.", "Sell 5 goods")]
        [InlineData("Заработать 5 оч. репутации. Любым путём.", "Заработать 5 оч. репутации")]
        [InlineData("Dosáhni 2. úrovně ohniště.", "Dosáhni 2. úrovně ohniště")]
        [InlineData("木材を5個売る。どの商人でもよい。", "木材を5個売る")]
        public void AShortFormDoesNotEndTheFirstSentence(string text, string first) => Assert.Equal(first, TextUtil.FirstSentence(text));

        [Theory]
        [InlineData("Human firekeepers create a link. Impatience grows 25% slower.", "Impatience grows 25% slower. Human firekeepers create a link")]
        [InlineData("Lizard firekeepers are adept. (+1 to Global Resolve)", "+1 to Global Resolve. Lizard firekeepers are adept")]
        [InlineData("\u4eba\u985e\u3002\u6e1b\u5c11 25%\u3002", "\u6e1b\u5c11 25%\u3002\u4eba\u985e")]
        [InlineData("Only one sentence.", "Only one sentence")]
        public void WhatAnEffectDoesComesBeforeTheFlavour(string text, string rest) => Assert.Equal(rest, TextUtil.FirstSentenceLast(text));

        [Theory]
        [InlineData("<u><b>Condition:</b></u>", true)]
        [InlineData("<b>HUD Shortcuts</b>:", true)]
        [InlineData("<b>Wood</b> is needed", false)]
        [InlineData("<b>Wood</b> and <b>Coal</b>", false)]
        [InlineData("<b>This cannot be undone.</b>", false)]
        [InlineData("Condition:", false)]
        public void AParagraphAllInBoldIsAHeading(string paragraph, bool heading) => Assert.Equal(heading, TextUtil.IsHeading(paragraph));
    }
}
