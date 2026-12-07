using ATSAccessibility.Settings;
using Loadstar;
using Loadstar.Speech;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// How the mod speaks: a voice pick (<see cref="SpeechVoices"/>) plus the voice settings (rate,
	/// pitch, volume), held in the Speech settings and turned into a Loadstar
	/// <see cref="Loadstar.Speech.Profile"/> on every call. Under a fallback backend the pick is
	/// Automatic, SAPI or the clipboard, and only SAPI takes the rate and volume.
	/// </summary>
	public sealed class SpeechConfig {
		// The Speech settings: a hidden "voice" pick and the "params" subnode.
		private readonly CategorySetting _tree;

		public SpeechConfig(CategorySetting tree) { _tree = tree; }

		/// <summary>The voice pick. Automatic is saved as nothing, so it is the default.</summary>
		public string VoiceId {
			get {
				string saved = _tree.Get<StringSetting>("voice").Get();
				return saved.Length == 0 ? SpeechVoices.Auto : saved;
			}
			set => _tree.Get<StringSetting>("voice").Set(value == SpeechVoices.Auto ? "" : value);
		}

		/// <summary>What the pick reads as in the UI.</summary>
		public string VoiceLabel => SpeechVoices.Label(VoiceId);

		private int Int(string key, int fallback)
			=> _tree.Get<CategorySetting>("params")?.Get<IntSetting>(key)?.Get() ?? fallback;

		public void ResetVolume() => _tree.Get<CategorySetting>("params")?.Get<IntSetting>("volume")?.ResetToDefault();

		/// <summary>The rate in effect, 0 to 100.</summary>
		public int Rate => Int("rate", SpeechManager.DefaultRate);

		/// <summary>The volume in effect, 0 to 100.</summary>
		public int Volume => Int("volume", SpeechManager.DefaultVolume);

		/// <summary>The flat Loadstar profile this config speaks through right now. Rate, pitch and
		/// volume only matter on voices that take them (the library ignores them on a screen reader,
		/// whose user owns its voice); the settings' 0 to 100 map onto the library's 0 to 1.</summary>
		public Profile Profile {
			get {
				var p = Profile.Default;
				p.Voice = SpeechVoices.Resolve(VoiceId);
				p.Rate = Rate / 100f;
				p.Pitch = Int("pitch", SpeechManager.DefaultPitch) / 100f;
				p.Volume = Volume / 100f;
				return p;
			}
		}

		/// <summary>The Loadstar voice id the profile resolves to right now, after the library's
		/// fallback; 0 if none or if Loadstar is not the active backend.</summary>
		public ulong ResolvedVoice {
			get {
				var ctx = SpeechManager.Context;
				if (ctx == null) return 0;
				ctx.Resolve(Profile, SpeechFeature.Speak, out var voice, out _, out _);
				return voice;
			}
		}

		/// <summary>The name of what this config speaks through right now, for announcements: the
		/// resolved Loadstar voice, or the fallback backend.</summary>
		public string ResolvedVoiceName {
			get {
				var ctx = SpeechManager.Context;
				if (ctx != null) return ctx.GetVoice(ResolvedVoice)?.Name ?? "";
				return SpeechManager.FallbackFor(VoiceId)?.Name ?? "";
			}
		}

		/// <summary>Whether the voice this config resolves to right now supports <paramref name="feature"/>.
		/// Always false under a fallback backend (<see cref="ParamApplies"/> asks that itself).</summary>
		public bool VoiceHas(SpeechFeature feature) {
			var v = SpeechManager.Context?.GetVoice(ResolvedVoice);
			return v != null && v.Has(feature);
		}

		/// <summary>Whether a voice setting applies to the resolved voice, so the settings UI shows
		/// only what takes effect (a synthesizer shows the knobs; a screen reader shows none).</summary>
		public bool ParamApplies(string key) {
			var fallback = SpeechManager.FallbackFor(VoiceId);
			if (fallback != null) return fallback.TakesVoiceSettings && key != "pitch";
			switch (key) {
				case "rate": return VoiceHas(SpeechFeature.SetRate);
				case "pitch": return VoiceHas(SpeechFeature.SetPitch);
				case "volume": return VoiceHas(SpeechFeature.SetVolume);
				default: return true;
			}
		}
	}
}
