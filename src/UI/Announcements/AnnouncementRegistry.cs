using System.Collections.Generic;
using System;
using System.Linq;
using System.Reflection;
using ATSAccessibility.Settings;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI.Announcements {
	/// <summary>
	/// Builds the announcement settings. For EVERY concrete
	/// <see cref="Announcement"/> subclass: a global category <c>announcements.{key}</c> with an
	/// <c>enabled</c> toggle (plus anything a static <c>RegisterSettings(CategorySetting)</c> on the
	/// announcement declares), hidden from the UI unless the announcement carries
	/// <see cref="ShowInGlobalSettingsAttribute"/>. For EVERY control type in
	/// <see cref="ControlTypes.All"/>: per-type overrides at <c>ui.{type}.announcements.{kind}.enabled</c>,
	/// a <see cref="NullableBoolSetting"/> that inherits the global toggle until the player overrides
	/// it. <see cref="PartEnabled"/> resolves per-type override, then global, then on.
	///
	/// Speech is terse by default: the global toggle's default comes from
	/// <see cref="AnnouncementKinds.DefaultEnabled"/>, which turns the role word and the position off.
	/// </summary>
	public static class AnnouncementRegistry {
		public static void RegisterDefaults() {
			_lookup.Clear();
			// Reflection over the mod's own marker classes (not the game): declaring an Announcement
			// subclass is all it takes to get its settings, with no list to keep in step.
			var asm = Assembly.GetExecutingAssembly();
			Type[] types;
			try { types = asm.GetTypes(); } catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }

			// Globals first: per-type overrides reference them as fallbacks.
			foreach (var t in types.Where(t => !t.IsAbstract && typeof(Announcement).IsAssignableFrom(t))) {
				try { RegisterGlobal(t); } catch (Exception e) { Main.Log?.Error("[ann] global register failed for " + t.Name + ": " + e.Message); }
			}

			foreach (var ct in ControlTypes.All) {
				try {
					RegisterControlTypeOverrides(ct);
				} catch (Exception e) {
					Main.Log?.Error("[ann] control-type register failed for " + ct.Key + ": " + e.Message);
				}
			}
		}

		// Category labels are string keys; the key doubles as the label fallback, so a missing string
		// shows up as its key, never as English.
		// The setting labels are built from this prefix and the registry's own ids.
		// loc-used: common.settings.announcements, common.settings.ui, common.settings.ann.enabled, common.settings.element.*, common.settings.announcement.*
		private const string Prefix = "common.settings.";

		private static void RegisterControlTypeOverrides(ControlType ct) {
			if (ct?.Key == null || ct.Order == null) return;
			foreach (var kind in ct.Order) {
				var global = EnsureGlobalCategory(kind);
				string loc = Prefix + "ui/" + Prefix + "element." + ct.Key + "/" + Prefix + "announcements/" + Prefix + "announcement." + kind;
				var perType = ModSettingsRegistry.EnsureCategory("ui." + ct.Key + ".announcements." + kind, loc, loc);
				foreach (var child in global.Children) {
					if (perType.GetByKey(child.Key) != null) continue;
					var ov = CreateOverride(child);
					if (ov != null) perType.Add(ov);
				}
			}
		}

		/// <summary>Is an announcement part enabled for a control type: the graph announcer's
		/// PartFilter resolver. Per-type override, then the global per-kind toggle, then the kind's
		/// default. Kindless (custom) parts always speak.</summary>
		public static bool PartEnabled(string typeKey, string kind) {
			if (kind == null) return true;
			// Asked for every part of the focused node every frame: the two settings are looked up
			// once per type and kind. The cache is emptied whenever the settings are registered.
			var key = new KeyValuePair<string, string>(typeKey, kind);
			if (!_lookup.TryGetValue(key, out var found)) {
				found = new PartSettings {
					Override = typeKey != null ? ModSettings.GetSetting<NullableBoolSetting>("ui." + typeKey + ".announcements." + kind + ".enabled") : null,
					Global = ModSettings.GetSetting<BoolSetting>("announcements." + kind + ".enabled"),
				};
				_lookup[key] = found;
			}
			if (found.Override != null && found.Override.IsOverridden) return found.Override.LocalValue.Value;
			return found.Global != null ? found.Global.Get() : AnnouncementKinds.DefaultEnabled(kind);
		}

		private sealed class PartSettings {
			public NullableBoolSetting Override;
			public BoolSetting Global;
		}

		private static readonly Dictionary<KeyValuePair<string, string>, PartSettings> _lookup =
			new Dictionary<KeyValuePair<string, string>, PartSettings>();

		private static CategorySetting EnsureGlobalCategory(string key) {
			string loc = Prefix + "announcements/" + Prefix + "announcement." + key;
			var category = ModSettingsRegistry.EnsureCategory("announcements." + key, loc, loc);
			if (category.GetByKey("enabled") == null) {
				string enabledKey = Prefix + "ann.enabled";
				category.Add(new BoolSetting("enabled", enabledKey, AnnouncementKinds.DefaultEnabled(key), enabledKey));
			}
			return category;
		}

		private static void RegisterGlobal(Type annType) {
			var key = DeriveAnnouncementKey(annType);
			var category = EnsureGlobalCategory(key);
			// Created either way (per-type overrides need it as a fallback); shown only if opted in.
			category.Hidden = annType.GetCustomAttribute<ShowInGlobalSettingsAttribute>() == null;
			annType.GetMethod("RegisterSettings", BindingFlags.Public | BindingFlags.Static,
				null, new[] { typeof(CategorySetting) }, null)?.Invoke(null, new object[] { category });
		}

		// Mirror a global setting as a Nullable* override that inherits from it. Only Bool globals exist;
		// extend for Int/Choice if an announcement declares them.
		private static Setting CreateOverride(Setting global) {
			switch (global) {
				case BoolSetting b: return new NullableBoolSetting(b.Key, b.LocalizationKey, b, b.LocalizationKey);
				default: return null;
			}
		}

		/// <summary>The announcement key of a marker class: "RoleAnnouncement" becomes "role".</summary>
		public static string DeriveAnnouncementKey(Type annType) {
			const string suffix = "Announcement";
			string name = annType.Name.EndsWith(suffix) ? annType.Name.Substring(0, annType.Name.Length - suffix.Length) : annType.Name;
			var sb = new System.Text.StringBuilder(name.Length + 4);
			for (int i = 0; i < name.Length; i++) {
				if (i > 0 && char.IsUpper(name[i])) sb.Append('_');
				sb.Append(char.ToLowerInvariant(name[i]));
			}
			return sb.ToString();
		}
	}
}
