#if DEBUG
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using ATSAccessibility.UI.Controls;
using Eremite;
using Eremite.View.Menu;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace ATSAccessibility.Dev {
	/// <summary>
	/// Dev routes that drive the game itself rather than the mod's screens.
	///
	///   POST /key        body = keys to press as real Input System events, in order, for example
	///                    <c>DownArrow DownArrow Enter</c> or <c>Ctrl+M</c>. Names are the Input
	///                    System's Key names. Unlike /input, which injects a mod action, this puts
	///                    the key physically down for the whole process: the mod's bindings poll it
	///                    and the game's own hotkeys see it, so it is the route that proves a key
	///                    reaches the mod and does NOT reach the game. Needs no window focus.
	///                    <c>~Tab</c> is down and up within one frame, as a screen reader posts it.
	///   POST /loadsave   from the main menu, press the game's Play button (it continues the saved
	///                    settlement, or opens the world map when there is none). Answers
	///                    "[not ready] ..." until the menu can take the press, so a script can poll.
	///   GET  /game       one-line facts about the game: scene, open popups, pause, language.
	/// </summary>
	public static class DevGameRoutes {
		private static readonly string[] Routes = { "/key", "/loadsave", "/game" };

		private sealed class KeyJob {
			public readonly Queue<KeyboardState> Steps = new Queue<KeyboardState>();
			public readonly Queue<char> Chars = new Queue<char>(); // one per step; '\0' = none
			public readonly Queue<bool> Taps = new Queue<bool>(); // one per step; true = up again in the same frame
			public int Wait;
			public volatile bool Cancelled;
			public readonly ManualResetEventSlim Done = new ManualResetEventSlim(false);
		}

		private static readonly Queue<KeyJob> _keyJobs = new Queue<KeyJob>();
		private static InputSettings.BackgroundBehavior? _savedBackground;

		public static void Register() {
			var server = DevServer.Instance;
			if (!server.Enabled) return;

			// Wine tells Unity the window lost focus whenever the owner's Mac activates it and then
			// leaves. The Input System's default then disables the keyboard device and drops queued
			// events. The rig is driven without focus, so keep devices alive in the background. Only
			// the rig (muted): where the owner plays, the default is what releases the keys that were
			// down when they switched to another window.
			if (Main.SpeechMuted) try {
				_savedBackground = InputSystem.settings.backgroundBehavior;
				InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
			} catch (Exception e) { Main.Log.Warning("[dev] background input: " + e.Message); }

			server.RegisterRoute("/key", (method, body, query) => Key(body));
			server.RegisterRoute("/loadsave", (method, body, query) => server.OnMain(LoadSave));
			server.RegisterRoute("/game", (method, body, query) => server.OnMain(Game));
		}

		public static void Unregister() {
			foreach (var r in Routes) DevServer.Instance.UnregisterRoute(r);
			if (_savedBackground.HasValue) {
				try { InputSystem.settings.backgroundBehavior = _savedBackground.Value; } catch { }
				_savedBackground = null;
			}
			lock (_keyJobs) {
				foreach (var job in _keyJobs) job.Done.Set();
				_keyJobs.Clear();
			}
		}

		/// <summary>Advance queued key presses by one step. Called at the END of the module's tick:
		/// an event queued now is processed by the Input System before next frame's scripts, so the
		/// mod's input poll and the game both see the key as pressed this frame, once.</summary>
		public static void Tick() {
			KeyJob job;
			lock (_keyJobs) {
				if (_keyJobs.Count == 0) return;
				job = _keyJobs.Peek();
			}
			var keyboard = Keyboard.current;
			if (keyboard == null) { Finish(job); return; }
			if (job.Cancelled) {
				InputSystem.QueueStateEvent(keyboard, new KeyboardState()); // nothing stays held down
				Finish(job);
				return;
			}
			if (job.Wait > 0) { job.Wait--; return; }
			if (job.Steps.Count == 0) { Finish(job); return; }
			InputSystem.QueueStateEvent(keyboard, job.Steps.Dequeue());
			// A real keyboard also sends the character a key types; the type-ahead listens for it.
			char typed = job.Chars.Dequeue();
			if (typed != '\0') InputSystem.QueueTextEvent(keyboard, typed);
			if (job.Taps.Dequeue()) InputSystem.QueueStateEvent(keyboard, job.Steps.Count > 0 ? job.Steps.Peek() : new KeyboardState());
			job.Wait = 1; // each state is held for a full frame before the next
		}

		private static void Finish(KeyJob job) {
			lock (_keyJobs) { if (_keyJobs.Count > 0 && _keyJobs.Peek() == job) _keyJobs.Dequeue(); }
			job.Done.Set();
		}

		// HTTP thread.
		private static string Key(string body) {
			var job = new KeyJob();
			var pressed = new StringBuilder();
			foreach (string chord in (body ?? "").Split(new[] { ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)) {
				var keys = new List<Key>();
				bool tap = chord.StartsWith("~", StringComparison.Ordinal);
				foreach (string name in chord.TrimStart('~').Split('+')) {
					Key key;
					switch (name.ToLowerInvariant()) {
						case "ctrl": key = UnityEngine.InputSystem.Key.LeftCtrl; break;
						case "shift": key = UnityEngine.InputSystem.Key.LeftShift; break;
						case "alt": key = UnityEngine.InputSystem.Key.LeftAlt; break;
						default:
							if (!Enum.TryParse(name, true, out key))
								return "[bad request] unknown key \"" + name + "\". Names are UnityEngine.InputSystem.Key values: "
									+ "Enter, Escape, Space, Tab, Backspace, UpArrow, DownArrow, LeftArrow, RightArrow, Home, End, F1..F12, "
									+ "A..Z, Digit0..Digit9, Minus, Equals, NumpadPlus, NumpadMinus, NumpadEnter; modifiers Ctrl+ Shift+ Alt+\n";
							break;
					}
					keys.Add(key);
				}
				// Modifiers go down a frame before the key, as a hand would press them.
				if (keys.Count > 1) { job.Steps.Enqueue(new KeyboardState(keys.GetRange(0, keys.Count - 1).ToArray())); job.Chars.Enqueue('\0'); job.Taps.Enqueue(false); }
				job.Steps.Enqueue(new KeyboardState(keys.ToArray()));
				job.Chars.Enqueue(CharOf(keys));
				job.Taps.Enqueue(tap);
				job.Steps.Enqueue(new KeyboardState());
				job.Chars.Enqueue('\0');
				job.Taps.Enqueue(false);
				pressed.Append(chord).Append(' ');
			}
			if (job.Steps.Count == 0) return "[empty] POST key names as the body, for example: DownArrow Enter\n";

			long cursor = DevServer.Instance.SpeechCursor;
			lock (_keyJobs) _keyJobs.Enqueue(job);
			if (!job.Done.Wait(30000)) {
				// Drop what is left, so the rest of the keys are not pressed later, out of the blue.
				job.Cancelled = true; // the tick releases the keys and drops the job
				return "[timeout] the keys were not all pressed within 30s; the rest were cancelled\n";
			}
			job.Done.Dispose();
			return "pressed: " + pressed.ToString().TrimEnd() + "\n" + DevServer.Instance.SpokenSince(cursor, 200);
		}

		// The character a chord types: letters, digits and space, with Shift for capitals. Chords with
		// Ctrl or Alt type nothing.
		private static char CharOf(List<Key> keys) {
			bool shift = false;
			Key main = UnityEngine.InputSystem.Key.None;
			foreach (var k in keys) {
				if (k == UnityEngine.InputSystem.Key.LeftShift) shift = true;
				else if (k == UnityEngine.InputSystem.Key.LeftCtrl || k == UnityEngine.InputSystem.Key.LeftAlt) return '\0';
				else main = k;
			}
			if (main >= UnityEngine.InputSystem.Key.A && main <= UnityEngine.InputSystem.Key.Z) {
				char c = (char)('a' + (main - UnityEngine.InputSystem.Key.A));
				return shift ? char.ToUpperInvariant(c) : c;
			}
			if (main >= UnityEngine.InputSystem.Key.Digit1 && main <= UnityEngine.InputSystem.Key.Digit9) return (char)('1' + (main - UnityEngine.InputSystem.Key.Digit1));
			if (main == UnityEngine.InputSystem.Key.Digit0) return '0';
			if (main == UnityEngine.InputSystem.Key.Space) return ' ';
			return '\0';
		}

		private static string LoadSave() {
			if (SceneManager.GetActiveScene().name != "Menu") return "[not ready] not at the main menu (scene " + SceneManager.GetActiveScene().name + ")\n";
			if (MB.PopupsService.AnyPopupActive()) return "[not ready] a popup is open over the main menu\n";
			var play = UnityEngine.Object.FindObjectOfType<LoadGameButton>();
			if (play == null || !Press.CanPress(play.button)) return "[not ready] the Play button is not there yet\n";
			bool savedGame = play.HasActiveState();
			Press.Left(play.button);
			return "pressed Play: " + (savedGame ? "loading the saved settlement" : "no settlement in progress, opening the world map") + "\n";
		}

		private static string Game() {
			var sb = new StringBuilder();
			sb.Append("scene: ").Append(SceneManager.GetActiveScene().name).Append('\n');
			try {
				var popups = ((Eremite.Services.PopupsService)MB.PopupsService).activePopups;
				sb.Append("popups:");
				if (popups.Count == 0) sb.Append(" none");
				foreach (var p in popups) sb.Append(' ').Append(p.GetType().Name);
				sb.Append('\n');
				sb.Append("language: ").Append(MB.TextsService.CurrentLocaCode).Append('\n');
				sb.Append("game input locked: ").Append(MB.InputService.IsLocked() ? "yes" : "no").Append('\n');
			} catch (Exception e) { sb.Append("services: not ready (").Append(e.GetType().Name).Append(")\n"); }
			sb.Append("time scale: ").Append(UnityEngine.Time.timeScale).Append('\n');
			return sb.ToString();
		}
	}
}
#endif
