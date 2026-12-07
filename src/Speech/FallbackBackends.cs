using System;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// A plain way to speak used when Loadstar is not the active backend: no voice tree, no queues.
	/// Plain Prism, SAPI and the clipboard are each one, so each can stand in alone.
	/// </summary>
	internal interface IFallbackBackend {
		/// <summary>What speaks, for announcements ("NVDA", "SAPI 5").</summary>
		string Name { get; }

		/// <summary>Whether the rate and volume passed to <see cref="Output"/> do anything.</summary>
		bool TakesVoiceSettings { get; }

		/// <summary>Start. On failure everything is released and <paramref name="reason"/> says why.</summary>
		bool Open(out string reason);

		/// <summary>Speak. <paramref name="rate"/> and <paramref name="volume"/> are 0 to 100. Null
		/// when the line was accepted, else why not.</summary>
		string Output(string text, bool interrupt, bool braille, int rate, int volume);

		void Stop();

		/// <summary>Release everything. Safe to call twice and after a failed <see cref="Open"/>.</summary>
		void Close();
	}

	/// <summary>
	/// Windows SAPI 5 driven directly over COM, with the system's default voice. It needs neither
	/// loadstar.dll nor prism.dll, so it still speaks when both fail to load. Ported from
	/// brante-access's SapiHandler.
	/// </summary>
	internal sealed class SapiBackend: IFallbackBackend {
		// SpeechVoiceSpeakFlags
		private const int Async = 1;
		private const int PurgeBeforeSpeak = 2;

		private ComDispatch _voice;
		private bool _settingsFailed; // logged once

		public string Name => SpeechVoices.CategoryLabel(SpeechVoices.Sapi5Key, "SAPI 5");
		public bool TakesVoiceSettings => true;

		public bool Open(out string reason) {
			reason = null;
			try {
				_voice = ComDispatch.Create("SAPI.SpVoice");
				if (_voice == null) {
					reason = "the SAPI.SpVoice object could not be created";
					return false;
				}
				// With no voice installed (a bare Wine prefix) the object exists and says nothing.
				using (var voices = _voice.Call("GetVoices") as ComDispatch)
					if (voices != null && voices.Get("Count") is int count && count > 0) return true;
				reason = "SAPI has no voices";
			} catch (Exception e) {
				reason = "SAPI failed: " + e.Message;
			}
			Close();
			return false;
		}

		public string Output(string text, bool interrupt, bool braille, int rate, int volume) {
			if (_voice == null) return "SAPI is not open";
			// A voice that refuses a setting must still speak.
			try {
				_voice.Set("Rate", ToSapiRate(rate));
				_voice.Set("Volume", volume);
			} catch (Exception e) {
				if (!_settingsFailed) Main.Log?.Warning("[speech] SAPI refused a voice setting: " + e.Message);
				_settingsFailed = true;
			}
			_voice.Call("Speak", text, interrupt ? Async | PurgeBeforeSpeak : Async);
			return null;
		}

		// The setting is 0 to 100 with 50 the voice's own speed; SAPI counts -10 to 10.
		private static int ToSapiRate(int rate) => (int)Math.Round((rate - 50) / 5.0);

		// SAPI's "stop": an empty line that purges what is queued.
		public void Stop() => _voice?.Call("Speak", "", Async | PurgeBeforeSpeak);

		public void Close() {
			_voice?.Dispose();
			_voice = null;
		}
	}

	/// <summary>The last resort: every line is copied to the clipboard, for a tool that reads the
	/// clipboard aloud. It cannot fail to open.</summary>
	internal sealed class ClipboardBackend: IFallbackBackend {
		public string Name => SpeechVoices.CategoryLabel(SpeechVoices.ClipboardKey, "Clipboard");
		public bool TakesVoiceSettings => false;

		public bool Open(out string reason) {
			reason = null;
			return true;
		}

		public string Output(string text, bool interrupt, bool braille, int rate, int volume) {
			UnityEngine.GUIUtility.systemCopyBuffer = text;
			return null;
		}

		public void Stop() { }
		public void Close() { }
	}
}
