using System.Collections.Generic;
using ATSAccessibility.Settings;
using ATSAccessibility.Speech;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// The voices one speech config can use: Automatic, then a group per kind of voice (screen
	/// readers, SAPI, the clipboard) holding its default and each voice. Focus starts on the current
	/// pick. Enter picks and closes; the settings row is then read in the new voice.
	/// </summary>
	public sealed class VoiceListScreen: ModScreen {
		private readonly SpeechConfig _config;
		private readonly string _current;
		private readonly HashSet<string> _expanded = new HashSet<string>(); // starts with the current pick's group

		private VoiceListScreen(SpeechConfig config) {
			_config = config;
			_current = config.RawVoiceId.Length == 0 && !config.InheritsFromDefault ? SpeechVoices.Auto : config.RawVoiceId;
			foreach (var offer in SpeechVoices.Offers())
				if (_current == SpeechVoices.CategoryAuto(offer.Category) || offer.Voices.Contains(_current)) _expanded.Add(offer.Category);
		}

		public static void Open(SpeechConfig config) => ScreenManager.Current?.PushChild(new VoiceListScreen(config));

		public override string Key => "mod.voices";
		public override string ScreenName => Loc.T("speech.voice");

		public override void Build(GraphBuilder b) {
			if (_config.InheritsFromDefault) Option(b, "");
			Option(b, SpeechVoices.Auto);
			foreach (var offer in SpeechVoices.Offers()) {
				string fallback = SpeechVoices.CategoryAuto(offer.Category);
				if (offer.Voices.Count == 0) {
					Option(b, fallback);
					continue;
				}
				string category = offer.Category, label = offer.Label;
				var header = GraphNodes.Group(() => label);
				header.OnExpand = () => _expanded.Add(category);
				header.OnCollapse = () => _expanded.Remove(category);
				b.BeginGroup(ControlId.Structural("voices:" + category), header, expanded: _expanded.Contains(category));
				Option(b, fallback);
				foreach (var voice in offer.Voices) Option(b, voice);
				b.EndGroup();
			}
			b.SetStart(Id(_current));
		}

		private static ControlId Id(string voice) => ControlId.Structural("voice:" + voice);

		private void Option(GraphBuilder b, string voice) {
			b.AddItem(Id(voice), GraphNodes.ChoiceOption(
				() => SpeechVoices.Label(voice, _config.InheritsFromDefault),
				() => voice == _current,
				() => {
					Tts.Stop(); // or the old voice talks on beside the new one
					// Automatic is the default config's default, which is saved as nothing.
					_config.Tree.Get<StringSetting>("voice").Set(voice == SpeechVoices.Auto && !_config.InheritsFromDefault ? "" : voice);
					Close();
				}));
		}
	}
}
