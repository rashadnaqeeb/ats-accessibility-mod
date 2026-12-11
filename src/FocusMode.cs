using System;
using ATSAccessibility.Screens;
using Eremite.Buildings.UI;
using Eremite.MapObjects.UI;
using Eremite.Services;
using Eremite.WorldMap.UI;
using HarmonyLib;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ATSAccessibility {
	/// <summary>
	/// Keeps the game's own keyboard handling quiet while a mod screen has the keyboard, and
	/// leaves the mouse alone.
	///
	/// The game reads its hotkeys through <c>InputService</c>. Its own input lock is not enough:
	/// Escape (BackableService), the tutorial's Space and Enter, and F11 all pass
	/// <c>ignoreLock</c>, and holding the lock also stops mouse clicks on the world map and the
	/// Shift, Ctrl and Alt click modifiers. So these methods are patched instead, with a Harmony id
	/// per module generation, removed again in <see cref="Set"/>(false):
	///
	/// - <c>WasTriggered</c>: false for every action the focused screen does not let through.
	/// - <c>IsTriggering</c>: the same, except the three modifier actions, which mouse clicks read.
	/// - <c>GetKey</c>, <c>GetKeyDown</c>: false (Tab between text fields, debug chords).
	///
	/// The UI module is a second path the patches cannot see: it sends Enter to whatever uGUI
	/// control is selected, and a mouse click (or the mod's own synthetic click) selects a button.
	/// While blocking, <see cref="Tick"/> clears that selection every frame, unless it is a text
	/// field the player is typing in.
	///
	/// The game's highlight overlays (Tab for rainpunk, Z for blight, Ctrl for recipes, B for
	/// resources, Alt for species and for seals) are driven by Input System callbacks, not by
	/// InputService polls, so the handlers that switch each one ON are patched too. The handlers
	/// that switch them off are left alone, so releasing a key can always clear an overlay. These
	/// patches are best effort: one that fails is logged and the rest of focus mode still works.
	///
	/// Blocking is on only while focus mode is active AND a mod screen is focused AND that screen
	/// does not hand the raw keyboard to the game. With no mod screen up (loading, cutscenes) the
	/// game keeps all its keys.
	/// </summary>
	public static class FocusMode {
		private static Harmony _harmony;
		private static bool _patchFailed;

		public static bool Active { get; private set; }

		/// <summary>True while the game's keyboard actions are being swallowed.</summary>
		public static bool Blocking {
			get {
				// From this frame's tick on, the answer is the one the tick saw. A key the mod acts on
				// can close the screen that was blocking (Escape closing a popup with no mod screen
				// under it); the game, polling later in the same frame, must still not see that key,
				// or one press would close the popup and then do the game's own Escape as well.
				return BlockingScreen != null;
			}
		}

		private static int _latchFrame = -1;
		private static Screen _latched;

		// The screen that blocks the game's keys: the one this frame's tick saw, even after it has
		// left the stack, so that it can still be asked which game actions it lets through.
		private static Screen BlockingScreen => _latchFrame == UnityEngine.Time.frameCount ? _latched : BlockingScreenNow;

		private static Screen BlockingScreenNow {
			get {
				if (!Active) return null;
				var screen = ScreenManager.Current;
				return screen != null && !screen.CapturesRawInput ? screen : null;
			}
		}

		/// <summary>Turn focus mode off and forget that patching ever failed, so the next Set(true)
		/// tries again (module unload; a rollback reloads this same assembly).</summary>
		public static void Reset() {
			Set(false);
			_patchFailed = false;
			_swallowFailed = false;
			_modifierFailed = false;
		}

		public static void Set(bool on) {
			if (on == Active) return;
			_latchFrame = -1;
			_latched = null;
			if (!on) { Active = false; Unpatch(); return; }
			if (_patchFailed) return; // logged once; a restart or reload is the retry
			try {
				Patch();
				Active = true;
			} catch (Exception e) {
				// Half-patched is worse than off: some game keys blocked, others not.
				_patchFailed = true;
				Unpatch();
				Main.Log?.Error("[focus] patching the game's input failed; game hotkeys are not blocked: " + e);
				// Without focus mode only the keys that work everywhere are live: the player must know why.
				Tts.Speak(Loc.T("common.keys.unsupported"));
			}
		}

		/// <summary>Per frame, before the mod's input poll and long before the UI module runs.</summary>
		public static void Tick() {
			_latched = BlockingScreenNow;
			_latchFrame = UnityEngine.Time.frameCount;
			if (_latched == null) return;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return;
			if (eventSystem.currentSelectedGameObject == null) return;
			if (UI.Controls.GameState.TypingInField) return;
			eventSystem.SetSelectedGameObject(null);
		}

		private static void Patch() {
			if (_harmony != null) return;
			// A fresh id per load: an earlier generation's unpatch can then never strip a newer one's patches.
			_harmony = new Harmony(Main.Guid + ".focus." + Guid.NewGuid().ToString("N"));
			var type = typeof(InputService);
			var self = typeof(FocusMode);
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.WasTriggered)), prefix: new HarmonyMethod(self, nameof(WasTriggeredPrefix)));
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.IsTriggering)), prefix: new HarmonyMethod(self, nameof(IsTriggeringPrefix)));
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.GetKey)), prefix: new HarmonyMethod(self, nameof(KeyPrefix)));
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.GetKeyDown)), prefix: new HarmonyMethod(self, nameof(KeyPrefix)));
			// The game's key in a tooltip ("Orders [O]"): not while the mod has that key.
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.GetOptionalControlDisplayString)), prefix: new HarmonyMethod(self, nameof(KeyHintPrefix)));

			var overlay = new HarmonyMethod(self, nameof(OverlayStartPrefix));
			PatchOverlay(typeof(RainpunkOverlaysManager), nameof(RainpunkOverlaysManager.OnHighlightStarted), overlay);
			PatchOverlay(typeof(BlightOverlaysManager), nameof(BlightOverlaysManager.OnHighlightStarted), overlay);
			PatchOverlay(typeof(RecipesOverlaysManager), nameof(RecipesOverlaysManager.OnHighlightStarted), overlay);
			PatchOverlay(typeof(SpringsIndicatorController), nameof(SpringsIndicatorController.HighlightAll), overlay);
			PatchOverlay(typeof(OreIndicatorsController), nameof(OreIndicatorsController.HighlightAll), overlay);
			PatchOverlay(typeof(DepositsIndicatorsController), nameof(DepositsIndicatorsController.HighlightAllInput), overlay);
			PatchOverlay(typeof(LakesIndicatorsController), nameof(LakesIndicatorsController.HighlightAllInput), overlay);
			PatchOverlay(typeof(WorldSealIndicatorsController), nameof(WorldSealIndicatorsController.HighlightAllInput), overlay);
			PatchOverlay(typeof(ModeService), nameof(ModeService.OnHighlightStarted), overlay);
		}

		private static void PatchOverlay(Type type, string method, HarmonyMethod prefix) {
			try {
				_harmony.Patch(AccessTools.Method(type, method), prefix: prefix);
			} catch (Exception e) {
				Main.Log?.Warning("[focus] overlay handler " + type.Name + "." + method + " not patched: " + e.Message);
			}
		}

		private static bool OverlayStartPrefix(InputAction.CallbackContext context) => !Swallows(context.action);

		private static void Unpatch() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}

		// Runs inside the game's own input polls, many of them reactive loops that one exception
		// ends for good: it must never throw. On any failure the game keeps the key.
		private static bool Swallows(InputAction action) {
			try {
				var screen = BlockingScreen;
				if (screen == null) return false;
				return action == null || !screen.AllowsGameAction(action);
			} catch (Exception e) {
				if (!_swallowFailed) {
					_swallowFailed = true;
					Main.Log?.Error("[focus] deciding whether the game gets a key threw; the game keeps it: " + e);
				}
				return false;
			}
		}

		private static bool _swallowFailed;

		private static bool KeyHintPrefix(InputAction action, ref string __result) {
			if (!Swallows(action)) return true;
			__result = null;
			return false;
		}

		private static bool WasTriggeredPrefix(InputAction action, ref bool __result) {
			if (!Swallows(action)) return true;
			__result = false;
			return false;
		}

		private static bool IsTriggeringPrefix(InputAction action, ref bool __result) {
			// A click the mod sends with a modifier: the game's handler asks for the modifiers during
			// it, and is answered from that click alone. A key the player really holds (Shift held
			// for the mod's own large step) must not be seen, or a handler testing Shift first would
			// take the wrong path.
			if (action != null && UI.Controls.Press.SendingModified && IsModifier(action)) {
				__result = UI.Controls.Press.Simulates(action);
				return false;
			}
			if (!Swallows(action)) return true;
			// Mouse clicks read these to tell a plain click from a Shift, Ctrl or Alt click.
			if (action != null && IsModifier(action)) return true;
			__result = false;
			return false;
		}

		// Inside the game's input polls, so it must not throw: before the game's config exists,
		// nothing is a modifier.
		private static bool IsModifier(InputAction action) {
			try {
				return UI.Controls.Press.IsModifier(action);
			} catch (Exception e) {
				if (!_modifierFailed) {
					_modifierFailed = true;
					Main.Log?.Error("[focus] reading the game's click modifiers threw: " + e);
				}
				return false;
			}
		}

		private static bool _modifierFailed;

		private static bool KeyPrefix(ref bool __result) {
			if (!Swallows(null)) return true;
			__result = false;
			return false;
		}
	}
}
