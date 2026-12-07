using System;
using ATSAccessibility.Events.Core;
using ATSAccessibility.Settings;

namespace ATSAccessibility.Events {
	/// <summary>
	/// The events part of the settings tree: "Events", then a group per topic, then one switch per
	/// event. The saved path is <c>events.&lt;group&gt;.&lt;event&gt;.enabled</c>. Each event is a
	/// category holding only its switch, which the menu reads as one switch under the event's name,
	/// so an event can get more settings later without moving the saved switch.
	/// </summary>
	internal static class EventSettings {
		public const string RootKey = "events";

		/// <summary>The groups, in the order the menu lists them. A group not named here comes last.</summary>
		// loc-used: events.group.*
		public static readonly string[] Groups = {
			"time", "villagers", "orders", "trade", "glades", "buildings", "threats", "progress", "game", "world",
		};

		/// <summary>Add an event's switch, making its group on first use.</summary>
		public static BoolSetting Add(EventDef def) {
			var root = ModSettingsRegistry.EnsureCategory(RootKey, "events.settings", "events.settings");
			var group = root.Get<CategorySetting>(def.Group);
			if (group == null) {
				string groupKey = "events.group." + def.Group;
				int order = Array.IndexOf(Groups, def.Group);
				group = new CategorySetting(def.Group, groupKey, localizationKey: groupKey) {
					SortPriority = order < 0 ? Groups.Length : order,
				};
				root.Add(group);
			}
			if (group.GetByKey(def.Key) != null)
				throw new InvalidOperationException("event registered twice: " + def.Group + "." + def.Key);
			var category = new CategorySetting(def.Key, def.LabelKey, localizationKey: def.LabelKey);
			var enabled = new BoolSetting("enabled", "events.setting.enabled", def.DefaultOn, "events.setting.enabled");
			category.Add(enabled);
			group.Add(category);
			return enabled;
		}

		/// <summary>Add a further setting of one event, beside its switch. The saved path is
		/// <c>events.&lt;group&gt;.&lt;event&gt;.&lt;key&gt;</c>.</summary>
		public static T AddOption<T>(EventDef def, T setting) where T : Setting {
			var category = ModSettings.GetCategory(RootKey + "." + def.Group + "." + def.Key)
				?? throw new InvalidOperationException("no such event: " + def.Group + "." + def.Key);
			category.Add(setting);
			return setting;
		}

		/// <summary>A count of things the game names. With the game's own plural ("3 Beavers"),
		/// the count goes before it; the game has no plural for most of its names, and those are
		/// "Clay Deposit x3". One alone is its bare name. Every count of things the events name
		/// goes through here, so a language can be given its own forms in one place.</summary>
		public static string Counted(int count, string name, string plural = null) {
			if (count == 1) return name;
			return string.IsNullOrEmpty(plural)
				? Loc.T("events.times", new { name, count })
				: Loc.T("events.count_of", new { count, name = plural });
		}
	}
}
