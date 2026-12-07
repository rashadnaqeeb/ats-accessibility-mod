using ATSAccessibility.Input;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Screens.Guidance {
	/// <summary>Tutorials, help text and the encyclopedia.</summary>
	internal static class GuidanceRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new WikiScreen());
			ScreenManager.Register(new TutorialScreen());
			ScreenManager.Register(new TutorialStartScreen());
			ScreenManager.Register(new IntroScreen());
			TutorialGuide.Register();
		}

		public static void RegisterInput() {
			// Global: the instruction must be repeatable from the map, the HUD, a panel or a popup,
			// wherever the tutorial has sent the player.
			InputManager.Register("guidance.tutorial.repeat", "guidance.bind.tutorial.repeat", InputCategory.Global, TutorialGuide.Repeat)
				.AddBinding(Key.F1, shift: true);
		}

		public static void RegisterSettings() { }

		/// <summary>Once a frame, from the module's tick.</summary>
		public static void Tick() => TutorialGuide.Poll();
	}
}
