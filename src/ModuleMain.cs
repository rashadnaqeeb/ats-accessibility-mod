using System;
using System.IO;
using ATSAccessibility.Input;
using ATSAccessibility.Modularity;
using ATSAccessibility.Screens;

namespace ATSAccessibility {
	/// <summary>
	/// The module entry: the host creates it, calls Load once, Tick every frame, and Dispose before a
	/// reload swaps in the next generation. Load may also run again on this same assembly after
	/// Dispose (the loader rolls back to the old generation when a new build fails to start), so
	/// Dispose undoes every hook into the game and the host. A few caches of views are not emptied
	/// there: each checks that its object is still alive, and the maps reset theirs at the next Load.
	///
	/// Each area registers through its own class, beside its code.
	/// </summary>
	public sealed class ModuleMain: IModModule {
		// Focus mode engages on the first frame it can (the game's input may not exist at load).
		private static bool _bootFocusPending;
#if DEBUG
		// True once this assembly's Load has completed at least once.
		private static bool _startedBefore;
#endif

		/// <summary>Where the mod's settings.json lives: survives a redeploy of the plugin folder.</summary>
		private static string SettingsDir => Path.Combine(BepInEx.Paths.ConfigPath, "ATSAccessibility");

		public void Load() {
			// Exceptions propagate on purpose: the loader disposes a module whose Load threw and keeps
			// the previous generation running.
			_bootFocusPending = true;

			// 1. Strings first: everything after may resolve a label.
			Localization.LocalizationManager.Initialize();

			// 2. Input actions. Before settings, so the saved key bindings load onto them. The mod's
			// keys stand down while the player types in a game text field.
			InputManager.TypingInGameField = () => UI.Controls.GameState.TypingInField;
			InputManager.MapAnywhere = () => Map.SettlementMap.Loaded ? InputCategory.SettlementAnywhere
				: Map.HexMap.Loaded ? InputCategory.WorldMapAnywhere : (InputCategory?)null;
			CoreInput.Register();
			Screens.Common.CommonRegistration.RegisterInput();
			Screens.Settlement.SettlementRegistration.RegisterInput();
			Screens.Buildings.BuildingsRegistration.RegisterInput();
			Screens.BuildingsCivic.BuildingsCivicRegistration.RegisterInput();
			Screens.BuildingsService.BuildingsServiceRegistration.RegisterInput();
			Screens.Choices.ChoicesRegistration.RegisterInput();
			Screens.Economy.EconomyRegistration.RegisterInput();
			Screens.WorldMap.WorldMapRegistration.RegisterInput();
			Map.Scanner.ScannerRegistration.RegisterInput(); // after both maps: it registers through their keys
			Map.Tools.MapToolsRegistration.RegisterInput();  // after the settlement map, through its keys
			Screens.Meta.MetaRegistration.RegisterInput();
			Screens.Guidance.GuidanceRegistration.RegisterInput();
			Screens.Mod.ModRegistration.RegisterInput();
			Events.EventsRegistration.RegisterInput();

			// 3. The settings tree, then load the saved values over the defaults.
			CoreSettings.Register();
			var speech = Speech.SpeechManager.NewCategory();
			Speech.SpeechManager.RegisterSettings(speech);
			Settings.ModSettings.Root.Add(speech);
			Screens.Common.CommonRegistration.RegisterSettings();
			Screens.Settlement.SettlementRegistration.RegisterSettings();
			Screens.Buildings.BuildingsRegistration.RegisterSettings();
			Screens.BuildingsCivic.BuildingsCivicRegistration.RegisterSettings();
			Screens.BuildingsService.BuildingsServiceRegistration.RegisterSettings();
			Screens.Choices.ChoicesRegistration.RegisterSettings();
			Screens.Economy.EconomyRegistration.RegisterSettings();
			Screens.WorldMap.WorldMapRegistration.RegisterSettings();
			Map.Scanner.ScannerRegistration.RegisterSettings();
			Map.Tools.MapToolsRegistration.RegisterSettings();
			Screens.Meta.MetaRegistration.RegisterSettings();
			Screens.Guidance.GuidanceRegistration.RegisterSettings();
			Screens.Mod.ModRegistration.RegisterSettings();
			Events.EventsRegistration.RegisterSettings();
			CoreSettings.RegisterBindings(); // after every area's input, so every action gets a row
			Settings.ModSettings.Initialize(SettingsDir);
			Screens.Mod.KeyRebinding.GiveWay();

			// 4. Speech, after settings so the saved speech choices apply.
			Speech.SpeechManager.Initialize();

			// 5. Screens. None is active while the game's loading screen covers everything.
			ScreenManager.Suspended = () => UI.Controls.GameState.Loading;
			Screens.Common.CommonRegistration.RegisterScreens();
			Screens.Settlement.SettlementRegistration.RegisterScreens();
			Screens.Buildings.BuildingsRegistration.RegisterScreens();
			Screens.BuildingsCivic.BuildingsCivicRegistration.RegisterScreens();
			Screens.BuildingsService.BuildingsServiceRegistration.RegisterScreens();
			Screens.Choices.ChoicesRegistration.RegisterScreens();
			Screens.Economy.EconomyRegistration.RegisterScreens();
			Screens.WorldMap.WorldMapRegistration.RegisterScreens();
			Map.Scanner.ScannerRegistration.RegisterScreens();
			Map.Tools.MapToolsRegistration.RegisterScreens();
			Screens.Meta.MetaRegistration.RegisterScreens();
			Screens.Guidance.GuidanceRegistration.RegisterScreens();
			Screens.Mod.ModRegistration.RegisterScreens();
			Events.EventsRegistration.Start();
			// The mod works without it: a game update that moves the method only loses the sound.
			try { Audio.PanelSounds.Install(); } catch (Exception e) { Main.Log.Error("[audio] the game's pause of panel sounds could not be patched: " + e); }
			Main.Log.Log("ScreenManager: " + ScreenManager.Registered.Count + " screens, "
				+ InputManager.Actions.Count + " input actions registered.");

#if DEBUG
			// 6. Dev routes (inert unless the dev server started).
			Dev.DevModuleRoutes.Register();
			Dev.DevGameRoutes.Register();
			// A test hook for the loader's rollback: with this marker in the plugin folder a build
			// that has never started refuses to, as a build with a broken Load would. A generation
			// that has run before still starts, so the rollback to it can be watched.
			if (!_startedBefore && File.Exists(Path.Combine(Main.ModDir, "dev-fail-load")))
				throw new InvalidOperationException("dev-fail-load marker present: failing Load on purpose");
			_startedBefore = true;
#endif
			Main.Log.Log("module loaded");
		}

