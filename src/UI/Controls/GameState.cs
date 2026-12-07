using Eremite.Controller;

namespace ATSAccessibility.UI.Controls {
	/// <summary>Facts about the game as a whole, read live.</summary>
	public static class GameState {
		/// <summary>True while the game's loading screen is up (it is held by a lock each loader
		/// takes and releases), and before the game's controller exists. A sighted player sees
		/// nothing else during that time, so no mod screen reads anything either: views under a
		/// loading screen still hold their prefab's placeholder texts.</summary>
		public static bool Loading {
			get {
				var controller = MainController.Instance as MainController;
				if (controller == null || controller.refs == null) return true;
				var screen = controller.refs.loadingScreen;
				return screen != null && !screen.Destroyed && screen.IsLocked();
			}
		}
	}
}
