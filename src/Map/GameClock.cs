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
			else Speak(Loc.T(was ? "map.time.cannot_unpause" : "map.time.cannot_pause"));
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
