using System.Collections.Generic;
using System.Linq;
using ATSAccessibility.Settings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Screens.Mod {
	/// <summary>
	/// Putting settings back to their defaults. The question first names everything that would change,
	/// hidden settings included: those hold what the player made in an editor of its own (the
	/// scanner's custom categories), which is lost too.
	/// </summary>
	internal sealed class SettingsReset: ModScreen {
		private readonly string _what;
		private readonly IReadOnlyList<Setting> _roots;

		private SettingsReset(string what, IReadOnlyList<Setting> roots) {
			_what = what;
			_roots = roots;
		}

		/// <summary>Ask, then reset. <paramref name="what"/> names the part being reset.</summary>
		public static void Ask(string what, params Setting[] roots) {
			if (Changed(roots).Count == 0) {
				Tts.Speak(Loc.T("mod.reset.nothing", new { what }), interrupt: true);
				return;
			}
			ScreenManager.Current?.PushChild(new SettingsReset(what, roots));
		}

		/// <summary>The names of the settings under <paramref name="roots"/> that are not at their
		/// default, each with the categories it sits in.</summary>
		public static List<string> Changed(IEnumerable<Setting> roots) {
			var names = new List<string>();
			var list = roots.ToList();
			// With one root the question has already named it.
			foreach (var root in list) Collect(root, list.Count == 1 ? null : "", names);
			return names;
		}

		// path: the categories above, or null at a root that is not itself named.
		private static void Collect(Setting setting, string path, List<string> names) {
			if (!(setting is CategorySetting category)) {
				// A lone "enabled" switch goes by its category's name, as in the menu.
				if (!setting.IsDefault) names.Add(setting.Key == "enabled" && !string.IsNullOrEmpty(path) ? path : Join(path, setting.Label));
				return;
			}
			string inside = path == null ? "" : category.Inline ? path : Join(path, category.Label);
			foreach (var child in SettingNodes.Ordered(category)) Collect(child, inside, names);
		}

		private static IEnumerable<BindingSetting> Bindings(Setting setting)
			=> setting is BindingSetting b ? new[] { b }
				: (setting as CategorySetting)?.Children.SelectMany(Bindings) ?? Enumerable.Empty<BindingSetting>();

		private static string Join(string path, string name) => string.IsNullOrEmpty(path) ? name : path + ", " + name;

		public override string Key => "mod.reset";
		public override string ScreenName => Loc.T("mod.reset.title", new { what = _what });

		public override void Build(GraphBuilder b) {
			b.AddItem(ControlId.Structural("reset:list"), GraphNodes.Text(
				() => Loc.T("mod.reset.list", new { names = string.Join("; ", Changed(_roots)) })));
			b.AddItem(ControlId.Structural("reset:yes"), GraphNodes.Button(() => Loc.T("mod.reset.yes"), () => {
				ModSettings.Batch(() => {
					foreach (var root in _roots) root.ResetToDefault();
					KeyRebinding.TakeBack(_roots.SelectMany(Bindings));
				});
				Close();
				Tts.Speak(Loc.T("mod.reset.done", new { what = _what }), interrupt: true);
			}));
			b.AddItem(ControlId.Structural("reset:no"), GraphNodes.Button(() => Loc.T("mod.reset.no"), Close));
		}
	}
}
