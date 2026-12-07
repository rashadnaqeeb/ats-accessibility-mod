using System;

namespace ATSAccessibility.Screens {
	/// <summary>
	/// A screen whose activity is a simple predicate against live game state, with no content of its
	/// own: it marks a game state on the stack (so the input categories and the screen name follow it)
	/// without a subclass each. Screens with content get their own Screen subclass.
	/// </summary>
	public sealed class PredicateScreen: Screen {
		private readonly Func<bool> _isActive;
		private readonly string _nameKey;

		public override string Key { get; }
		public override int Layer { get; }

		/// <summary>The screen's name, resolved from <c>nameKey</c> at the moment of speaking so a game
		/// language change applies at once. Null key = silent.</summary>
		public override string ScreenName => _nameKey == null ? null : Loc.T(_nameKey);

		public PredicateScreen(string key, string nameKey, int layer, Func<bool> isActive) {
			Key = key;
			_nameKey = nameKey;
			Layer = layer;
			_isActive = isActive;
		}

		public override bool IsActive() => _isActive != null && _isActive();
	}
}
