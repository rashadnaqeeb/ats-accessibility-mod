using System;
using System.Collections.Generic;
using System.IO;
using Eremite;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ATSAccessibility.Localization {
	/// <summary>
	/// Loads the mod's own strings from JSON tables and resolves them for <see cref="Message"/>.
	/// One file per area under <c>assets/locale/&lt;lang&gt;/&lt;area&gt;.json</c>, each a flat
	/// <c>{ "key": "template with {vars}" }</c>. Keys are unique across all tables and start with
	/// their area name, so a key alone finds its string (<see cref="TableOf"/>, used by
	/// <c>Loc.T</c>). Only <c>*.json</c> is read; the <c>.map</c> files beside the English tables
	/// belong to the string tools.
	///
	/// The language follows the game's: its language code (<c>TextsService.CurrentLocaCode</c>) is
	/// the folder name: en, cs, de, es, es-LATAM, fr, hu, it, ja, ko, pl, pt, ru, th, tr, ua
	/// (Ukrainian), zh-CN, zh-CT. A game language the mod has no folder for reads in English, and
	/// so does any key a translation lacks. The code is polled every frame, so a language change in
	/// the options applies at once.
	///
	/// An English value that starts with @ stands for a text of the game's own: the game's text key,
	/// then the English words ("@GameUI_TrendsPopup_Header Trends"). It is read from the game in the
	/// game's language, so it needs no translation; the English words are used while the game's texts
	/// are not loaded, or if a game update drops the key. A translation may still hold the key, to
	/// replace a game text that reads badly aloud in its language (an abbreviation, a lone dash).
	///
	/// Other text that comes from the game never passes through here.
	/// </summary>
	public static class LocalizationManager {
		private const string Fallback = "en";

		// table -> (key -> string). _tables = current language; _fallbackTables = English, always loaded.
		private static readonly Dictionary<string, Dictionary<string, string>> _tables =
			new Dictionary<string, Dictionary<string, string>>();
		private static readonly Dictionary<string, Dictionary<string, string>> _fallbackTables =
			new Dictionary<string, Dictionary<string, string>>();
		// key -> table, over the English tables (the complete set of keys).
		private static readonly Dictionary<string, string> _tableOfKey = new Dictionary<string, string>();
		// Plural entries, key -> category -> text: an entry whose value is an object of forms
		// (see PluralRules). Current language, and English.
		private static readonly Dictionary<string, Dictionary<string, string>> _plurals =
			new Dictionary<string, Dictionary<string, string>>();
		private static readonly Dictionary<string, Dictionary<string, string>> _fallbackPlurals =
			new Dictionary<string, Dictionary<string, string>>();

		private static string _language = Fallback;

		/// <summary>The language the mod speaks now, as its folder name.</summary>
		public static string Language => _language;

		private static string _gameCode;

#if DEBUG
		/// <summary>Dev override: when set, this language folder is used whatever the game says.</summary>
		public static string ForcedLanguage;
#endif

		private static string Root => Path.Combine(Main.ModDir, "assets", "locale");

		public static void Initialize() {
			Reload();
			Message.LocalizationResolver = Get;
			Main.Log?.Log("[loc] initialized, language " + _language + ", " + _tableOfKey.Count + " keys");
		}

		/// <summary>Read every table again from disk: the dev loop's way to pick up edited strings
		/// without a rebuild.</summary>
		public static void Reload() {
			LoadLanguage(Fallback, _fallbackTables, _fallbackPlurals);
			_tableOfKey.Clear();
			foreach (var table in _fallbackTables)
				foreach (var key in table.Value.Keys)
					_tableOfKey[key] = table.Key;
			_gameCode = null;
			_language = Fallback;
			_tables.Clear();
			_plurals.Clear();
			Tick();
		}

		/// <summary>Poll the game's language; load the matching folder when it changes.</summary>
		public static void Tick() {
			string code = CurrentGameCode();
#if DEBUG
			if (ForcedLanguage != null) code = ForcedLanguage;
#endif
			if (code == _gameCode) return;
			_gameCode = code;
			string lang = !string.IsNullOrEmpty(code) && Directory.Exists(Path.Combine(Root, code)) ? code : Fallback;
			if (lang == _language) return;
			_language = lang;
			_tables.Clear();
			_plurals.Clear();
			if (lang != Fallback) LoadLanguage(lang, _tables, _plurals);
			Main.Log?.Log("[loc] language changed to " + lang);
		}

		/// <summary>Current language, else English. Null only if the key is missing from both (a
		/// dev error, logged; <see cref="Message"/> then falls back to the raw key).</summary>
		public static string Get(string table, string key) {
			string v = GetOrDefault(table, key, null);
			// Once per key: a missing string in a live part would be asked for every frame.
			if (v == null && _missing.Count < 256 && _missing.Add(table + "." + key)) Main.Log?.Warning("[loc] missing string: " + table + "." + key);
			return v;
		}

		private static readonly HashSet<string> _missing = new HashSet<string>();

		/// <summary>Like <see cref="Get"/> but quiet, returning the given fallback instead of null:
		/// for callers that carry a default on purpose.</summary>
		public static string GetOrDefault(string table, string key, string fallback) {
			if (_language != Fallback
				&& _tables.TryGetValue(table, out var t) && t.TryGetValue(key, out var v))
				return v;
			if (_fallbackTables.TryGetValue(table, out var ft) && ft.TryGetValue(key, out var fv))
				return fv.Length > 0 && fv[0] == '@' ? GameText(fv) : fv;
			return fallback;
		}

		/// <summary>Whether a string stands for this text of the game's (its English value is
		/// "@gameKey ...").</summary>
		public static bool StandsFor(string key, string gameKey) {
			string table = TableOf(key);
			return table != null && _fallbackTables[table][key].StartsWith("@" + gameKey + " ", StringComparison.Ordinal);
		}

		private static string GameText(string reference) {
			int space = reference.IndexOf(' ');
			string text = null;
			try { text = MB.TextsService?.GetLocaText(reference.Substring(1, space - 1)); } catch { } // the game's services are not up yet
			return UI.Tooltips.GameData.IsMissing(text) ? reference.Substring(space + 1) : TextUtil.WithoutColon(text);
		}

		/// <summary>The forms of a plural entry, and the language they are in: the player's, else
		/// English when <paramref name="englishFallback"/>. Null when there is none.</summary>
		public static IReadOnlyDictionary<string, string> PluralForms(string key, bool englishFallback, out string language) {
			language = _language;
			if (key == null) return null;
			if (_language != Fallback && _plurals.TryGetValue(key, out var forms)) return forms;
			if (_language != Fallback && !englishFallback) return null;
			language = Fallback;
			return _fallbackPlurals.TryGetValue(key, out var english) ? english : null;
		}

		/// <summary>The table that holds this key, or null when no English table has it.</summary>
		public static string TableOf(string key) =>
			key != null && _tableOfKey.TryGetValue(key, out var table) ? table : null;

		private static string CurrentGameCode() {
			// The game's services are not up at mod load; English until they are.
			try { return MB.TextsService?.CurrentLocaCode; } catch { return null; }
		}

		private static void LoadLanguage(string lang, Dictionary<string, Dictionary<string, string>> target,
			Dictionary<string, Dictionary<string, string>> plurals) {
			target.Clear();
			plurals.Clear();
			var dir = Path.Combine(Root, lang);
			if (!Directory.Exists(dir)) { Main.Log?.Log("[loc] no locale folder: " + dir); return; }
			foreach (var file in Directory.GetFiles(dir, "*.json")) {
				try {
					var table = Path.GetFileNameWithoutExtension(file);
					// A value is a string, or an object of plural forms.
					var raw = JsonConvert.DeserializeObject<Dictionary<string, JToken>>(File.ReadAllText(file));
					if (raw == null) continue;
					var entries = new Dictionary<string, string>();
					foreach (var pair in raw) {
						if (pair.Value.Type == JTokenType.String) entries[pair.Key] = pair.Value.Value<string>();
						else if (pair.Value is JObject forms) plurals[pair.Key] = forms.ToObject<Dictionary<string, string>>();
					}
					target[table] = entries;
				} catch (Exception e) { Main.Log?.Error("[loc] failed to load " + file + ": " + e.Message); }
			}
		}
	}
}
