using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ATSAccessibility.Localization;
using Newtonsoft.Json.Linq;

namespace ATSAccessibility.Looks {
	/// <summary>
	/// The descriptions of how things look, from <c>assets/looks</c>. A key is the kind of thing and
	/// its name, "buildings/Lizard House". They are written by <c>tools/looks/import.py</c>. A
	/// language without a description of its own has the English one. Read from disk when one is
	/// first asked for, and again after a change of language.
	/// </summary>
	public static class LookBook {
		private const string English = "en";

		private static string _language;
		private static Dictionary<string, LookText> _looks;
		private static Dictionary<string, string> _aliases;
		private static Dictionary<string, string> _objects;

		/// <summary>The description under a key, or of the thing it shares its look with. Null when there is none.</summary>
		public static LookText Get(string key) {
			Load();
			if (key == null) return null;
			if (_looks.TryGetValue(key, out var look)) return look;
			return _aliases.TryGetValue(key, out string other) && _looks.TryGetValue(other, out look) ? look : null;
		}

		/// <summary>A tree, node, pond, ore or geyser: by the object on the map, which may be one of
		/// several looks, else by its model.</summary>
		public static LookText GetObject(string model, string standing = null) {
			Load();
			if (model == null) return null;
			if (standing != null && _objects.TryGetValue(model + "/" + standing, out string key)) return Get(key);
			return _objects.TryGetValue(model, out key) ? Get(key) : null;
		}

		private static void Load() {
			if (_looks != null && _language == LocalizationManager.Language) return;
			_language = LocalizationManager.Language;
			_looks = new Dictionary<string, LookText>();
			_aliases = new Dictionary<string, string>();
			_objects = new Dictionary<string, string>();
			string root = Path.Combine(Main.ModDir, "assets", "looks");
			try {
				var keys = JObject.Parse(File.ReadAllText(Path.Combine(root, "keys.json")));
				_aliases = keys["aliases"].ToObject<Dictionary<string, string>>();
				_objects = keys["objects"].ToObject<Dictionary<string, string>>();
			} catch (Exception e) {
				Main.Log?.Error("[looks] keys: " + e.Message);
			}
			Read(Path.Combine(root, English));
			if (_language != English) Read(Path.Combine(root, _language));
		}

		private static void Read(string folder) {
			if (!Directory.Exists(folder)) return;
			foreach (string file in Directory.GetFiles(folder, "*.json")) {
				try {
					foreach (var entry in JObject.Parse(File.ReadAllText(file)).Properties())
						_looks[Path.GetFileNameWithoutExtension(file) + "/" + entry.Name] = Parse((JObject)entry.Value);
				} catch (Exception e) {
					Main.Log?.Error("[looks] " + file + ": " + e.Message);
				}
			}
		}

		private static LookText Parse(JObject entry) {
			var look = new LookText();
			if (entry["states"] is JObject states)
				foreach (var state in states.Properties()) look.States[state.Name] = state.Value.ToObject<List<string>>();
			foreach (var slot in entry["text"])
				look.Slots.Add(slot is JObject choices
					? choices.Properties().Select(choice => new KeyValuePair<string, string>(choice.Name, (string)choice.Value)).ToList()
					: new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>(null, (string)slot) });
			return look;
		}
	}
}
