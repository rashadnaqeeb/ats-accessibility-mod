using System;
using ATSAccessibility.Screens;
using Eremite.Services;
using HarmonyLib;
using TMPro;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace ATSAccessibility {
	/// <summary>
	/// Keeps the game's own keyboard handling quiet while a mod screen has the keyboard, and
	/// leaves the mouse alone.
	///
	/// The game reads its hotkeys through <c>InputService</c>. Its own input lock is not enough:
	/// Escape (BackableService), the tutorial's Space and Enter, and F11 all pass
	/// <c>ignoreLock</c>, and holding the lock also stops mouse clicks on the world map and the
	/// Shift, Ctrl and Alt click modifiers. So four methods are patched instead, with a Harmony id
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
	/// Blocking is on only while focus mode is active AND a mod screen is focused AND that screen
	/// does not hand the raw keyboard to the game. With no mod screen up (loading, cutscenes) the
	/// game keeps all its keys.
	/// </summary>
	public static class FocusMode {
		private static Harmony _harmony;

		public static bool Active { get; private set; }

		/// <summary>True while the game's keyboard actions are being swallowed.</summary>
		public static bool Blocking {
			get {
				if (!Active) return false;
				var screen = ScreenManager.Current;
				return screen != null && !screen.CapturesRawInput;
			}
		}

		public static void Toggle() => Set(!Active);

		public static void Set(bool on) {
			if (on == Active) return;
			Active = on;
			if (on) Patch(); else Unpatch();
		}

		/// <summary>Per frame, before the mod's input poll and long before the UI module runs.</summary>
		public static void Tick() {
			if (!Blocking) return;
			var eventSystem = EventSystem.current;
			if (eventSystem == null) return;
			var selected = eventSystem.currentSelectedGameObject;
			if (selected == null) return;
			if (selected.GetComponent<TMP_InputField>() != null || selected.GetComponent<InputField>() != null) return;
			eventSystem.SetSelectedGameObject(null);
		}

		/// <summary>For the dev tools: which patches are live, so a silently lost patch can be told
		/// from a working one.</summary>
		public static string Describe() {
			var screen = ScreenManager.Current;
			return "focus mode: " + (Active ? "on" : "off")
				+ "\nblocking game keys: " + (Blocking ? "yes" : "no")
				+ "\npatched: " + (_harmony != null ? "yes (" + _harmony.Id + ")" : "no")
				+ "\nfocused screen: " + (screen != null ? screen.Key : "none") + "\n";
		}

		private static void Patch() {
			if (_harmony != null) return;
			// A fresh id per load: an old generation's unpatch can then never strip a newer one's patches.
			_harmony = new Harmony(Main.Guid + ".focus." + Guid.NewGuid().ToString("N"));
			var type = typeof(InputService);
			var self = typeof(FocusMode);
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.WasTriggered)), prefix: new HarmonyMethod(self, nameof(WasTriggeredPrefix)));
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.IsTriggering)), prefix: new HarmonyMethod(self, nameof(IsTriggeringPrefix)));
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.GetKey)), prefix: new HarmonyMethod(self, nameof(KeyPrefix)));
			_harmony.Patch(AccessTools.Method(type, nameof(InputService.GetKeyDown)), prefix: new HarmonyMethod(self, nameof(KeyPrefix)));
		}

		private static void Unpatch() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}

		private static bool Swallows(InputAction action) {
			if (!Blocking) return false;
			return action == null || !ScreenManager.Current.AllowsGameAction(action.name);
		}

		private static bool WasTriggeredPrefix(InputAction action, ref bool __result) {
			if (!Swallows(action)) return true;
			__result = false;
			return false;
		}

		private static bool IsTriggeringPrefix(InputAction action, ref bool __result) {
			if (!Swallows(action)) return true;
			// Mouse clicks read these to tell a plain click from a Shift, Ctrl or Alt click.
			if (action != null && action.name.StartsWith("InputModifier", StringComparison.Ordinal)) return true;
			__result = false;
			return false;
		}

		private static bool KeyPrefix(ref bool __result) {
			if (!Blocking) return true;
			__result = false;
			return false;
		}
	}
}
