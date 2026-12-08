using System.Collections.Generic;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// Which plural form a count takes in each of the mod's languages, by the language's own rule
	/// (the categories of the Unicode plural rules, cut down to what these languages use). A plural
	/// entry in a string table holds one text per category of its language. No game types, so the
	/// rules are unit tested.
	/// </summary>
	public static class PluralRules {
		public const string One = "one";
		public const string Few = "few";
		public const string Many = "many";
		public const string Other = "other";

		private static readonly string[] OneOther = { One, Other };
		private static readonly string[] OneFewMany = { One, Few, Many };
		private static readonly string[] OneFewOther = { One, Few, Other };
		private static readonly string[] OnlyOther = { Other };

		/// <summary>The categories a plural entry of this language holds.</summary>
		public static IReadOnlyList<string> Categories(string language) {
			switch (language) {
				case "pl":
				case "ru":
				case "ua":
					return OneFewMany;
				case "cs":
					return OneFewOther;
				case "th":
				case "zh-CN":
				case "zh-CT":
				case "ja":
				case "ko":
				case "hu": // a counted noun stays singular in Hungarian and Turkish
				case "tr":
					return OnlyOther;
				default:
					return OneOther; // en, de, es, es-LATAM, fr, pt, it, and English for anything else
			}
		}

		/// <summary>The category a count takes in this language.</summary>
		public static string Category(string language, int count) {
			int n = count < 0 ? -count : count;
			switch (language) {
				case "ru":
				case "ua": {
					int last = n % 10, lastTwo = n % 100;
					if (last == 1 && lastTwo != 11) return One;
					if (last >= 2 && last <= 4 && (lastTwo < 12 || lastTwo > 14)) return Few;
					return Many;
				}
				case "pl": {
					if (n == 1) return One;
					int last = n % 10, lastTwo = n % 100;
					if (last >= 2 && last <= 4 && (lastTwo < 12 || lastTwo > 14)) return Few;
					return Many;
				}
				case "cs":
					return n == 1 ? One : n >= 2 && n <= 4 ? Few : Other; // 22 and up do not go back to few
				case "fr":
				case "pt":
					return n <= 1 ? One : Other; // 0 and 1 are singular
				case "th":
				case "zh-CN":
				case "zh-CT":
				case "ja":
				case "ko":
				case "hu":
				case "tr":
					return Other;
				default:
					return n == 1 ? One : Other;
			}
		}

		/// <summary>The form of an entry for a count in a language, or null when the entry lacks it.</summary>
		public static string Pick(IReadOnlyDictionary<string, string> forms, string language, int count) {
			if (forms == null) return null;
			return forms.TryGetValue(Category(language, count), out var text) && !string.IsNullOrEmpty(text) ? text : null;
		}
	}
}
