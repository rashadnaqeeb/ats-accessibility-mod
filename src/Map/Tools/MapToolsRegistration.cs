using System;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// The settlement map's tools, called from <c>ModuleMain</c> after the map core and the
	/// scanner: placement, moving, roads, tree marking, bookmarks, the range guide, the worker
	/// keys, what Enter does on trees and lakes, and the panels of map objects.
	/// </summary>
	internal static class MapToolsRegistration {
		public static void RegisterInput() {
			GamePointer.Reset();
			HeldModifiers.Reset();
			ModeKeys.RegisterInput();
			BuildTools.RegisterInput();
			TreeMarking.RegisterInput();
			Bookmarks.RegisterInput();
			RangeGuide.RegisterInput();
			WorkerKeys.RegisterInput();
			MapPriority.RegisterInput();
			BlightAndRain.RegisterInput();
		}

		public static void RegisterSettings() { }

		public static void RegisterScreens() {
			BuildTools.RegisterScreens();
			TreeMarking.RegisterScreens();
			TileExtras.RegisterScreens();
			ObjectPanels.RegisterScreens();
		}

		/// <summary>Every frame: notice the game starting or dropping a placement or a move, and
		/// another settlement.</summary>
		public static void Tick() {
			BuildTools.Tick();
			Bookmarks.Tick();
		}

		public static void Dispose() {
			BuildTools.Dispose();
			GamePointer.Dispose();
			MapHover.Dispose();
			HeldModifiers.Dispose();
			Bookmarks.Reset();
			WorkerKeys.Reset();
		}

		/// <summary>Speak the answer to a key the player just pressed.</summary>
		internal static void Say(string text) {
			if (!string.IsNullOrEmpty(text)) Tts.Speak(text, interrupt: true);
		}

		/// <summary>A key the game would refuse: its failed sound, then why.</summary>
		internal static void Refuse(string reason) {
			Eremite.MB.SoundsManager.PlayFailedSound();
			Say(reason);
		}
	}
}
