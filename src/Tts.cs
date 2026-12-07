namespace ATSAccessibility {
	/// <summary>
	/// The call-site facade over the speech layer. Placeholder until the speech port lands: it
	/// only records the line for the dev server.
	/// </summary>
	public static class Tts {
		public static void Speak(string text, bool interrupt = false) {
			if (string.IsNullOrEmpty(text)) return;
#if DEBUG
			Dev.DevServer.Instance.TapSpeech(text);
#endif
		}

		public static void Stop() { }
	}
}
