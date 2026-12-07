using ATSAccessibility.Settings;
using Loadstar;
using Loadstar.Speech;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// A named, reusable way to speak: a voice pick (<see cref="SpeechVoices"/>) plus the voice
	/// settings (rate, pitch, volume), held in a settings subtree and turned into a Loadstar
	/// <see cref="Loadstar.Speech.Profile"/> on every call. The default config is the root Speech
	/// settings and drives all UI speech; the user can add more for the events system to speak
	/// specific things through. An additional config follows the default's settings until
	/// overridden (an empty voice pick means inherit). Under a fallback backend the pick is
	/// Automatic, SAPI or the clipboard, and only SAPI takes the rate and volume.
	/// </summary>
	public sealed class SpeechConfig {
		/// <summary>The config's settings subtree: a hidden "voice" pick and the "params" subnode.</summary>
		public CategorySetting Tree { get; }

		// The config this one inherits from (the default config); null for the default itself.
		private readonly SpeechConfig _base;

		public SpeechConfig(CategorySetting tree, SpeechConfig baseConfig = null) { Tree = tree; _base = baseConfig; }

		/// <summary>Whether this is an additional config, following the default until overridden.</summary>
		public bool InheritsFromDefault => _base != null;

		/// <summary>This config's own pick as saved; empty means inherit, or automatic for the default.</summary>
		public string RawVoiceId => Tree?.Get<StringSetting>("voice")?.Get() ?? "";

		/// <summary>The effective pick: the default config's when this one inherits; "auto" when unset.</summary>
		public string VoiceId {
			get {
				var mine = RawVoiceId;
				if (_base != null && SpeechVoices.IsInherit(mine)) return _base.VoiceId;
				return SpeechVoices.IsInherit(mine) ? SpeechVoices.Auto : mine;
			}
		}

		/// <summary>What the pick reads as in the UI.</summary>
		public string VoiceLabel => SpeechVoices.Label(RawVoiceId, InheritsFromDefault);

		private int Int(string key, int fallback) {
			var mine = Tree?.Get<CategorySetting>("params");
			var own = mine?.Get<IntSetting>(key);
			if (own != null) return own.Get();
			var ni = mine?.Get<NullableIntSetting>(key);
			if (ni != null && ni.IsOverridden && ni.LocalValue.HasValue) return ni.LocalValue.Value;
			return _base != null ? _base.Int(key, fallback) : fallback;
		}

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

		/// <summary>Speak on the UI queue. True when a backend accepted the line (or speech is muted).</summary>
		public bool Speak(string text, bool interrupt = false)
			=> SpeechManager.Deliver(this, SpeechManager.UiQueue, text, interrupt, braille: false);

		/// <summary>Speak on the UI queue, with braille where the voice has it.</summary>
		public bool Output(string text, bool interrupt = false)
			=> SpeechManager.Deliver(this, SpeechManager.UiQueue, text, interrupt, braille: true);

		/// <summary>Cut the UI queue: what is speaking and what is pending.</summary>
		public bool Silence() => SpeechManager.SilenceQueue(SpeechManager.UiQueue);
	}
}
