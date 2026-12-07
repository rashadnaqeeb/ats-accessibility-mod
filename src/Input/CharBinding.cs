namespace ATSAccessibility.Input {
	/// <summary>
	/// A key named by the character it types, not by its place on the keyboard: the question mark is
	/// Shift+Slash on a US keyboard and elsewhere on a German or French one. It fires on the typed
	/// character, once per press. It stands aside whenever typed characters belong to someone else: a
	/// text field, a line typed for the mod, a search already being typed (see InputManager).
	/// </summary>
	public sealed class CharBinding: InputBinding {
		public char Character { get; }

		public CharBinding(char character) {
			Character = character;
		}

		// Takes the character, so a menu does not also search for it.
		public override bool JustPressed() => TypedText.Consume(Character);
		public override bool Held() => false;
		public override bool Released() => false;

		public override string DisplayName => Character == '?' ? Loc.T("common.key.QuestionMark") : Character.ToString();

		public override string Type => "char";
		public override string Serialize() => Character.ToString();
		public static CharBinding Deserialize(string data) => data != null && data.Length == 1 ? new CharBinding(data[0]) : null;
	}
}
