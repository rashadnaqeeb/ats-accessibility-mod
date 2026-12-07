using System.Collections.Generic;
using ATSAccessibility.Screens;
using ATSAccessibility.Settings;
using ATSAccessibility.UI;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.Map.Scanner {
	/// <summary>
	/// The list of the player's own scanner categories for one map: a button to add one, then one
	/// button per category, which opens its editor. A child of whatever screen opened it.
	/// </summary>
	internal sealed class ScanCustomListScreen: Screen {
		private readonly MapScanner _scanner;

		public ScanCustomListScreen(MapScanner scanner) {
			_scanner = scanner;
		}

		public override string Key => "scanner.custom.list";
		public override string ScreenName => Loc.T("scanner.custom.title", new { map = _scanner.MapName });
		public override bool IsActive() => false; // only ever a child screen
		public override bool IsModWindow => true;

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => ParentScreen?.RemoveChild(this));
		}

		public override void Build(GraphBuilder b) {
			var favorites = _scanner.Favorites;
			b.AddItem(ControlId.Structural("scanner:custom:add"), GraphNodes.Button(() => Loc.T("scanner.custom.add"), () => {
				int id = 0;
				ModSettings.Batch(() => id = favorites.Add());
				PushChild(new ScanCustomEditScreen(_scanner, id));
			}));
			foreach (var group in favorites.Groups) {
				int id = group.Id;
				b.AddItem(ControlId.Structural("scanner:custom:group:" + id), GraphNodes.Button(
					() => favorites.Find(id)?.Name ?? "",
					() => PushChild(new ScanCustomEditScreen(_scanner, id))));
			}
		}
	}

	/// <summary>
	/// The editor of one custom category: its name, its keywords, a group per category of the map's
	/// taxonomy holding a toggle for the whole category and one per subcategory, and Delete.
	/// </summary>
	internal sealed class ScanCustomEditScreen: Screen {
		private readonly MapScanner _scanner;
		private readonly int _id;

		public ScanCustomEditScreen(MapScanner scanner, int id) {
			_scanner = scanner;
			_id = id;
		}

		public override string Key => "scanner.custom.edit";
		public override string ScreenName => _scanner.Favorites.Find(_id)?.Name;
		public override bool IsActive() => false; // only ever a child screen
		public override bool IsModWindow => true;

		public override IEnumerable<ElementAction> GetActions() {
			yield return new ElementAction(ActionIds.Back, Loc.Msg("common.action.close"), _ => Close());
		}

		private void Close() => ParentScreen?.RemoveChild(this);

		private static void Say(string text) => Tts.Speak(text, interrupt: true);

		public override void Build(GraphBuilder b) {
			var favorites = _scanner.Favorites;
			var group = favorites.Find(_id);
			if (group == null) return; // deleted under us
			var text = ScanText.Instance;

			b.AddItem(ControlId.Structural("scanner:custom:name"), GraphNodes.Button(
				() => Loc.T("scanner.custom.name", new { name = favorites.Find(_id)?.Name ?? "" }),
				() => ScanPromptScreen.Open(Loc.T("scanner.custom.name.prompt"), favorites.Find(_id)?.Name, name => {
					if (favorites.Rename(_id, name)) Say(Loc.T("scanner.custom.renamed", new { name = favorites.Find(_id)?.Name ?? "" }));
					else Say(Loc.T("scanner.custom.name.blank"));
				})));

			// Keywords: each is a subcategory matching every entry whose name matches it.
			var keywordsId = ControlId.Structural("scanner:custom:keywords");
			b.BeginGroup(keywordsId, GraphNodes.Group(() => Loc.T("scanner.custom.keywords")));
			b.AddItem(ControlId.Structural("scanner:custom:keyword:add"), GraphNodes.Button(
				() => Loc.T("scanner.custom.keyword.add"),
				() => ScanPromptScreen.Open(Loc.T("scanner.custom.keyword.add"), "", keyword => {
					var result = ScanFavorites.KeywordResult.Blank;
					ModSettings.Batch(() => result = favorites.AddKeyword(_id, keyword));
					switch (result) {
						case ScanFavorites.KeywordResult.Added: Say(Loc.T("scanner.custom.keyword.added")); break;
						case ScanFavorites.KeywordResult.Duplicate: Say(Loc.T("scanner.custom.keyword.duplicate")); break;
						default: Say(Loc.T("scanner.custom.name.blank")); break;
					}
				})));
			foreach (string keyword in new List<string>(group.Keywords)) {
				string word = keyword;
				b.AddItem(ControlId.Structural("scanner:custom:keyword:" + word.ToLowerInvariant()), GraphNodes.Button(
					() => Loc.T("scanner.custom.keyword.remove", new { keyword = word }),
					() => {
						bool removed = false;
						ModSettings.Batch(() => removed = favorites.RemoveKeyword(_id, word));
						if (removed) Say(Loc.T("scanner.custom.keyword.removed"));
					}));
			}
			b.EndGroup();

			foreach (var category in _scanner.Nav.Taxonomy.Categories) {
				string categoryKey = category.Key;
				var label = category.Label;
				b.BeginGroup(ControlId.Structural("scanner:custom:cat:" + categoryKey), GraphNodes.Group(() => label.Resolve(text)));
				b.AddItem(ControlId.Structural("scanner:custom:sel:" + categoryKey + ":all"), GraphNodes.Toggle(
					() => Loc.T("scanner.sub.all"),
					() => favorites.IsAll(_id, categoryKey),
					() => ModSettings.Batch(() => favorites.SetAll(_id, categoryKey, !favorites.IsAll(_id, categoryKey)))));
				foreach (var sub in category.Subcategories) {
					string subKey = sub.Key;
					var subLabel = sub.Label;
					b.AddItem(ControlId.Structural("scanner:custom:sel:" + categoryKey + ":" + subKey), GraphNodes.Toggle(
						() => subLabel.Resolve(text),
						() => favorites.IsSub(_id, categoryKey, subKey),
						() => ModSettings.Batch(() => favorites.SetSub(_id, categoryKey, subKey, !favorites.IsSub(_id, categoryKey, subKey)))));
				}
				b.EndGroup();
			}

			b.AddItem(ControlId.Structural("scanner:custom:delete"), GraphNodes.Button(() => Loc.T("scanner.custom.delete"), () => {
				ModSettings.Batch(() => favorites.Delete(_id));
				Close();
				Say(Loc.T("scanner.custom.deleted"));
			}));
		}
	}
}
