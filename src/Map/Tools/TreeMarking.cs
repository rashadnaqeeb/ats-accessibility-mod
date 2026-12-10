using System.Collections.Generic;
using Eremite;
using Eremite.MapObjects;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ATSAccessibility.Map.Tools {
	/// <summary>
	/// Marking trees for the woodcutters, and taking marks off.
	///
	/// The game's own tool is a brush dragged over the forest with the mouse held, which marks
	/// each tree under it with <c>NaturalResource.Mark()</c> or <c>Unmark()</c>. There is nothing
	/// to press, so the mod chooses the trees with the cursor and makes those same two calls.
	///
	/// X on a tree flips its mark. Enter on a tree starts a selection: marking from an unmarked
	/// tree, unmarking from a marked one.
	/// </summary>
	internal static class TreeMarking {
		public const string ToggleKey = "settlement.tools.treemark";

		public static void RegisterInput() {
			SettlementMap.Keys.Register(ToggleKey, "maptools.bind.treemark", ToggleHere).AddBinding(Key.X);
		}

		public static void RegisterScreens() {
			SettlementMap.AddActivator(100, tile => {
				var tree = TreeAt(tile);
				if (tree == null) return false;
				SettlementMap.Modes.Enter(new TreeMarkMode(unmark: tree.IsMarked()));
				return true;
			});
			TileReadout.Add("maptools.treemark", TileReadout.Order.Prefix,
				tile => (SettlementMap.Modes.Current as TreeMarkMode)?.TilePrefix(tile));
		}

		/// <summary>The tree on a tile the player can see, or null.</summary>
		public static NaturalResource TreeAt(TileInfo tile) => tile == null || tile.Hidden ? null : tile.NaturalResource;

		public static NaturalResource TreeAt(Vector2Int position) => TreeAt(TileInfo.At(position));

		// X: flip the mark of the tree under the cursor.
		private static void ToggleHere() {
			var tree = TreeAt(SettlementMap.Cursor.Tile);
			if (tree == null) {
				MapToolsRegistration.Say(Loc.T("maptools.trees.none"));
				return;
			}
			if (tree.IsMarked()) {
				tree.Unmark();
				MapToolsRegistration.Say(Loc.T("maptools.trees.unmarked.one"));
			} else {
				tree.Mark();
				MapToolsRegistration.Say(Loc.T(tree.State.isGladeEdge ? "maptools.trees.marked.edge" : "maptools.trees.marked.one"));
			}
		}
	}

	/// <summary>
	/// Choosing trees to mark or to unmark. Rectangle first: Space on one corner, Space on the
	/// other, any tiles, and every tree between them that the mode applies to is selected. Then, or after Tab, tree
	/// by tree with Space. Enter applies the selection; with one corner set, the cursor is the other.
	/// Nothing in the game changes before Enter.
	/// </summary>
	internal sealed class TreeMarkMode: MapMode {
		private readonly bool _unmark;
		private readonly HashSet<Vector2Int> _selected = new HashSet<Vector2Int>();
		private bool _rectangle = true;
		private Vector2Int? _corner;
		private bool _edgeAsked; // the glade edge warning was spoken; the next Enter applies

		public TreeMarkMode(bool unmark) { _unmark = unmark; }

		public override void OnEnter()
			=> MapToolsRegistration.Say(Loc.T(_unmark ? "maptools.trees.mode.unmark" : "maptools.trees.mode.mark"));

		public override void OnLeave(MapModeEnd end) {
			if (end == MapModeEnd.Finished || end == MapModeEnd.Replaced) return;
			Tts.Speak(Loc.T("maptools.trees.cancelled"), interrupt: end == MapModeEnd.Cancelled);
		}

		public string TilePrefix(TileInfo tile) {
			if (_corner == tile.Position) return Loc.T("maptools.trees.prefix.corner");
			return _selected.Contains(tile.Position) ? Loc.T("maptools.trees.prefix.selected") : null;
		}

		public override bool OnKey(string actionKey) {
			switch (actionKey) {
				case ModeKeys.Place: _edgeAsked = false; Select(); return true;
				case ModeKeys.Finish: Apply(); return true;
				case ModeKeys.Toggle: _edgeAsked = false; SwitchKind(); return true;
				case ModeKeys.All:
					_edgeAsked = false;
					if (_unmark) SelectAllMarked();
					return true;
				// Not while trees are being chosen.
				case BuildTools.Move:
				case BuildTools.Destroy:
				case TreeMarking.ToggleKey:
					return true;
				default:
					_edgeAsked = false;
					return false;
			}
		}

		// Whether the mode applies to a tree: marking takes unmarked trees, unmarking marked ones.
		private bool Wanted(NaturalResource tree) => tree.IsMarked() == _unmark;

		private void Select() {
			var cursor = SettlementMap.Cursor.Position;
			// Either corner may be any tile, a selected tree too.
			if (_rectangle && _corner != null) {
				SelectRectangle(_corner.Value, cursor);
				return;
			}
			if (_selected.Remove(cursor)) {
				MapToolsRegistration.Say(Loc.T("maptools.trees.deselected"));
				return;
			}
			if (_rectangle) {
				_corner = cursor;
				MapToolsRegistration.Say(Loc.T("maptools.trees.corner"));
				return;
			}
			var tree = TreeMarking.TreeAt(cursor);
			if (tree == null) {
				MapToolsRegistration.Say(Loc.T("maptools.trees.none"));
				return;
			}
			if (!Wanted(tree)) {
				MapToolsRegistration.Say(Loc.T(_unmark ? "maptools.trees.notMarked" : "maptools.trees.alreadyMarked"));
				return;
			}
			_selected.Add(cursor);
			MapToolsRegistration.Say(Loc.T("maptools.trees.selected"));
		}

		private void SelectRectangle(Vector2Int a, Vector2Int b) {
			int count = 0;
			foreach (var position in Between(a, b))
				if (_selected.Add(position)) count++;
			_corner = null;
			_rectangle = false; // after a rectangle, single trees
			MapToolsRegistration.Say(count > 0
				? Loc.T("maptools.trees.rectangle.selected", new { count })
				: Loc.T("maptools.trees.rectangle.empty"));
		}

		// The trees of a rectangle that the mode applies to.
		private IEnumerable<Vector2Int> Between(Vector2Int a, Vector2Int b) {
			int minX = Mathf.Min(a.x, b.x), maxX = Mathf.Max(a.x, b.x);
			int minY = Mathf.Min(a.y, b.y), maxY = Mathf.Max(a.y, b.y);
			for (int x = minX; x <= maxX; x++) {
				for (int y = minY; y <= maxY; y++) {
					var position = new Vector2Int(x, y);
					var tree = TreeMarking.TreeAt(position);
					if (tree != null && Wanted(tree)) yield return position;
				}
			}
		}

		private void SwitchKind() {
			_rectangle = !_rectangle;
			_corner = null;
			MapToolsRegistration.Say(Loc.T(_rectangle ? "maptools.trees.kind.rectangle" : "maptools.trees.kind.single"));
		}

		private void SelectAllMarked() {
			int count = 0;
			foreach (var pair in GameMB.ResourcesService.NaturalResources) {
				var tree = TreeMarking.TreeAt(pair.Key);
				if (tree == null || !tree.IsMarked()) continue;
				_selected.Add(pair.Key);
				count++;
			}
			MapToolsRegistration.Say(count > 0
				? Loc.T("maptools.trees.all.selected", new { count })
				: Loc.T("maptools.trees.all.none"));
		}

		private void Apply() {
			// A rectangle still open ends at the cursor. It stays open behind the question about the
			// glade edge, so another corner can be chosen instead.
			var chosen = new HashSet<Vector2Int>(_selected);
			if (_corner != null) chosen.UnionWith(Between(_corner.Value, SettlementMap.Cursor.Position));
			if (chosen.Count == 0) {
				MapToolsRegistration.Say(Loc.T("maptools.trees.nothing"));
				return;
			}
			// Cutting a tree on a glade's edge opens the glade: ask once before marking any.
			if (!_unmark && !_edgeAsked) {
				int edge = 0;
				foreach (var position in chosen) {
					var tree = TreeMarking.TreeAt(position);
					if (tree != null && tree.State.isGladeEdge) edge++;
				}
				if (edge > 0) {
					_edgeAsked = true;
					MapToolsRegistration.Say(Localization.Plurals.Text("maptools.trees.edge", edge, new { count = edge, key = Input.InputManager.KeyOf(ModeKeys.Finish) }));
					return;
				}
			}
			int count = 0;
			foreach (var position in chosen) {
				var tree = TreeMarking.TreeAt(position);
				if (tree == null || !Wanted(tree)) continue; // cut or changed since it was selected
				if (_unmark) tree.Unmark(); else tree.Mark();
				count++;
			}
			MapToolsRegistration.Say(Localization.Plurals.Text(_unmark ? "maptools.trees.unmarked.count" : "maptools.trees.marked.count", count, new { count }));
			SettlementMap.Modes.Leave(this);
		}
	}
}
