namespace ATSAccessibility.Localization {
	/// <summary>
	/// Counted text. A plural entry of a string table holds one form per plural category of its
	/// language (<see cref="PluralRules"/>); the form for the count is picked and its variables
	/// filled. See <c>docs/strings.md</c>, "Plural forms".
	/// </summary>
	public static class Plurals {
		/// <summary>The mod's own counted string: the form of <paramref name="key"/> for
		/// <paramref name="count"/>, with <paramref name="args"/> filled in (pass the count among
		/// them). Untranslated, it is the English form, like any string of the mod.</summary>
		public static string Text(string key, int count, object args) {
			string form = Form(key, count, englishFallback: true);
			return form == null ? null : Message.Raw(form, args).Resolve();
		}

		/// <summary>
		/// Several of a thing the game names only in the singular: "3 Clay Deposits". One is the
		/// game's name alone. The plural comes from the table <c>plurals.json</c>, keyed
		/// <c>plurals.&lt;kind&gt;.&lt;model name&gt;</c>; a thing it has no entry for, or one not
		/// yet translated in the player's language, is "Clay Deposit x3" with the game's name. An
		/// English plural is never used in another language.
		/// </summary>
		public static string Name(string kind, string model, string name, int count) {
			if (count == 1 || string.IsNullOrEmpty(model)) return count == 1 ? name : Times(name, count);
			// loc-used: plurals.*
			string form = Form("plurals." + kind + "." + model, count, englishFallback: false);
			return form != null ? Message.Raw(form, new { count }).Resolve() : Times(name, count);
		}

		/// <summary>An amount of a thing, in the form its number asks for: "3/10 Human Houses" for
		/// <paramref name="shown"/> "3/10" and a count of 10. A thing with no entry keeps the game's
		/// name.</summary>
		public static string Counted(string kind, string model, string name, int count, string shown) {
			string form = Form("plurals." + kind + "." + model, count, englishFallback: false);
			return form != null ? Message.Raw(form, new { count = shown }).Resolve() : shown + " " + name;
		}

		/// <summary>Whether the player's language has the plural of a thing.</summary>
		public static bool Has(string kind, string model) => Form("plurals." + kind + "." + model, 2, englishFallback: false) != null;

		/// <summary>"Clay Deposit x3": a count of a thing the mod has no plural for.</summary>
		public static string Times(string name, int count)
			=> Text("plurals.times", count, new { name, count }) ?? name + " x" + count;

		private static string Form(string key, int count, bool englishFallback) {
			var forms = LocalizationManager.PluralForms(key, englishFallback, out string language);
			return PluralRules.Pick(forms, language, count);
		}
	}
}
