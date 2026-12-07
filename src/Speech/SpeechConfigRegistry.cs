using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Settings;

namespace ATSAccessibility.Speech {
	/// <summary>
	/// The user's additional speech configurations, beyond the default (the root Speech settings),
	/// for the events system to speak specific things through. A hidden id list under
	/// <c>speech.additional</c> is created before settings load so the saved set is restored; each
	/// config's subtree (a hidden name plus the shared voice and params schema) is built after load,
	/// with <see cref="ModSettings.ReapplyUnknown"/> filling values saved before the subtree existed.
	/// Add, Remove and Rename work at runtime. Each config resolves to a <see cref="SpeechConfig"/>.
	/// </summary>
	public static class SpeechConfigRegistry {
		/// <summary>Before settings load, after the Speech category is in the root: create the
		/// speech.additional category and its id list, so Load can restore the roster.</summary>
		public static void Register() {
			var additional = ModSettingsRegistry.EnsureCategory("speech.additional", null);
			SpeechManager.Localize(additional, "speech.additional");
			if (additional.Get<StringSetting>("list") == null)
				additional.Add(new StringSetting("list", "speech.config.list", "", "speech.config.list") { Hidden = true });
		}

		/// <summary>After settings load: build each saved config's subtree, then re-apply the values
		/// saved before those subtrees existed.</summary>
		public static void BuildConfigs() {
			foreach (var id in Ids()) BuildConfig(id, null);
			ModSettings.Reindex();
			ModSettings.ReapplyUnknown();
		}

		public static IReadOnlyList<string> Ids() => IdList();

		public static string Name(string id) => NameSetting(id)?.Get() ?? id;

		public static void SetName(string id, string name) {
			if (!string.IsNullOrWhiteSpace(name)) NameSetting(id)?.Set(name);
		}

		/// <summary>The config for an id: an additional config, or the default for "default" or an
		/// unknown id. This is what the events system calls to speak through config X.</summary>
		public static SpeechConfig Get(string id) {
			if (string.IsNullOrEmpty(id) || id == "default") return SpeechManager.Default;
			var cat = ConfigCat(id);
			return cat != null ? new SpeechConfig(cat, SpeechManager.Default) : SpeechManager.Default;
		}

		public static string Add() {
			var ids = IdList();
			var id = NewId(ids);
			BuildConfig(id, Loc.T("speech.config.numbered", new { number = ids.Count + 1 }));
			ids.Add(id);
			ListSetting().Set(string.Join(",", ids));
			ModSettings.Reindex();
			ModSettings.MarkDirty();
			return id;
		}

		public static bool Remove(string id) {
			var ids = IdList();
			if (!ids.Contains(id)) return false;
			ids.Remove(id);
			ListSetting().Set(string.Join(",", ids));

			var additional = Additional();
			var sub = additional?.GetByKey(id);
			if (sub != null) additional.Remove(sub);

			ModSettings.Reindex();
			ModSettings.MarkDirty();
			return true;
		}

		// A saved config's name comes back through ReapplyUnknown; defaultName only seeds a new one.
		private static void BuildConfig(string id, string defaultName) {
			var cat = ModSettingsRegistry.EnsureCategory("speech.additional." + id, null);
			var name = cat.Get<StringSetting>("name");
			if (name == null) {
				name = new StringSetting("name", "speech.config.name", defaultName ?? Loc.T("speech.config.unnamed"), "speech.config.name") { Hidden = true };
				cat.Add(name);
			}
			cat.LabelProvider = () => name.Get();
			// The shared config schema, inherit-aware: every setting follows the default config until
			// the user overrides it.
			if (cat.Get<StringSetting>("voice") == null)
				SpeechManager.BuildConfigSchema(cat, SpeechManager.Default?.Tree);
		}

		private static CategorySetting Additional()
			=> ModSettings.Root.Get<CategorySetting>("speech")?.Get<CategorySetting>("additional");

		private static CategorySetting ConfigCat(string id) => Additional()?.Get<CategorySetting>(id);

		private static StringSetting NameSetting(string id) => ConfigCat(id)?.Get<StringSetting>("name");

		private static StringSetting ListSetting() => Additional()?.Get<StringSetting>("list");

		private static List<string> IdList() {
			var raw = ListSetting()?.Get() ?? "";
			return raw.Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).Distinct().ToList();
		}

		private static string NewId(List<string> ids) {
			int n = 1;
			while (ids.Contains("config_" + n) || ConfigCat("config_" + n) != null) n++;
			return "config_" + n;
		}
	}
}
