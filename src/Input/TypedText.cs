using System;
using System.Text;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Input {
	/// <summary>
	/// The characters typed this frame: the one typed-text source the type-ahead search reads. Real
	/// typing arrives through the Input System's <c>Keyboard.onTextInput</c> (the legacy
	/// <c>Input.inputString</c> throws in this game); the dev server's injected text lands in the same
	/// buffer, so both drive the same code path.
	///
	/// The subscription follows <c>Keyboard.current</c>: <see cref="Tick"/> moves it when the device
	/// changes, and <see cref="Shutdown"/> removes it on module Dispose so a reload never leaves two
	/// handlers on the keyboard.
	/// </summary>
	public static class TypedText {
		private static readonly StringBuilder _pending = new StringBuilder();
		private static Keyboard _subscribed;
		private static readonly Action<char> Handler = OnTextInput;

		/// <summary>Keep the subscription on the live keyboard. Called once per frame before dispatch.</summary>
		public static void Tick() {
			var kb = Keyboard.current;
			DropRepeats(kb);
			if (ReferenceEquals(kb, _subscribed)) return;
			Unsubscribe();
			if (kb == null) return;
			kb.onTextInput += Handler;
			_subscribed = kb;
		}

		// A character that has fired a binding and whose key may still be down.
		private static char _spent;

		/// <summary>Whether this character was typed this frame; takes it out of the buffer. Held down,
		/// a key types its character again and again: those repeats are dropped until it is released.</summary>
		public static bool Consume(char c) {
			if (!Remove(c)) return false;
			_spent = c;
			return true;
		}

		/// <summary>Whether this character was typed this frame and is still in the buffer.</summary>
		public static bool Contains(char c) {
			for (int i = 0; i < _pending.Length; i++)
				if (_pending[i] == c) return true;
			return false;
		}

		// A key that types has fired a binding and may still be down: whatever it types is dropped.
		private static bool _spentKey;

		/// <summary>The letter of the key being handled is the key's own, not typing: drop it, and what
		/// the key types while it stays down. For a map key that moves the focus into a menu, where its
		/// own letter would otherwise start a search.</summary>
		public static void SpendKey() {
			_pending.Length = 0;
			_spentKey = true;
		}

		private static bool Remove(char c) {
			if (!Contains(c)) return false;
			_pending.Replace(c.ToString(), "");
			return true;
		}

		private static void DropRepeats(Keyboard kb) {
			if (_spentKey) {
				// The frame the key comes up is dropped too: a last repeat can arrive with it.
				_pending.Length = 0;
				_spentKey = TypingKeyDown(kb);
			}
			if (_spent == '\0') return;
			if (TypingKeyDown(kb)) Remove(_spent);
			else _spent = '\0';
		}

		private static bool TypingKeyDown(Keyboard kb) {
			if (kb == null) return false;
			foreach (var key in kb.allKeys)
				if (key.isPressed && (key.keyCode < Key.LeftShift || key.keyCode > Key.RightMeta)) return true;
			return false;
		}

#if DEBUG
		/// <summary>Add characters as if typed (dev server injection).</summary>
		public static void Inject(string chars) {
			if (!string.IsNullOrEmpty(chars)) _pending.Append(chars);
		}
#endif

		/// <summary>This frame's characters, emptying the buffer. Empty string when nothing was typed.</summary>
		public static string Take() {
			if (_pending.Length == 0) return string.Empty;
			string s = _pending.ToString();
			_pending.Length = 0;
			return s;
		}

		/// <summary>Drop anything not read this frame, so a keystroke typed while no reader wanted it
		/// cannot surface later.</summary>
		public static void EndFrame() => _pending.Length = 0;

		/// <summary>Remove the keyboard subscription and empty the buffer.</summary>
		public static void Shutdown() {
			Unsubscribe();
			_pending.Length = 0;
			_spent = '\0';
			_spentKey = false;
		}

		private static void Unsubscribe() {
			if (_subscribed != null) {
				// The keyboard may already be gone (unplugged, or the game shutting down).
				try { _subscribed.onTextInput -= Handler; } catch { }
			}
			_subscribed = null;
		}

		private static void OnTextInput(char c) => _pending.Append(c);
	}
}
