using System;
using ATSAccessibility.Buffers;
using ATSAccessibility.Input;
using ATSAccessibility.Map;
using ATSAccessibility.Map.Scanner;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The events area's entry points, called from <see cref="ModuleMain"/>: the review keys, the
	/// events and their switches, the history buffer, the per-frame tick, and the undoing of all
	/// of it.
	/// </summary>
	internal static class EventsRegistration {
		public static void RegisterInput() {
			// The review buffers. Everywhere, so the history can be read under a popup too; the
			// handlers do nothing while the mod's keys are off.
			Review("buffer.prev", "events.bind.buffer", BufferControls.PrevBuffer).Fixed().AddBinding(Key.LeftArrow, alt: true);
			Review("buffer.next", "events.bind.buffer", BufferControls.NextBuffer).Fixed().AddBinding(Key.RightArrow, alt: true);
			Review("buffer.line.prev", "events.bind.line", BufferControls.PrevItem).Fixed().AddBinding(Key.UpArrow, alt: true).Repeating();
			Review("buffer.line.next", "events.bind.line", BufferControls.NextItem).Fixed().AddBinding(Key.DownArrow, alt: true).Repeating();

			// A map key: it moves the map cursor, so it is live while the map has the keyboard.
			SettlementMap.Keys.Register("settlement.events.jump", "events.bind.jump", JumpToEvent)
				.AddBinding(Key.Home, shift: true);
		}

		private static Input.InputAction Review(string key, string labelKey, Action handler)
			=> InputManager.Register(key, labelKey, InputCategory.Global, () => {
				_reviewFrame = Time.frameCount;
				if (FocusMode.Active) handler();
			});

		// The frame a review key last ran.
		private static int _reviewFrame = -1;

		// Any other key of the player's, the mod's or the game's, ends their stepping through the
		// history. A modifier alone does not: it is part of the next step, or silences the speech.
		// Nor does the jump to an event, so events can be visited one after another.
		private static void EndStepping() {
			var history = GameEvents.History;
			if (history == null || !history.Stepping || _reviewFrame == Time.frameCount || Keyboard.current == null) return;
			foreach (var key in Keyboard.current.allKeys)
				if (key != null && !IsModifier(key.keyCode) && KeyTaps.Pressed(Keyboard.current, key.keyCode)) {
					history.EndStepping();
					return;
				}
		}

		private static bool IsModifier(Key key) {
			switch (key) {
				case Key.LeftShift: case Key.RightShift: case Key.LeftCtrl: case Key.RightCtrl:
				case Key.LeftAlt: case Key.RightAlt: case Key.LeftMeta: case Key.RightMeta:
				case Key.CapsLock: case Key.Insert: // the screen readers' own modifiers
					return true;
				default:
					return false;
			}
		}

		/// <summary>Every event and its switch. Before the saved settings load.</summary>
		public static void RegisterSettings() {
			SettlementEvents.Register();
			GameFeeds.Register();
			WorldEvents.Register();
		}

		/// <summary>After the saved settings have loaded: the dispatcher and the history buffer.</summary>
		public static void Start() {
			GameEvents.Start();
			BufferManager.Instance.Add(GameEvents.History);
			BufferManager.Instance.EnableBuffer(EventHistoryBuffer.BufferKey, true);
		}

		public static void Tick() {
			EndStepping();
			GameEvents.Tick();
		}

		public static void Dispose() {
			GameEvents.Dispose();
			GameFeeds.Reset();
		}

		// Move the map cursor to where the history line under the buffer cursor happened. Through
		// the scanner's jump, so its Backspace brings the cursor back.
		private static void JumpToEvent() {
			_reviewFrame = Time.frameCount; // part of stepping: the next step goes on from this line
			var history = GameEvents.History;
			if (history == null) return;
			if (history.IsEmpty) {
				Tts.Speak(Loc.T("common.buffers.empty", new { buffer = history.Label }), interrupt: true);
				return;
			}
			var place = history.JumpPlace;
			if (place == null) {
				Tts.Speak(Loc.T("events.history.no_place"), interrupt: true);
				return;
			}
			Scanners.Settlement.JumpCursor(SettlementScan.Pos(new Vector2Int(place.Value.X, place.Value.Y)));
		}
	}
}
