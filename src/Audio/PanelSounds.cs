using System;
using Eremite.Model.Sound;
using Eremite.Sound;
using HarmonyLib;

namespace ATSAccessibility.Audio {
	/// <summary>
	/// Keeps the background sound of an open building (the loop of its panel, and of a geyser's)
	/// playing while the game is paused, which is when a blind player mostly reads a building.
	///
	/// Ten times a second the game's SoundsManager silences every sound marked to stop on pause, and
	/// plays it again once time runs. One patch makes it leave those loops alone. They are then never
	/// silenced, so nothing starts them again when the game goes on: the loop runs through.
	/// </summary>
	internal static class PanelSounds {
		private static Harmony _harmony;

		public static void Install() {
			var harmony = new Harmony(Main.Guid + ".panelsounds." + Guid.NewGuid().ToString("N"));
			harmony.Patch(AccessTools.Method(typeof(SoundsManager), nameof(SoundsManager.ShouldBePaused)),
				postfix: new HarmonyMethod(typeof(PanelSounds), nameof(PausedPostfix)));
			_harmony = harmony;
		}

		public static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}

		// Inside the game's own sound update: never throws.
		private static void PausedPostfix(SoundState sound, ref bool __result) {
			if (!__result) return;
			try {
				if (!sound.is3D && sound.isLooped && (sound.handle != null || IsGeyser(sound.model))) __result = false;
			} catch { }
		}

		// Of the loops with no place on the map only a building panel's has a handle to stop it by. A
		// geyser's panel plays its water's.
		private static bool IsGeyser(SoundModel model) {
			foreach (var water in Eremite.MB.Settings.Waters)
				if (water != null && water.springPaneLoop != null && Array.IndexOf(water.springPaneLoop.sounds, model) >= 0) return true;
			return false;
		}
	}
}
