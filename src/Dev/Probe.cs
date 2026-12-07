#if DEBUG
using System;
using System.Text;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.Services;
using HarmonyLib;
using UnityEngine;
using UnityEngine.EventSystems;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Compiled probes for the rig, called from /eval. They answer the questions the first stage
	/// had to settle in the running game, and stay as regression checks for the tester.
	/// </summary>
	public static class Probe {
		private static Harmony _harmony;
		public static int Sounds;

		/// <summary>Item 1: members that are private or protected in the game, reached as ordinary
		/// code through the publicized reference. A runtime that enforced access would throw here.</summary>
		public static string PrivateAccess() {
			var sb = new StringBuilder();
			var input = (InputService)MB.InputService;           // protected static property
			sb.Append("MB.InputService: ").Append(input.GetType().Name).Append('\n');
			sb.Append("InputService.mouseButtons (private field): ").Append(input.mouseButtons.Length).Append('\n');
			sb.Append("InputService.inputLock (private field) locked: ").Append(input.inputLock.IsLocked()).Append('\n');
			sb.Append("MB.Controller (protected static): ").Append(MB.Controller.GetType().Name).Append('\n');
			return sb.ToString();
		}

		/// <summary>Item 3: does the legacy Input class answer, or does it throw because the game
		/// switched it off?</summary>
		public static string LegacyInput() {
			try {
				bool any = UnityEngine.Input.anyKey;
				bool a = UnityEngine.Input.GetKeyDown(KeyCode.A);
				return "UnityEngine.Input answers: anyKey " + any + ", GetKeyDown(A) " + a + ", inputString \"" + UnityEngine.Input.inputString + "\"\n";
			} catch (Exception e) {
				return "UnityEngine.Input throws: " + e.GetType().Name + ": " + e.Message + "\n";
			}
		}

		/// <summary>Count the game's UI sounds, so a click can be shown to have played one.</summary>
		public static string CountSounds() {
			if (_harmony != null) return "already counting\n";
			_harmony = new Harmony("ats.dev.probe." + Guid.NewGuid());
			var post = new HarmonyMethod(typeof(Probe), nameof(OnSound));
			foreach (var m in typeof(Eremite.Sound.SoundsManager).GetMethods())
				if (m.DeclaringType == typeof(Eremite.Sound.SoundsManager) && m.Name.StartsWith("Play"))
					_harmony.Patch(m, postfix: post);
			return "counting SoundsManager.Play* calls\n";
		}

		private static void OnSound() => Sounds++;

		/// <summary>Click the first shown object with this name. button: 0 left, 1 right.</summary>
		public static string Click(string name, int button = 0) {
			foreach (var t in UnityEngine.Object.FindObjectsOfType<Transform>()) {
				if (t.name != name || !t.gameObject.activeInHierarchy) continue;
				int before = Sounds;
				bool sent = Press.Click(t, button == 1 ? PointerEventData.InputButton.Right : PointerEventData.InputButton.Left);
				return "clicked " + name + ": sent " + sent + ", sounds " + (Sounds - before) + "\n";
			}
			return "no shown object named " + name + "\n";
		}

		public static void Dispose() {
			_harmony?.UnpatchSelf();
			_harmony = null;
		}
	}
}
#endif
