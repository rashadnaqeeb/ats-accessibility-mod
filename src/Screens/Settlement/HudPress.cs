using System;
using System.Collections;
using ATSAccessibility.UI.Controls;
using UnityEngine;

namespace ATSAccessibility.Screens.Settlement {
	/// <summary>
	/// A click on a HUD control that the game is only now bringing up. Some HUD controls exist
	/// only inside a part the player first has to open with another click (a species' panel, the
	/// goods of a category), and a control the game has just created or switched on takes its
	/// click listeners in its own Start, a frame later. So the second click waits until the
	/// control is shown and a frame has passed.
	///
	/// The wait runs as a coroutine on the game's own HUD object, so it ends with that object. It
	/// lasts half a second at most, so a module reload has nothing to undo.
	/// </summary>
	internal static class HudPress {
		// How long to wait for the control before giving up: the game refused to open the part
		// (the tutorial locks some), and the first click has already said so with its sound.
		private const int MaxFrames = 30;

		/// <summary>Click <paramref name="control"/> once the game shows it, at the earliest next
		/// frame. <paramref name="host"/> is the live HUD view the click belongs to.</summary>
		public static void WhenShown(MonoBehaviour host, Func<Component> control) {
			if (host != null && host.isActiveAndEnabled) host.StartCoroutine(Wait(control));
		}

		private static IEnumerator Wait(Func<Component> control) {
			for (int frame = 0; frame < MaxFrames; frame++) {
				yield return null;
				Component found = control();
				if (found == null || !GraphBuilderControls.Shown(found)) continue;
				// Shown, and still refused (a cooldown that began meanwhile): say so.
				if (!Press.Left(found)) ControlNodes.Refuse();
				yield break;
			}
		}
	}
}
