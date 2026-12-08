using System;
using System.Collections.Generic;
using System.Globalization;
using ATSAccessibility.Settings;
using Newtonsoft.Json;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The player's custom scanner categories for one map, kept as one saved setting: a JSON object
	/// of the flat names and values <see cref="ScanFavorites"/> reads and writes. A change that writes
	/// several values sets it several times: make it inside <see cref="ModSettings.Batch"/>, so the
	/// settings file is written once, with the whole change.
	/// </summary>
	internal sealed class ScanPrefsStore: IScanPrefs {
		private readonly StringSetting _setting;
		private Dictionary<string, string> _values;
		private string _loadedFrom;

		public ScanPrefsStore(StringSetting setting) {
			_setting = setting;
		}

		/// <summary>True when the saved text is not what this store last read or wrote: the settings
		/// were reset or loaded since.</summary>
		public bool Stale => _values != null && (_setting != null ? _setting.Value ?? "" : "") != _loadedFrom;

		// Read again whenever the saved text is not the one last written or read here (the settings
		// were reset, or loaded after this store was made).
		private Dictionary<string, string> Values {
			get {
				string saved = _setting != null ? _setting.Value ?? "" : "";
				if (_values != null && saved == _loadedFrom) return _values;
				_loadedFrom = saved;
				_values = null;
				if (saved.Length > 0) {
					try {
						_values = JsonConvert.DeserializeObject<Dictionary<string, string>>(saved);
					} catch (Exception e) {
						Main.Log?.Error("[scanner] custom categories could not be read (starting empty): " + e.Message);
					}
				}
				if (_values == null) _values = new Dictionary<string, string>();
				return _values;
			}
		}

		// An empty value is the same as none: it is not kept.
		private void Write(string key, string value) {
			var values = Values;
			if (string.IsNullOrEmpty(value)) {
				if (!values.Remove(key)) return;
			} else {
				if (values.TryGetValue(key, out string old) && old == value) return;
				values[key] = value;
			}
			if (_setting == null) return;
			_loadedFrom = values.Count == 0 ? "" : JsonConvert.SerializeObject(values);
			_setting.Set(_loadedFrom);
		}

		public bool GetBool(string key, bool fallback) => Values.TryGetValue(key, out string value) ? value == "1" : fallback;
		public void SetBool(string key, bool value) => Write(key, value ? "1" : null);

		public int GetInt(string key, int fallback)
			=> Values.TryGetValue(key, out string value) && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
				? number : fallback;
		public void SetInt(string key, int value) => Write(key, value == 0 ? null : value.ToString(CultureInfo.InvariantCulture));

		public string GetString(string key, string fallback) => Values.TryGetValue(key, out string value) ? value : fallback;
		public void SetString(string key, string value) => Write(key, value);
	}
}
