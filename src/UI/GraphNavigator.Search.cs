using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI {
	// The navigator's type-ahead search: the keys and the speech. The matching is in TypeAheadSearch,
	// and a result is landed on through the graph, like any other move.
	public sealed partial class GraphNavigator {
		private readonly TypeAheadSearch _search = new TypeAheadSearch();
		private readonly List<GraphNode> _searchNodes = new List<GraphNode>(); // the focused stop's nodes
		private ControlId _searchFocusId; // where the last result landed (staleness check)
		private ATSAccessibility.Screens.Screen _lastTypeaheadScreen;
		private int _searchHeldDir;
		private float _searchRepeatIn;

		/// <summary>Whether typed characters go to the type-ahead now: focus mode is on and the navigator
		/// has a focused node on a screen that allows the search and does not capture raw input. The
		/// input layer reads this too: while it holds, bare letters and Space belong to the search
		/// and no category below UI fires on them (<see cref="InputManager.TypesCharacter"/>).</summary>
		public bool TypeaheadLive => Screen != null && !Screen.CapturesRawInput && Screen.AllowsTypeahead
			&& FocusMode.Active && _graph?.CurrentNode != null;

		/// <summary>A type-ahead search is under way: the next typed character belongs to it.</summary>
		// A search left alone for a while is over, even before the next key clears it: the keys it
		// held back (the question mark for help) are free again.
		public bool Searching => (_search.IsSearchActive || _search.HasBuffer) && SearchFresh;

		public override void TickTypeahead() {
			// The keys belong to someone else (a game text field, a mod text entry, a raw-capture
			// screen): the same stand-down the input dispatch observes, so typed letters never search.
			if (InputManager.StandingDown) {
				if (_search.IsSearchActive || _search.HasBuffer) ClearSearch(announce: false);
				return;
			}
			if (!TypeaheadLive) {
				if (_search.IsSearchActive || _search.HasBuffer) ClearSearch(announce: false);
				_lastTypeaheadScreen = Screen;
				return;
			}

			if (!ReferenceEquals(Screen, _lastTypeaheadScreen)) {
				_lastTypeaheadScreen = Screen;
				if (_search.IsSearchActive || _search.HasBuffer) ClearSearch(announce: false);
				return;
			}

			var typed = ATSAccessibility.Input.TypedText.Take();
			if (KeyState.Ctrl || KeyState.Alt)
				return;

			bool shift = KeyState.Shift;
			if (_search.IsSearchActive && !shift) {
				if (KeyState.Pressed(UnityEngine.InputSystem.Key.Escape)) { ClearSearch(announce: true); return; }
				if (_search.ResultCount > 0 && TickResultArrows()) return;
			} else {
				_searchHeldDir = 0;
			}

			if (string.IsNullOrEmpty(typed)) return;

			foreach (var ch in typed) {
				// A letter with Shift is a command key, never a search. Where Shift types another
				// letter altogether (Thai), it is typing.
				if (shift && char.ToUpperInvariant(ch) != char.ToLowerInvariant(ch)) continue;
				if (char.IsLetter(ch)) TypeChar(ch);
				else if (ch == ' ' && SpaceTypes) TypeChar(ch);
			}
		}

		// Held Up/Down step through the search results with the OS key repeat.
		private bool TickResultArrows() {
			int dir = KeyState.Down(UnityEngine.InputSystem.Key.UpArrow) ? -1 : KeyState.Down(UnityEngine.InputSystem.Key.DownArrow) ? 1 : 0;
			if (dir == 0) {
				_searchHeldDir = 0;
				// Pressed and already up again: one step.
				if (KeyState.Pressed(UnityEngine.InputSystem.Key.UpArrow)) dir = -1;
				else if (KeyState.Pressed(UnityEngine.InputSystem.Key.DownArrow)) dir = 1;
				else return false;
				SearchKeyNow(); _search.NavigateResults(dir);
				return true;
			}

			if (dir != _searchHeldDir) {
				_searchHeldDir = dir;
				_searchRepeatIn = ATSAccessibility.Input.OsKeyboard.InitialDelay;
				SearchKeyNow(); _search.NavigateResults(dir);
				return true;
			}

			_searchRepeatIn -= UnityEngine.Time.unscaledDeltaTime;
			if (_searchRepeatIn <= 0f) {
				_searchRepeatIn = ATSAccessibility.Input.OsKeyboard.RepeatInterval;
				SearchKeyNow(); _search.NavigateResults(dir);
			}
			return true;
		}

		// A key the type-ahead reads for itself while a search is live (letters, Escape, Space when
		// <paramref name="space"/>: only just after typing, and Up/Down when <paramref name="arrows"/>:
		// only while there are results to step through): the
		// action it is also bound to stands aside. Physical keys only; an injected press has no held
		// key, so OnInputJustPressed handles it directly.
		private static bool FiredFromSearchKey(InputAction action, bool arrows, bool space) {
			foreach (var b in action.Bindings) {
				if (!(b is KeyboardBinding kb) || kb.Ctrl || kb.Alt || kb.Shift || !(kb.Held() || kb.JustPressed())) continue;
				if (kb.Key >= UnityEngine.InputSystem.Key.A && kb.Key <= UnityEngine.InputSystem.Key.Z) return true;
				if ((space && kb.Key == UnityEngine.InputSystem.Key.Space) || kb.Key == UnityEngine.InputSystem.Key.Escape) return true;
				if (arrows && (kb.Key == UnityEngine.InputSystem.Key.UpArrow
					|| kb.Key == UnityEngine.InputSystem.Key.DownArrow)) return true;
			}
			return false;
		}

#if DEBUG
		// An injected press during a live search does what the physical key would: Up/Down step the
		// results, Escape clears the search, Space extends it.
		private bool InjectedSearchKey(InputAction action) {
			switch (action.Key) {
				case "ui.up": if (_search.ResultCount > 0) { SearchKeyNow(); _search.NavigateResults(-1); return true; } return false;
				case "ui.down": if (_search.ResultCount > 0) { SearchKeyNow(); _search.NavigateResults(1); return true; } return false;
				case "ui.back": ClearSearch(announce: true); return true;
				case "ui.details": if (SpaceTypes) { TypeChar(' '); return true; } return false;
				default: return false;
			}
		}
#endif

		private void TypeChar(char c) {
			// A search left alone for a while is over: this letter starts a new one.
			if (_search.HasBuffer && !SearchFresh) ClearSearch(announce: false);
			// A fresh search remembers the column you're on — every result lands there (row changes,
			// column doesn't). Captured before the first result moves focus to a primary.
			if (!_search.HasBuffer)
				_searchColumn = _graph?.CurrentNode?.Vtable?.Column ?? -1;
			RebuildSearchScope();
			if (_searchNodes.Count > 0) {
				_lastSearchKey = _lastTyped = UnityEngine.Time.unscaledTime;
				_search.AddChar(c);
				_search.Search(_searchNodes.Count, i => SearchTextOf(_searchNodes[i]), SearchFocusNodeResult);
			}
		}

		// The node's type-ahead text, STRIPPED of rich-text markup: node labels are raw game strings
		// (speech strips downstream in Tts, so markup is invisible there), and matching against raw
		// markup demoted marked-up titles out of the starts-with tier — "Load Game" in color tags
		// starts with '<', losing to a plain "DLC" substring match.
		private static string SearchTextOf(GraphNode n) {
			string t;
			if (n.Vtable.SearchText != null) {
				try {
					t = n.Vtable.SearchText();
				} catch (Exception e) {
					GraphErrors.Report("search text threw", e);
					t = null;
				}
			} else t = GraphAnnouncer.FirstPartText(n);
			return t == null ? null : TextUtil.StripRichText(t);
		}

		private void RebuildSearchScope() {
			_searchNodes.Clear();
			// The searchable scope is the focused node's Tab-stop. Tabular rows contribute ONE result
			// — the primary (metadata cells all match the row's name, so without this every row
			// appeared once per column and result-arrows stepped through cells, not rows).
			var node = _graph?.CurrentNode;
			if (node == null || _graph.Current == null) return;
			var render = _graph.Current;
			if (Submenus && _graph.HasSubmenus()) {
				foreach (var n in _graph.EveryLevel(node.StopKey))
					if (!n.Vtable.ExcludeFromSearch && n.Vtable.Column <= 0) _searchNodes.Add(n);
				return;
			}
			foreach (var n in render.Order)
				if (Equals(n.StopKey, node.StopKey) && n.Vtable.SearchInside && !n.Expanded) {
					render = BuildRender(Screen, forSearch: true) ?? render;
					break;
				}
			foreach (var n in render.Order)
				if (Equals(n.StopKey, node.StopKey) && !n.Vtable.ExcludeFromSearch && n.Vtable.Column <= 0)
					_searchNodes.Add(n);
		}

		// The tabular column focus was on when the search began: results land ON THE MATCHED ROW at
		// this column, so searching never yanks you out of the column you were scanning.
		private int _searchColumn = -1;

		private void SearchFocusNodeResult(int index) {
			if (index < 0 || index >= _searchNodes.Count) return;
			if (Submenus) {
				if (!_graph.FocusInSubmenu(_searchNodes[index], _searchColumn)) return;
			} else {
				OpenFor(_searchNodes[index]);
				if (!_graph.FocusAtColumn(_searchNodes[index].Id, _searchColumn)) return;
			}
			var node = _graph.CurrentNode;
			Controls.FocusShow.Moved(FocusedControl);
			// The group a result is in opens without a word: the player asked for the thing inside it.
			var from = _lastSpokenNode;
			for (var level = node.Parent; level != null; level = level.Parent)
				if (level.Vtable.SearchInside || (Submenus && level.Expandable)) {
					from = level;
					break;
				}
			Speak(ComposeMove(from, node, entry: false), interrupt: true);
			_lastSpokenKey = node.Id;
			_lastSpokenNode = node;
			_searchFocusId = node.Id; // the staleness check clears results if focus moves off this
			PressOnArrival(node);
		}

		// The groups a search opened to land inside them. The next result elsewhere closes them again,
		// so stepping through results leaves only the last one's groups open.
		private readonly List<ControlId> _searchOpened = new List<ControlId>();

		private void OpenFor(GraphNode result) {
			var around = new HashSet<ControlId>();
			for (var level = result.Parent; level != null; level = level.Parent)
				if (level.Vtable.SearchInside) around.Add(level.Id);
			_searchOpened.RemoveAll(group => !around.Contains(group) && _state.Expanded.Remove(group));
			foreach (var group in around)
				if (_state.Expanded.Add(group)) _searchOpened.Add(group);
		}

		private void ClearSearch(bool announce) {
			bool had = _search.IsSearchActive || _search.HasBuffer;
			_search.Clear();
			_searchNodes.Clear();
			_searchFocusId = null;
			_searchHeldDir = 0;
			_searchColumn = -1;
			_searchOpened.Clear();
			if (announce && had) Speak(Loc.T("common.search.cleared"), interrupt: true);
		}

		// How long after the last letter typed (or taken off) Backspace still edits the search. After
		// that the search is over, and Backspace is the right click again: a deliberate right click a
		// moment after a search lands is not swallowed.
		private const float SearchEditWindow = 2f;
		private float _lastSearchKey = -100f;
		private void SearchKeyNow() => _lastSearchKey = UnityEngine.Time.unscaledTime;
		private bool SearchFresh => UnityEngine.Time.unscaledTime - _lastSearchKey <= SearchEditWindow;

		// How long after the last letter typed (or taken off) Space still types a space into the
		// search. After that the search is over for Space, which reads the details again; Shift+I
		// reads them whatever the search.
		private const float SpaceWindow = 0.2f;
		private float _lastTyped = -100f;
		private bool SpaceTypes => _search.HasBuffer && UnityEngine.Time.unscaledTime - _lastTyped <= SpaceWindow;

		// Backspace in a live search: one letter fewer, searched again and the landing read; with
		// nothing left, the search ends and says so.
		private void SearchBackspace() {
			_lastSearchKey = _lastTyped = UnityEngine.Time.unscaledTime;
			if (!_search.Backspace()) {
				// The buffer is already empty here, so the search is ended and said over explicitly.
				ClearSearch(announce: false);
				Speak(Loc.T("common.search.cleared"), interrupt: true);
				return;
			}
			// Letters that matched nothing are still typed: say so again, focus stays on the hit.
			if (_search.HasUnmatched) {
				Speak(Loc.T("common.search.no_match", new { text = _search.Typed }), interrupt: true);
				return;
			}
			RebuildSearchScope();
			if (_searchNodes.Count == 0) { ClearSearch(announce: true); return; }
			_search.Search(_searchNodes.Count, i => SearchTextOf(_searchNodes[i]), SearchFocusNodeResult);
		}
	}
}
