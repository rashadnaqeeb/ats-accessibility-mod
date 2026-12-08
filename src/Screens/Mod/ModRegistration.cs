using ATSAccessibility.Input;
using ATSAccessibility.Settings;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>The mod's own screens: the mod menu, mod settings, key rebinding and help.</summary>
	internal static class ModRegistration {
		public static void RegisterScreens() {
			ScreenManager.Register(new ModMenuScreen());
			ScreenManager.Register(new HelpScreen());
		}

		/// <summary>The two keys are registered with the other "everywhere" keys.</summary>
		public static void RegisterInput() {
			InputManager.Find("mod.menu").Performed += ModMenuScreen.Toggle;
			InputManager.Find("help.keys").Performed += HelpScreen.Toggle;
		}

		/// <summary>Called after speech and the control parts are registered, so this is also where they get
		/// their place: speech first, the per-control details last, the rest as registered.</summary>
		public static void RegisterSettings() {
			var general = new CategorySetting("mod", "mod.settings.general", localizationKey: "mod.settings.general") { SortPriority = 50 };
			CoreSettings.RegisterMenuWrap(general);
			CoreSettings.RegisterSubmenus(general);
			UpdateCheck.RegisterSettings(general);
			ModSettings.Root.Add(general);

			var speech = ModSettings.Root.Get<CategorySetting>("speech");
			if (speech != null) speech.SortPriority = -100;

			// With names off the menus would say nothing, this one included: not offered.
			var announcements = ModSettings.Root.Get<CategorySetting>("announcements");
			if (announcements != null) {
				announcements.SortPriority = -50;
				Hide(announcements, AnnouncementKinds.Label);
			}
			var controls = ModSettings.Root.Get<CategorySetting>("ui");
			if (controls == null) return;
			controls.SortPriority = 100;
			foreach (var child in controls.Children) {
				var parts = (child as CategorySetting)?.Get<CategorySetting>("announcements");
				if (parts == null) continue;
				parts.Inline = true; // a control's group holds nothing else
				Hide(parts, AnnouncementKinds.Label);
			}
		}

		private static void Hide(CategorySetting parent, string key) {
			var child = parent.GetByKey(key);
			if (child != null) child.Hidden = true;
		}

		public static void Tick() => UpdateCheck.Tick();

		public static void Dispose() {
			ModMenuScreen.Reset();
			HelpScreen.CloseHelp();
			UpdateCheck.Reset();
		}
	}
}
