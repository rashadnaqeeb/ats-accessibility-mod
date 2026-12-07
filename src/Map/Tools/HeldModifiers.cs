using System;
using Eremite;
using Eremite.Services;
using HarmonyLib;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Lets a key of the mod's that is pressed with Shift call into the game without the game
	/// reading that Shift as its own "more" modifier.
	///
	/// The game's handlers ask its input service, at the moment they run, whether the modifier is
	/// held: removing a building with it held skips the "Are you sure?" popup. The mod's remove key
	/// is Shift+Space, so without this every removal would skip the question. For the length of
	/// one call the service answers that the modifier is not held. One patch, on
	/// <c>InputService.IsTriggering</c>, removed in <see cref="Dispose"/>.
	/// </summary>
	internal static class HeldModifiers {
		private static Harmony _harmony;
		private static bool _patchFailed;
		private static bool _masking;

		/// <summary>Run a call into the game with its "more" modifier reading as not held. False,
		/// and nothing run, when the game could not be patched.</summary>
		public static bool WithoutMore(Action call) {
			if (!Patch()) return false;
			_masking = true;
			try {
				call();
			} finally {
				_masking = false;
			}
			return true;
		}

		private static bool Patch() {
			if (_harmony != null) return true;
			if (_patchFailed) return false;
			var harmony = new Harmony(Main.Guid + ".modifiers." + Guid.NewGuid().ToString("N"));
			try {
				harmony.Patch(AccessTools.Method(typeof(InputService), nameof(InputService.IsTriggering)),
					postfix: new HarmonyMethod(typeof(HeldModifiers), nameof(TriggeringPostfix)));
			} catch (Exception e) {
				_patchFailed = true;
				Main.Log?.Error("[maptools] the game's modifier check could not be patched: " + e);
				try { harmony.UnpatchSelf(); } catch { }
				return false;
			}
			_harmony = harmony;
			return true;
		}

		// Inside the game's own input polls: never throws.
		private static void TriggeringPostfix(UnityEngine.InputSystem.InputAction action, ref bool __result) {
			if (!_masking || !__result) return;
			try {
				if (action == Eremite.MB.InputConfig.InputModifierMore) __result = false;
			} catch { }
		}

		public static void Reset() {
			_masking = false;
			_patchFailed = false;
		}

		public static void Dispose() {
			_masking = false;
			try { _harmony?.UnpatchSelf(); } catch (Exception e) { Main.Log?.Error("[maptools] unpatch: " + e); }
			_harmony = null;
		}
	}
}
