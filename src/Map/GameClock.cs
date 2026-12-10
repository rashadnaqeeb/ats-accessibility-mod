using Eremite;
using Eremite.Services;
using UnityEngine;

namespace ATSAccessibility.Map {
	/// <summary>
	/// Pause and game speed from the keyboard. The game's own hotkeys are blocked while the mod has
	/// the keyboard, so these do what those keys do, by the same calls the game's key handler makes
	/// (<c>TimeScaleService.SelfUpdate</c>), and then say what the game's clock now reads. The game
	/// can refuse (a tutorial step, an effect that forbids pausing): it plays its own failed sound,
	/// and the refusal is spoken.
	/// </summary>
	public static class GameClock {
		/// <summary>Space: pause, or resume at the speed before the pause.</summary>
		public static void TogglePause() {
			if (!SettlementMap.Loaded) return;
			var time = (TimeScaleService)GameMB.TimeScaleService;
			bool was = time.IsPaused();
			time.SwitchPause();
			bool now = time.IsPaused();
			if (now != was) Speak(Loc.T(now ? "map.time.paused" : "map.time.unpaused"));
			else Speak(was ? Loc.T("map.time.cannot_unpause") : PauseBlock(time) ?? Loc.T("map.time.cannot_pause"));
		}

		// An effect that forbids pausing, by its name, when that is what refused the pause: the
		// game asks it only after the locks a window holds on time (TimeScaleService.Change).
		private static string PauseBlock(TimeScaleService time) {
			if (time.timeLock.IsLocked() || time.IsLocked() || !time.IsPauseBlocked()) return null;
			return Loc.T("common.press.blocked", new { effects = GameMB.EffectsService.GetEffectsDisplayList(GameMB.StateService.Effects.pauseBlockOwners) });
		}

		/// <summary>1 to 4: the game's four speeds (1x, 1.5x, 2x, 3x).</summary>
		public static void SetSpeed(int step) {
			if (!SettlementMap.Loaded || step < 1 || step >= TimeScaleService.Speeds.Length) return;
			var time = GameMB.TimeScaleService;
			float wanted = TimeScaleService.Speeds[step];
			time.Change(wanted, userBased: true);
			if (Mathf.Approximately(time.Scale.Value, wanted)) Speak(SpeedName(step));
			else Speak(Loc.T("map.time.cannot_change"));
		}

		/// <summary>"Paused", or the speed time runs at, as 1 to 4 name it; null at any other speed.</summary>
		public static string Current() {
			var time = GameMB.TimeScaleService;
			if (time.IsPaused()) return Loc.T("map.time.paused");
			for (int step = 1; step < TimeScaleService.Speeds.Length; step++)
				if (Mathf.Approximately(time.Scale.Value, TimeScaleService.Speeds[step])) return SpeedName(step);
			return null;
		}

		private static string SpeedName(int step) {
			switch (step) {
				case 1: return Loc.T("map.time.speed1");
				case 2: return Loc.T("map.time.speed2");
				case 3: return Loc.T("map.time.speed3");
				default: return Loc.T("map.time.speed4");
			}
		}

		private static void Speak(string text) => Tts.Speak(text, interrupt: true);
	}
}
