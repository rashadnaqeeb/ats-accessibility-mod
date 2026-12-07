using System;
using System.Collections.Generic;
using System.Globalization;
using ATSAccessibility.Localization;
using Loadstar.Speech;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// The voice pick vocabulary: one setting per speech config, a string id over Loadstar's voice
	/// tree. <c>auto</c> is the root auto (the running screen reader, else the default synthesizer
	/// voice); <c>auto:&lt;category&gt;</c> is that category's best; <c>v:&lt;hex&gt;</c> is one voice
	/// (a screen reader or an installed synthesizer voice); empty means an additional config inherits
	/// the default's pick. Categories and voices come from the library; the mod localizes the built-in
	/// category keys and passes voice names through.
	/// </summary>
	internal static class SpeechVoices {
		public const string Auto = "auto";
		private const string CategoryPrefix = "auto:";
		private const string LeafPrefix = "v:";

		public const string Sapi5Key = "sapi5";
		public const string ClipboardKey = "clipboard";

		public static string CategoryAuto(string categoryKey) => CategoryPrefix + categoryKey;
		public static string Leaf(ulong voiceId) => LeafPrefix + voiceId.ToString("x");
		public static bool IsInherit(string id) => string.IsNullOrEmpty(id);

		/// <summary>The Loadstar voice id a pick resolves to right now (0 is the root auto). An unknown
		/// or absent voice keeps its id: the library's own fallback walk decides what speaks.</summary>
		public static ulong Resolve(string id) {
			if (IsInherit(id) || id == Auto) return 0;
			if (id.StartsWith(CategoryPrefix, StringComparison.Ordinal)) {
				var cat = Category(id.Substring(CategoryPrefix.Length));
				return cat?.Auto ?? 0;
			}
			if (id.StartsWith(LeafPrefix, StringComparison.Ordinal)
				&& ulong.TryParse(id.Substring(LeafPrefix.Length), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
				return v;
			return 0;
		}

		/// <summary>What a pick reads as in the UI: localized built-ins, voice names passed through.</summary>
		public static string Label(string id, bool inheritAllowed) {
			if (IsInherit(id)) return Loc.T(inheritAllowed ? "speech.voice.inherit" : "speech.voice.auto");
			if (id == Auto) return Loc.T("speech.voice.auto");
			if (id.StartsWith(CategoryPrefix, StringComparison.Ordinal)) {
				var key = id.Substring(CategoryPrefix.Length);
				var cat = Category(key);
				return Loc.T("speech.voice.category_auto", new { category = CategoryLabel(key, cat?.Name ?? key) });
			}
			if (SpeechManager.Context == null) return Loc.T("speech.voice.auto"); // a fallback cannot use a single voice's pick
			var voice = SpeechManager.Context.GetVoice(Resolve(id));
			if (voice == null) return Loc.T("speech.voice.unknown");
			return VoiceLabel(voice);
		}

		/// <summary>A leaf's display label: its name, marked when it is a screen reader that is not running.</summary>
		public static string VoiceLabel(SpeechVoice voice)
			=> voice.Available ? voice.Name : Loc.T("speech.voice.not_running", new { voice = voice.Name });

		/// <summary>A category's display label: the mod's string for a built-in key, else the name the
		/// library supplied.</summary>
		public static string CategoryLabel(string key, string libraryName)
			=> LocalizationManager.GetOrDefault("speech", "speech.category." + key, libraryName);

		/// <summary>One category of the voice list and the single voices offered in it.</summary>
		public sealed class Offer {
			public string Category;
			public string Label;
			public readonly List<string> Voices = new List<string>();
		}

		/// <summary>What the voice list offers below Automatic: Loadstar's categories with the voices
		/// that can speak now, or under a fallback backend SAPI and the clipboard.</summary>
		public static List<Offer> Offers() {
			var offers = new List<Offer>();
			if (SpeechManager.Context == null) {
				foreach (var key in new[] { Sapi5Key, ClipboardKey })
					offers.Add(new Offer { Category = key, Label = CategoryLabel(key, key) });
				return offers;
			}
			foreach (var c in SpeechManager.Tree()) {
				var offer = new Offer { Category = c.Key, Label = CategoryLabel(c.Key, c.Name) };
				foreach (var v in c.Voices)
					if (v.Available) offer.Voices.Add(Leaf(v.Id));
				offers.Add(offer);
			}
			return offers;
		}

		public static SpeechCategory Category(string key) {
			foreach (var c in SpeechManager.Tree())
				if (c.Key == key) return c;
			return null;
		}
	}
}