		public void Tick() {
			if (_bootFocusPending) {
				FocusMode.Set(true);
				if (FocusMode.Active) _bootFocusPending = false; // silent: the first screen name says we're live
			}

			Stage("hitches", Hitches.FrameStart); // first: times the mod's tick, notes a long last frame
			// Each stage is contained: one that throws must not take the others down with it (a bad
			// screen must not silence the keys, and the keys must not stop the screens).
			Stage("localization", Localization.LocalizationManager.Tick); // pick up a game language change
			Stage("focus", FocusMode.Tick);
			Stage("input", InputManager.Tick);
			Stage("guidance", Screens.Guidance.GuidanceRegistration.Tick); // before the screens: a tutorial text is spoken before its screen's focus
			Stage("screens", ScreenManager.Tick);
			Stage("map tools", Map.Tools.MapToolsRegistration.Tick); // adopts a placement the game started
			Stage("typeahead", UI.Navigation.TickTypeahead); // typed letters, after dispatch
			Stage("mod", Screens.Mod.ModRegistration.Tick);
			Stage("events", Events.EventsRegistration.Tick);
			Stage("typed text", TypedText.EndFrame);         // drop characters nothing read this frame
#if DEBUG
			Stage("mute", Speech.SpeechManager.MuteWatch);
			Stage("dev keys", Dev.DevGameRoutes.Tick);       // last: a key queued now is seen by next frame's poll
#endif
			Stage("audio", Audio.Cues.Tick);
			Stage("speech", Speech.SpeechManager.Flush); // last: everything said this frame, as one line
			Stage("hitches end", Hitches.FrameEnd);
		}

		// The last failure of each stage, so a stage that throws every frame is logged once, not 60 times a second.
		private static readonly System.Collections.Generic.Dictionary<string, string> _stageErrors
			= new System.Collections.Generic.Dictionary<string, string>();

		private static void Stage(string what, Action run) {
			try {
#if DEBUG
				if (Dev.AllocMeter.On) {
					if (what == "hitches") Dev.AllocMeter.Frame();
					Dev.AllocMeter.Stage(what, run);
					return;
				}
#endif
				run();
			} catch (Exception e) {
				string message = e.GetType().Name + ": " + e.Message;
				if (_stageErrors.TryGetValue(what, out string last) && last == message) return;
				_stageErrors[what] = message;
				Main.Log?.Error("[tick] " + what + ": " + e);
			}
		}

		/// <summary>Undo everything Load did, each step guarded so one failure cannot skip the rest,
		/// and leave every static empty so Load can run again.</summary>
		public void Dispose() {
			Step("focus", FocusMode.Reset);
#if DEBUG
			Step("dev routes", Dev.DevModuleRoutes.Unregister);
			Step("dev game routes", Dev.DevGameRoutes.Unregister);
			Step("probe", Dev.Probe.Dispose);
#endif
			Step("panel sounds", Audio.PanelSounds.Dispose);
			Step("map tools", Map.Tools.MapToolsRegistration.Dispose);
			Step("events", Events.EventsRegistration.Dispose);
			Step("mod menu", Screens.Mod.ModRegistration.Dispose);
			Step("scanner", Map.Scanner.ScannerRegistration.Dispose);
			Step("footsteps", Map.Footsteps.Footsteps.Dispose);
			Step("cues", Audio.Cues.Dispose); // after the footsteps and the scanner, which play through it
			Step("building layouts", Screens.Buildings.BuildingSections.Reset);
			Step("screens", ScreenManager.Reset);
			Step("navigation", UI.Navigation.Reset);
			Step("input", InputManager.Reset);
			Step("settings", Settings.ModSettings.Reset);
			Step("announcer", CoreSettings.Reset);
			Step("speech", Speech.SpeechManager.Shutdown);
			_stageErrors.Clear();
		}

		private static void Step(string what, Action undo) {
			try { undo(); } catch (Exception e) { Main.Log?.Error("[dispose] " + what + ": " + e); }
		}
	}
}
