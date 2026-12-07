using System;
using System.Collections.Generic;
using Eremite;
using Eremite.Buildings;
using Eremite.Model;
using GameSettings = Eremite.Model.Settings;

namespace ATSAccessibility {
	public static partial class TextUtil {
		// The game half of the text cleaner: an icon's sprite name to its localized name.
		static partial void ResolveIcon(string name, ref string spoken) {
			spoken = UI.Tooltips.Icons.Name(name);
		}
	}
}

namespace ATSAccessibility.UI.Tooltips {
	/// <summary>
	/// What the icons in the game's texts are called. The game writes an icon as a sprite tag
	/// whose name is a lower-cased model name ("[mat raw] wood" for the good "[Mat Raw] Wood"),
	/// a decision tag's icon name, or a fixed word ("amber_a"). This finds the model behind the
	/// name and reads its display name live, in the game's language.
	///
	/// The icons of building tags ("farming", "wood") are not named: several tags share one
	/// icon, and the game always writes the tag's word beside it.
	///
	/// The table from sprite name to model is built once per <see cref="Settings"/> object: the
	/// game's models are assets, fixed for a run. Names are never kept.
	/// </summary>
	public static class Icons {
		private static GameSettings _indexedSettings;
		private static Dictionary<string, object> _index;

		/// <summary>The localized name of the icon with this sprite name, or null when the icon
		/// has no name worth speaking (a gamepad glyph, a decoration).</summary>
		public static string Name(string spriteName) {
			if (string.IsNullOrEmpty(spriteName)) return null;
			string key = spriteName.Trim().ToLowerInvariant();
			try {
				switch (key) {
					case TextUtil.ArrowIcon:
					case "arrow_green_right":
					case "arrow_red_right":
						return Loc.T("tooltips.icon.arrow");
					case "ui_build":
						return Loc.T("tooltips.icon.under_construction");
					case "amber_a":
						return GameData.Settings?.tradeCurrency?.displayName.Text;
					case "seal_fragments":
						return GameData.Text(Texts.SealFragments);
					case "cyst":
					case "cysts":
						return GameData.Text("GameUI_CystSlotTooltip_Header");
					case "dangerous":
						return GameData.Text(Texts.DangerKeys.Dangerous);
					case "forbidden":
						return GameData.Text(Texts.DangerKeys.Forbidden);
				}
				var settings = GameData.Settings;
				if (settings == null) return null;
				if (settings.altarConfig != null) {
					if (Same(key, settings.altarConfig.metaValueTextTag)) return Loc.T("tooltips.icon.citadel_resources");
					if (Same(key, settings.altarConfig.villagersTextTag)) return Loc.T("tooltips.icon.villagers");
				}
				string name = NameOf(Model(key));
				// A name that carries an icon of its own would be resolved without end.
				return name != null && name.IndexOf("<sprite", StringComparison.OrdinalIgnoreCase) >= 0 ? null : name;
			} catch (Exception e) {
				Main.Log?.Error("[icons] " + spriteName + ": " + e.Message);
				return null;
			}
		}

		/// <summary>The thing an icon stands for, when it is one that has details (a good), or
		/// null.</summary>
		public static object Thing(string spriteName) {
			if (string.IsNullOrEmpty(spriteName)) return null;
			string key = spriteName.Trim().ToLowerInvariant();
			var settings = GameData.Settings;
			if (settings == null) return null;
			if (key == "amber_a") return settings.tradeCurrency;
			object model = Model(key);
			return model is GoodModel ? model : null;
		}

		private static string NameOf(object model) {
			switch (model) {
				case GoodModel good: return good.displayName.Text;
				case DecisionTag decision: return decision.displayName.Text;
				case RecipeGradeModel grade: return Stars(grade.level);
				default: return null;
			}
		}

		/// <summary>"2 stars": a recipe grade as words.</summary>
		public static string Stars(int level) {
			// loc-used: tooltips.stars.*
			switch (level) {
				case 0: return Loc.T("tooltips.stars.0");
				case 1: return Loc.T("tooltips.stars.1");
				case 2: return Loc.T("tooltips.stars.2");
				case 3: return Loc.T("tooltips.stars.3");
				default: return Loc.T("tooltips.stars.many", new { count = level });
			}
		}

				private static bool Same(string key, string tag) =>
			!string.IsNullOrEmpty(tag) && string.Equals(key, tag, StringComparison.OrdinalIgnoreCase);

		private static object Model(string key) {
			var settings = GameData.Settings;
			if (settings == null) return null;
			if (_index == null || !ReferenceEquals(_indexedSettings, settings)) {
				_index = BuildIndex(settings);
				_indexedSettings = settings;
			}
			return _index.TryGetValue(key, out object model) ? model : null;
		}

		// Later entries never replace earlier ones: a good wins over a tag of the same name.
		private static Dictionary<string, object> BuildIndex(GameSettings settings) {
			var index = new Dictionary<string, object>();
			void Add(string name, object model) {
				if (string.IsNullOrEmpty(name) || model == null) return;
				string key = name.Trim().ToLowerInvariant();
				if (!index.ContainsKey(key)) index[key] = model;
			}
			if (settings.Goods != null)
				foreach (var good in settings.Goods)
					if (good != null) Add(good.Name, good);
			if (settings.recipesGrades != null)
				foreach (var grade in settings.recipesGrades)
					if (grade != null) Add(grade.Name, grade);
			if (settings.decisionTags != null)
				foreach (var tag in settings.decisionTags)
					if (tag != null) Add(tag.textIconTag, tag);
			// Some texts name a good's icon without its category prefix ("blight fuel"). Not where
			// the short name is a building tag's icon ("wood", "stone", "meat"): that icon is the
			// specialization, never the good.
			var tagIcons = new HashSet<string>();
			if (settings.buildingsTags != null)
				foreach (var tag in settings.buildingsTags)
					if (tag != null && !string.IsNullOrEmpty(tag.iconTag)) tagIcons.Add(tag.iconTag.Trim().ToLowerInvariant());
			if (settings.Goods != null)
				foreach (var good in settings.Goods) {
					if (good == null) continue;
					int close = good.Name.IndexOf(']');
					if (!good.Name.StartsWith("[") || close <= 0) continue;
					string shortName = good.Name.Substring(close + 1);
					if (!tagIcons.Contains(shortName.Trim().ToLowerInvariant())) Add(shortName, good);
				}
			return index;
		}
	}

	/// <summary>The things a game text names through its icons, for linking a details line to
	/// them.</summary>
	public static class TextLinks {
		public static IEnumerable<object> In(string raw) {
			foreach (string icon in TextUtil.IconsIn(raw)) {
				object thing = Icons.Thing(icon);
				if (thing != null) yield return thing;
			}
		}
	}
}
