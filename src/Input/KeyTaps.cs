using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace ATSAccessibility.Input {
	/// <summary>
	/// The keys that went down this frame, taken from the Input System's events and not from the state
	/// they leave behind. A key pressed and released between two frames leaves no trace in that state
	/// (<c>wasPressedThisFrame</c> compares one frame's end with the last), so polling alone loses it.
	/// Two things send such taps: a screen reader that takes a key and posts it on to the game (Macaw
	/// with Tab), and a quick press at a low frame rate.
	///
	/// A tap counts only when it is the one key of its frame and the frame was not a freeze. Keys
	/// pressed during a freeze arrive together: they would run out of order, or press a button a second
	/// time that is already opening something. Those stay lost, and polling alone decides.
	/// </summary>
	public static class KeyTaps {
		private struct Tap {
			public Key Key;
			public bool Ctrl, Shift, Alt; // as they were when the key went down
		}

		private static readonly List<Tap> _taps = new List<Tap>();
		private static int _frame = -1; // the frame _taps belongs to
		private static bool _listening;

		// The longest frame, in seconds, whose taps count.
		private const float MaxFrame = 0.25f;
		private static readonly Action<InputEventPtr, InputDevice> Handler = OnEvent;

		public static void Listen() {
			if (_listening) return;
			InputSystem.onEvent += Handler;
			_listening = true;
		}

		public static void Shutdown() {
			if (_listening) InputSystem.onEvent -= Handler;
			_listening = false;
			_taps.Clear();
			_frame = -1;
		}

		/// <summary>Whether the key went down this frame, with any modifiers.</summary>
		public static bool Pressed(Keyboard kb, Key key) => kb[key].wasPressedThisFrame || Find(key, out _);

		/// <summary>Whether the key went down this frame with exactly these modifiers.</summary>
		public static bool Pressed(Keyboard kb, Key key, bool ctrl, bool shift, bool alt) {
			Modifiers(kb, key, out bool c, out bool s, out bool a);
			return Pressed(kb, key) && c == ctrl && s == shift && a == alt;
		}

		/// <summary>The modifiers that belong to a key's press this frame: those down now, or for a
		/// key polling did not see, those down when it was tapped.</summary>
		public static void Modifiers(Keyboard kb, Key key, out bool ctrl, out bool shift, out bool alt) {
			if (!kb[key].wasPressedThisFrame && Find(key, out Tap tap)) {
				ctrl = tap.Ctrl;
				shift = tap.Shift;
				alt = tap.Alt;
				return;
			}
			ctrl = kb.ctrlKey.isPressed;
			shift = kb.shiftKey.isPressed;
			alt = kb.altKey.isPressed;
		}

		private static bool Find(Key key, out Tap found) {
			found = default;
			if (_frame != Time.frameCount || _taps.Count == 0 || Time.unscaledDeltaTime > MaxFrame) return false;
			for (int i = 0; i < _taps.Count; i++)
				if (_taps[i].Key != key) return false;
			found = _taps[0];
			return true;
		}

		// Called before the event changes the keyboard's state, so isPressed is still the state before it.
		private static void OnEvent(InputEventPtr e, InputDevice device) {
			if (!(device is Keyboard kb) || !ReferenceEquals(kb, Keyboard.current)) return;
			if (!e.IsA<StateEvent>() && !e.IsA<DeltaStateEvent>()) return;
			if (_frame != Time.frameCount) {
				_taps.Clear();
				_frame = Time.frameCount;
			}
			var keys = kb.allKeys;
			for (int i = 0; i < keys.Count; i++) {
				var control = keys[i];
				if (control == null || IsModifier(control.keyCode) || control.isPressed || !DownIn(e, control)) continue;
				_taps.Add(new Tap {
					Key = control.keyCode,
					Ctrl = DownIn(e, kb.leftCtrlKey) || DownIn(e, kb.rightCtrlKey),
					Shift = DownIn(e, kb.leftShiftKey) || DownIn(e, kb.rightShiftKey),
					Alt = DownIn(e, kb.leftAltKey) || DownIn(e, kb.rightAltKey),
				});
			}
		}

		private static bool IsModifier(Key key) => key >= Key.LeftShift && key <= Key.RightMeta;

		// A delta event may not cover the key: its state is then what it was.
		private static bool DownIn(InputEventPtr e, UnityEngine.InputSystem.Controls.KeyControl key)
			=> key.ReadValueFromEvent(e, out float value) ? value > 0.5f : key.isPressed;
	}
}
