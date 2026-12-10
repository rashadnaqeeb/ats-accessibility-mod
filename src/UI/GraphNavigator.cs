using System;
using System.Collections.Generic;
using ATSAccessibility.Input;
using ATSAccessibility.UI.Graph;

namespace ATSAccessibility.UI {
	/// <summary>
	/// The graph-based navigator: runs every screen on the key-graph core (<see cref="KeyGraph"/>), with
	/// pull-based diffing: the graph is rebuilt per operation and per frame, focus is reconciled by
	/// identity, and a focus change is announced exactly once no matter what caused it (input, a screen
	/// moving focus, a content rebuild, or the game replacing the object under focus).
	///
	/// The keys every menu shares: arrows move (Left and Right also expand, collapse and move in and
	/// out of trees), Tab and Shift+Tab move between stops, Enter presses (and flips a toggle),
	/// Backspace is the right click, Space reads the details, Left and Right adjust (with Shift a
	/// large step), Home and End jump, letters run the type-ahead, Escape goes back. Left and Right
	/// adjust any node that has an adjust behaviour, before any navigation, so screens keep such a
	/// node out of tables.
	/// </summary>
	public sealed class GraphNavigator: Navigator {
		// One GraphState per LIVE screen (focus cursor, per-stop memory, tree expansion): a screen
		// covered by another (a tooltip reader, a dropdown submenu, any higher layer) keeps its state
		// and restores exactly where you were when focus returns; a POPPED screen's state is dropped
		// (ScreenClosed), so reopening starts fresh.
		private readonly Dictionary<Screens.Screen, GraphState> _states =
			new Dictionary<Screens.Screen, GraphState>();
		private GraphState _state = new GraphState();
		private KeyGraph _graph;

		// The differ's memory: the node identity (and its render node, for context diffing) last spoken.
		private ControlId _lastSpokenKey;
		private GraphNode _lastSpokenNode;

		// A FocusNode request: applied by EnsureFocus at the next render that has content, or dropped
		// when its node is not in that render.
		private ControlId _pendingFocus;

		// The node of a quiet FocusNode request: the next landing, when it is there, is not spoken.
		private ControlId _quietLanding;

		public GraphNavigator() {
			_search.OnNoMatch = text => Speak(Loc.T("common.search.no_match", new { text }), interrupt: true);
			// The graph core reports the failures it contains (a throwing label, a duplicate id) here.
			// Navigation.Reset replaces the navigator, and with it this hook, on every module load.
			GraphErrors.OnError = message => LogOnce(Screen, message);
			GraphBuilder.UnnamedListRole = () => Loc.T("common.role.list");
		}

		// ---- failure containment: a screen that throws reads as empty (or loses one part) instead of
		// aborting the module tick. Each distinct failure is logged once per screen, not every frame.
		private readonly HashSet<string> _loggedErrors = new HashSet<string>();
		private const int MaxLoggedErrors = 256; // a fault whose message varies cannot grow this forever

		private void LogOnce(Screens.Screen screen, string message, Exception full = null) {
			string key;
			try {
				key = screen?.Key ?? "no screen";
			} catch {
				key = screen.GetType().Name;
			}
			if (_loggedErrors.Count >= MaxLoggedErrors || !_loggedErrors.Add(key + "|" + message)) return;
			Main.Log?.Error("[nav] " + key + ": " + (full != null ? message + "\n" + full : message));
		}


		/// <summary>Focus = a focused NODE.</summary>
		public override bool HasFocus => _graph?.CurrentNode != null;

		public override void Attach(Screens.Screen screen) {
			bool same = ReferenceEquals(screen, Screen);
			// Leaving a screen that stays alive: remember what was last read on it, so that coming
			// back to the same control reads that control alone and not its whole path again.
			if (!same && Screen != null && _lastSpokenKey != null && _states.ContainsKey(Screen)) {
				_spokenOn[Screen] = _lastSpokenKey;
				if (_pressedHere != null) _pressedOn[Screen] = _pressedHere; else _pressedOn.Remove(Screen);
			}
			Screen = screen;
			ClearSearch(announce: false);
			if (!same) {
				// Swap to this screen's own state (creating it on first attach). The differ memory
				// resets so the (possibly restored) landing announces itself on return.
				if (screen != null) {
					if (!_states.TryGetValue(screen, out _state)) {
						_state = new GraphState();
						_states[screen] = _state;
					}
				} else {
					_state = new GraphState();
				}
				_lastSpokenKey = null;
				_lastSpokenNode = null;
				_returnKey = null;
				_returnPressed = null;
				_returnHoldUntil = -1;
				_pressedHere = null;
				if (screen != null) {
					_spokenOn.TryGetValue(screen, out _returnKey);
					_pressedOn.TryGetValue(screen, out _returnPressed);
				}
				_pendingFocus = null;
				_pendingStop = null;
				_live.Rebaseline();
			}
			_graph = screen != null ? new KeyGraph(() => BuildRender(screen), _state) {
				RenderAll = () => BuildRender(screen, openAll: true),
				Wraps = () => CoreSettings.MenuWrap,
			} : null;
			// A screen whose focus is remembered (focus coming back to it from a popup or a child
			// screen) must have its focused node at once: the next key reads it, and HasFocus is
			// asked before the next idle render is due. So render now, and let the next EnsureFocus
			// render too rather than wait out the idle throttle.
			_renderDue = true;
			if (_graph != null && _state.CurKey != null) _graph.Rerender();
		}

		public override void ScreenClosed(Screens.Screen screen) {
			if (screen == null) return;
			_states.Remove(screen);
			_spokenOn.Remove(screen);
			_pressedOn.Remove(screen);
		}

		// Per live screen, the control last read on it before focus went to another screen; and, for
		// the screen just attached, that control (null when the screen is new).
		private readonly Dictionary<Screens.Screen, ControlId> _spokenOn = new Dictionary<Screens.Screen, ControlId>();
		private ControlId _returnKey;

		// The control last pressed on the focused screen; per live screen, the one pressed before
		// focus went elsewhere; and for the screen just attached, that control. A button the player
		// pressed to open something over the screen, which the game greyed out meanwhile, is read on
		// return without "disabled": that is the press's own doing.
		private ControlId _pressedHere;

		// The control last pressed with Enter or Backspace, and when. One that goes away with the
		// press has often opened a screen that is a moment in coming (a tutorial topic and the
		// encyclopedia): what the focus falls to is not read until that screen had time to show, or
		// the player would hear it in front of the screen they asked for.
		private ControlId _acted;
		private float _actedAt;
		private const float ScreenWait = 0.1f;

		private void Acted(ControlId id) {
			_acted = id;
			_actedAt = UnityEngine.Time.unscaledTime;
		}

		private bool AwaitingScreen => _acted != null && _acted.Equals(_lastSpokenKey) && UnityEngine.Time.unscaledTime - _actedAt < ScreenWait
			&& !_graph.Current.Nodes.ContainsKey(_acted);
		private readonly Dictionary<Screens.Screen, ControlId> _pressedOn = new Dictionary<Screens.Screen, ControlId>();
		private ControlId _returnPressed;
		private const int ReturnHoldFrames = 3;
		private int _returnHoldUntil = -1;

		public override void FocusNode(ControlId id, bool quiet = false) {
			if (id == null) return;
			_pendingFocus = id;
			_quietLanding = quiet ? id : null;
		}

		// Idle-rebuild throttle (see EnsureFocus): full immediate-mode rebuilds only every so often.
		private float _lastIdleRender = float.MinValue;
		// Set by Attach: the next EnsureFocus renders and announces whatever the idle throttle says.
		private bool _renderDue = true;
		// Seconds. A rebuild of a big screen (the settlement HUD) makes a few hundred KB of garbage,
		// and the collections that garbage brings are the mod's worst stutters: at 0.1 seconds the HUD
		// alone forced one every few seconds. Structure changes the player did not make are heard
		// up to this late; a key press rebuilds at once.
		private const float IdleRenderEvery = 0.5f;

		// A FocusStop request, applied by EnsureFocus at the next render that has content, like
		// _pendingFocus: it resolves to the stop's landing node (remembered, else selected, else first)
		// at that time, so it works when the caller can't know the node keys (a wizard page whose
		// content varies per step). Dropped when the stop has no node in that render.
		private object _pendingStop;

		public override void FocusStop(object stopKey) {
			_pendingStop = stopKey;
		}

		public override bool SecondaryRepeats => (_search.IsSearchActive && SearchFresh) || _graph?.CurrentNode?.Vtable?.SecondaryRepeats == true;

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

		/// <summary>The game object behind the focused node, or null when it has none (a line the
		/// screen composed, a mod menu).</summary>
		internal UnityEngine.Component FocusedControl => FocusMode.Active ? _graph?.CurrentNode?.Id.Reference as UnityEngine.Component : null;

		/// <summary>The live render and focused node id (dev inspection).</summary>
		internal GraphRender CurrentRender => _graph?.Current;
		internal ControlId FocusedNodeId => _graph?.CurrentNode?.Id;

		/// <summary>The groups focus is inside, the nearest first.</summary>
		internal IEnumerable<ControlId> FocusedGroups {
			get {
				for (var group = _graph?.CurrentNode?.Parent; group != null; group = group.Parent) yield return group.Id;
			}
		}

		/// <summary>The Tab stop focus is in, or null.</summary>
		internal object FocusedStop => _graph?.CurrentNode?.StopKey;

		/// <summary>The focused screen's graph built fresh, without reconciling focus or touching any
		/// navigation state: the dev server's /graph dump. Null with no screen.</summary>
		internal GraphRender PeekRender() => Screen != null ? BuildRender(Screen) : null;

		/// <summary>The focused node id in the persistent cursor (null when nothing is focused).</summary>
		internal ControlId CursorId => _state?.CurKey;

		// Screens declare fresh from live game state on every render (immediate mode). A build that
		// throws gives no render: the screen reads as empty until its build succeeds again.
		// A build that throws gives nothing for a moment (a view caught half filled in). One that keeps
		// throwing would leave the whole screen silent and its keys dead, so after half a second the
		// screen shows what it declared before the throw. While builds fail, they run at the idle pace.
		private const float SalvageAfter = 0.5f;
		private float _failingSince = -1f;
		private bool BuildFailing => _failingSince >= 0f;

		// Whether groups are submenus and not a tree (the player's setting).
		private static bool Submenus => GraphAnnouncer.SubmenuText != null;

		private GraphRender BuildRender(Screens.Screen screen, bool forSearch = false, bool openAll = false) {
			var b = new GraphBuilder(_state.Expanded) { ForSearch = forSearch, OpenAll = openAll }; // groups consult the persistent expansion set
			try {
				screen.Build(b);
				var render = b.Build();
				_failingSince = -1f;
				return render;
			} catch (Exception e) {
				LogOnce(screen, "build threw: " + GraphErrors.Brief(e), e);
				float now = UnityEngine.Time.unscaledTime;
				if (_failingSince < 0f) _failingSince = now;
				if (now - _failingSince < SalvageAfter) return null;
				try {
					return b.Salvage();
				} catch (Exception again) {
					LogOnce(screen, "salvage threw: " + again.Message);
					return null;
				}
			}
		}

		public override void Blur() {
			_state.CurKey = null;
			_state.Forget();
			_lastSpokenKey = null;
			_lastSpokenNode = null;
			_pendingFocus = null;
			_pendingStop = null;
			_live.Rebaseline();
		}

		// The node a stop is entered at. A window keeps the player's place in each of its stops while it
		// is open, as the game keeps its scrolled lists. The lists around a map are not a window the
		// player has open: each is entered at its top, with its groups closed.
		private GraphNode Enter(object stopKey) {
			if (Screen != null && Screen.StartUnfocused) {
				_state.Expanded.Clear();
				if (!_graph.Rerender()) return null;
				_state.StopMemory.Clear();
			}
			return KeyGraph.StopLanding(_graph.Current, _state, stopKey);
		}

		/// <summary>The per-frame pull: rebuild + reconcile, establish initial focus when content appears,
		/// apply pending focus requests, and announce any focus-identity change exactly once, whatever
		/// caused it.</summary>
		public override void EnsureFocus() {
			if (Screen == null || _graph == null) return;

			// Throttle the IDLE rebuild: every input path rerenders on its own before acting, so this
			// per-frame pull only needs to catch content appearing, external focus drift, and live-state
			// flips, none of which need 60Hz. A full screen.Build each frame costs milliseconds and
			// garbage-collector churn on big tables. On throttled frames
			// still watch the focused node's live parts against the cached render (closures read live
			// game state, so value flips are caught at full rate; only structure lags, by IdleRenderEvery).
			bool asked = _pendingFocus != null || _pendingStop != null;
			bool mustRender = _renderDue || (!BuildFailing && (_state.CurKey == null || _pendingFocus != null || _pendingStop != null));
			_renderDue = false;
			float now = UnityEngine.Time.unscaledTime;
			if (!mustRender && now - _lastIdleRender < IdleRenderEvery) {
				var cached = _graph.CurrentNode;
				if (cached != null) WatchLive(cached);
				return;
			}
			_lastIdleRender = now;

			if (_state.CurKey == null && _pendingFocus == null && _pendingStop == null) {
				// Unfocused screens (the map has the keyboard) stay unfocused until Tab seats a cursor.
				if (Screen.StartUnfocused) return;
				if (!_graph.Rerender()) return; // no content yet — Reconcile will seat the start node once there is
				// Declared initial landing (a wizard's page content): seat the stop's landing node
				// (remembered → selected member → first), BEFORE the differ announces below.
				var stop = Screen.InitialFocusStop;
				if (stop != null) {
					var land = KeyGraph.StopLanding(_graph.Current, _graph.State, stop);
					if (land != null) _graph.Focus(land.Id);
				}
			} else {
				// A request made while nothing is focused (a map key that enters the HUD at a named
				// stop): rerendering seats the start node as a side effect, so a request whose target
				// is not there must put an unfocused screen back as it was.
				bool wasUnfocused = _state.CurKey == null;
				bool landed = !wasUnfocused;
				if (!_graph.Rerender()) return; // nothing focusable this frame — retry
				if (_pendingFocus != null) {
					// Applied once, on this render: a target that is not in it is dropped rather than
					// re-seated every frame. The landing is announced by the differ below.
					if (_graph.Current.Nodes.ContainsKey(_pendingFocus))
						landed |= _graph.Focus(_pendingFocus);
					_pendingFocus = null;
				}
				if (_pendingStop != null) {
					var land = Enter(_pendingStop);
					if (land != null) landed |= _graph.Focus(land.Id);
					_pendingStop = null; // announce rides the normal differ below
				}
				if (!landed && Screen.StartUnfocused) { Blur(); return; }
			}

			var node = _graph.CurrentNode;
			if (node == null) return;
			if (!asked && AwaitingScreen) {
				_renderDue = true; // look again next frame, not at the idle pace
				return;
			}

			// On a map, a Tab stop that emptied under the focus (the last order handed in) gives the
			// keyboard back to the map. Focus never drifts into another stop by itself.
			if (Screen.StartUnfocused && !asked && _lastSpokenNode != null && !_lastSpokenKey.Equals(node.Id)
				&& !Equals(_lastSpokenNode.StopKey, node.StopKey) && !HasStop(_lastSpokenNode.StopKey)) {
				Blur();
				Screen.OnStopGone();
				return;
			}

			if (_lastSpokenKey == null || !_lastSpokenKey.Equals(node.Id)) {
				// Queued (not interrupting): landings follow the screen name / preceding feedback.
				// Focus back on the control it left (a child screen or a popup over this screen
				// closed): that control alone. Its list, group and tab were read on the way in.
				bool returned = _lastSpokenNode == null && _returnKey != null && _returnKey.Equals(node.Id);
				bool pressedIt = returned && _returnPressed != null && _returnPressed.Equals(node.Id);
				// The control the player pressed to open what just closed (a worker slot and its
				// species ring): the game may still be filling it in with the result of the choice.
				// Read it a few frames later, once, so the player hears the result and not what was
				// there before.
				if (pressedIt) {
					int frame = UnityEngine.Time.frameCount;
					if (_returnHoldUntil < 0) _returnHoldUntil = frame + ReturnHoldFrames;
					if (frame < _returnHoldUntil) {
						_renderDue = true; // look again next frame, not at the idle pace
						return;
					}
				}
				_returnHoldUntil = -1;
				bool quiet = _quietLanding != null && _quietLanding.Equals(node.Id);
				_quietLanding = null;
				if (FocusMode.Active && !quiet) Speak(returned
					? GraphAnnouncer.LeafText(node, pressedIt ? AnnouncementKinds.Enabled : null)
					: ComposeMove(_lastSpokenNode, node, entry: _lastSpokenNode == null));
				if (pressedIt) {
					_live.Activated(node.Id, UnityEngine.Time.unscaledTime); // nor right after it
					_live.Rebaseline(); // what changed while held has just been read
				}
				_returnKey = null;
				_lastSpokenKey = node.Id;
				_lastSpokenNode = node;
			}

			WatchLive(node);
		}

		private bool HasStop(object stopKey) {
			foreach (var n in _graph.Current.Order)
				if (Equals(n.StopKey, stopKey)) return true;
			return false;
		}

		// ---- live announcements: watch the FOCUSED node's Live parts and speak a part when its value
		// changes (an async toggle settling, the game flipping a state) — state feedback in the
		// architecture instead of per-element watcher machinery. Baselines silently whenever focus lands
		// on a new identity (the focus announcement already spoke the initial state).
		private readonly LiveWatch _live = new LiveWatch();

		private void WatchLive(GraphNode node) {
			var changed = _live.Poll(node, UnityEngine.Time.unscaledTime);
			if (changed == null || !FocusMode.Active) return;
			foreach (var text in changed) Speak(text, interrupt: false);
		}

		// ---- input ----

		public override bool OnInputJustPressed(InputAction action) {
			// A remembered focus with no render behind it yet (a build that failed at attach): try
			// again now, so the key acts on the focused node instead of falling through.
			if (_graph != null && _graph.Current == null && _state.CurKey != null) _graph.Rerender();
			if (_search.IsSearchActive && !SearchFresh)
				ClearSearch(announce: false); // the player stopped searching a while ago
			if (_search.IsSearchActive) {
				if (_searchFocusId != null && !_searchFocusId.Equals(_graph?.CurrentNode?.Id))
					ClearSearch(announce: false); // focus moved under us → results are stale
				else if (action.Key == "ui.secondary") {
					// Backspace edits the search while it is live, and never right-clicks.
					SearchBackspace();
					return true;
				}
				else if (action.Key == "ui.home" && _search.ResultCount > 0) {
					SearchKeyNow(); _search.JumpToFirstResult();
					return true;
				} else if (action.Key == "ui.end" && _search.ResultCount > 0) {
					SearchKeyNow(); _search.JumpToLastResult();
					return true;
				}
#if DEBUG
				else if (InputManager.Injecting && InjectedSearchKey(action)) return true;
#endif
				else if (FiredFromSearchKey(action, arrows: _search.ResultCount > 0, space: SpaceTypes)) return true; // reserved key: TickTypeahead owns it
				else ClearSearch(announce: false);
			}

			switch (action.Key) {
				case "ui.up": return Arrow(NavDirection.Up);
				case "ui.down": return Arrow(NavDirection.Down);
				case "ui.left": return Arrow(NavDirection.Left);
				case "ui.right": return Arrow(NavDirection.Right);
				case "ui.next": return Tab(1);
				case "ui.prev": return Tab(-1);
				case "ui.home": return JumpEdge(first: true);
				case "ui.end": return JumpEdge(first: false);
				case "ui.top": return JumpTop(first: true);
				case "ui.bottom": return JumpTop(first: false);
				case "ui.moveUp": return Move(-1);
				case "ui.moveDown": return Move(1);
				// Region jumps consume only when the focused node is IN a region (a table); elsewhere
				// Ctrl+arrows fall through to the screen's other categories.
				// Inside a submenu they go from submenu to submenu.
				case "ui.regionPrev" when InSubmenu: return StepSubmenu(-1);
				case "ui.regionNext" when InSubmenu: return StepSubmenu(1);
				case "ui.regionPrev": return _graph?.CurrentNode?.RegionKey != null && RegionJump(-1);
				case "ui.regionNext": return _graph?.CurrentNode?.RegionKey != null && RegionJump(1);
				case "ui.activate":
					// Enter presses; on a toggle the node's own activation flips it. On a group that
					// has no activation of its own, Enter expands or collapses it.
					if (_graph?.CurrentNode == null) return false;
					if (!VtableActivate()) {
						if (Submenus && _graph.CurrentNode.Expandable) {
							Side(_graph.EnterSubmenu());
							return true;
						}
						switch (_graph.ToggleExpanded().Kind) {
							case KeyGraph.TreeMove.Expanded:
							case KeyGraph.TreeMove.Collapsed:
								SpeakFocusedState();
								break;
							case KeyGraph.TreeMove.EmptyGroup:
								Speak(Loc.T("common.nav.no_details"), interrupt: true);
								break;
							default:
								OnlyOption();
								break;
						}
					}
					return true;
				case "ui.secondary":
					if (_graph?.CurrentNode == null) return false;
					if (_graph.CurrentNode.Vtable.OnSecondary != null) {
						Acted(_graph.CurrentNode.Id);
						_live.Activated(_graph.CurrentNode.Id, UnityEngine.Time.unscaledTime);
						_graph.Secondary();
						// The same immediate feedback as after Enter: the node's line for this action,
						// or its state line.
						var after = _graph.CurrentNode?.Vtable;
						var line = after?.SecondaryText ?? after?.StateText;
						if (line != null) {
							Answered(_graph.CurrentNode, line());
						}
					}
					return true;
				case "ui.back":
					return Screen != null && Screen.InvokeAction(ActionIds.Back);
				case "ui.look":
					if (_graph?.CurrentNode == null) return false;
					Looks.Look.Say(LookThings(_graph.CurrentNode.Vtable));
					return true;
				case "ui.details":
					if (_graph?.CurrentNode == null) return false;
					if (_graph.CurrentNode.Vtable.OnDetails != null) {
						Tooltips.Details.OpenedFrom = _graph.CurrentNode.Vtable.Look?.Invoke();
						try { _graph.Details(); } finally { Tooltips.Details.OpenedFrom = null; }
					} else Speak(Loc.T("common.nav.no_details"), interrupt: true);
					return true;
				default:
					return false;
			}
		}

		// What the focused line is about, then what its screen is, then the screen that one is over.
		private IEnumerable<object> LookThings(NodeVtable node) {
			yield return node.Look != null ? node.Look() : Tooltips.Details.Behind(node.OnDetails);
			for (var screen = Screen; screen != null; screen = screen.ParentScreen) {
				foreach (object thing in screen.LookThings) yield return thing;
				if (screen.LooksStopHere) yield break;
			}
		}

		private static GraphDir ToDir(NavDirection dir) {
			switch (dir) {
				case NavDirection.Up: return GraphDir.Up;
				case NavDirection.Down: return GraphDir.Down;
				case NavDirection.Left: return GraphDir.Left;
				default: return GraphDir.Right;
			}
		}

		private bool Arrow(NavDirection dir) {
			var focusNode = _graph?.CurrentNode;
			if (focusNode == null) return false;

			// A focused node that adjusts (a slider, a number) takes Left and Right before any
			// navigation. Shift makes it a large step. Ctrl is a plain step with Ctrl held: where
			// the step clicks one of the game's buttons, the game reads the held key itself.
			if ((dir == NavDirection.Left || dir == NavDirection.Right) && KeyGraph.ArrowsAdjust(focusNode)) {
				var keyboard = UnityEngine.InputSystem.Keyboard.current;
				bool large = keyboard != null && keyboard.shiftKey.isPressed;
				if (VtableAdjust(dir == NavDirection.Right ? 1 : -1, large)) return true;
			}

			bool submenus = Submenus && _graph.HasSubmenus();
			if (submenus && (dir == NavDirection.Up || dir == NavDirection.Down)) {
				var step = _graph.StepOnLevel(dir == NavDirection.Down ? 1 : -1);
				if (step.Moved) AnnounceMove(step);
				return true;
			}

			// Edge-wired movement first (rows/grids/flattened tree rows all ride edges).
			var move = _graph.Move(ToDir(dir));
			if (!move.Moved) move = _graph.Wrap(ToDir(dir));
			if (move.Moved) { AnnounceMove(move); return true; }

			// At an edge. Left/Right get tree semantics: expand/collapse a group, descend into an
			// expanded one, ascend from a child — generic engine operations over Parent/Expandable.
			if (dir == NavDirection.Left || dir == NavDirection.Right) {
				bool right = dir == NavDirection.Right;
				if (Side(submenus ? right ? _graph.EnterSubmenu() : _graph.LeaveSubmenu()
					: right ? _graph.TreeRight() : _graph.TreeLeft())) return true;
			}

			// Nothing moved: consume edges inside trees; bubble from plain lists so an unfocused
			// screen's arrows fall through to the map.
			return KeyGraph.InTree(focusNode);
		}

		// Say what a step into or out of a group did. False when it did not apply here.
		private bool Side(KeyGraph.TreeResult tr) {
			switch (tr.Kind) {
				case KeyGraph.TreeMove.Expanded:
				case KeyGraph.TreeMove.Collapsed:
					SpeakFocusedState();
					return true;
				case KeyGraph.TreeMove.EmptyGroup:
					Speak(Loc.T("common.nav.no_details"), interrupt: true);
					return true;
				case KeyGraph.TreeMove.Descended:
				case KeyGraph.TreeMove.Ascended:
					AnnounceMove(tr.Move);
					return true;
				case KeyGraph.TreeMove.Leaf:
					return true; // inside a tree; nothing that way — consume
				default:
					return false;
			}
		}

		private bool InSubmenu => Submenus && KeyGraph.SubmenuOf(_graph?.CurrentNode) != null;

		private bool StepSubmenu(int dir) {
			var step = _graph.StepSubmenu(dir);
			if (step.Moved) AnnounceMove(step);
			return true;
		}

		// Speak the focused group's post-toggle state (its full readout includes expanded/collapsed) and
		// rebaseline the differ+live watch so the toggle isn't re-announced.
		private void SpeakFocusedState() {
			var node = _graph.CurrentNode;
			if (node == null) return;
			Speak(GraphAnnouncer.LeafText(node), interrupt: true);
			_lastSpokenKey = node.Id;
			_lastSpokenNode = node;
			_live.Rebaseline();
		}

		private bool Tab(int step) {
			// Snapshot BEFORE rerendering: Reconcile auto-seats a null cursor at the start node, and an
			// unfocused screen's Tab must enter at the first stop, not step from that phantom seat.
			bool wasUnfocused = _state.CurKey == null;
			if (_graph == null || !_graph.Rerender()) {
				// No focusable content: on an unfocused-capable screen Tab has nothing to enter.
				return false;
			}

			var stops = new List<object>();
			foreach (var n in _graph.Current.Order)
				if (n.StopKey != null && !stops.Contains(n.StopKey)) stops.Add(n.StopKey);
			if (stops.Count == 0) return false;

			var curNode = wasUnfocused ? null : _graph.CurrentNode;
			int idx = curNode != null ? stops.IndexOf(curNode.StopKey) : -1;

			if (idx < 0) {
				// Unfocused (the map has the keyboard): Tab enters at the first/last stop.
				return LandOnStop(stops[step >= 0 ? 0 : stops.Count - 1]);
			}

			int ni = idx + step;
			if (ni < 0 || ni >= stops.Count) {
				if (Screen != null && Screen.StartUnfocused) {
					Blur(); // truly unfocused: the keyboard goes back to the map
					if (!string.IsNullOrEmpty(Screen.ScreenName)) Speak(Screen.ScreenName, interrupt: true);
					return true;
				}
				// Nowhere else to go: the only stop stays where it is, silently.
				if (stops.Count == 1) return true;
				ni = ((ni % stops.Count) + stops.Count) % stops.Count;
			}
			return LandOnStop(stops[ni]);
		}

		// Land on a stop (Tab cycling).
		private bool LandOnStop(object stopKey) {
			// Remembered position → SELECTED member → first node (the shared StopLanding — so Tab
			// into a radio/tab group lands on the current pick, not the top).
			var land = Enter(stopKey);
			if (land == null || !_graph.Focus(land.Id)) return true;

			var node = _graph.CurrentNode;
			Controls.FocusShow.Moved(FocusedControl);
			Speak(ComposeMove(_lastSpokenNode, node, entry: false), interrupt: true);
			_lastSpokenKey = node.Id;
			_lastSpokenNode = node;
			return true;
		}

		// Ctrl+Home/End: the top or bottom of the whole menu, out of any group or submenu.
		private bool Move(int sign) {
			var move = _graph?.CurrentNode?.Vtable.OnMove;
			if (move == null) return false;
			_live.Activated(_graph.CurrentNode.Id, UnityEngine.Time.unscaledTime);
			move(sign);
			return true;
		}

		private bool JumpTop(bool first) {
			if (_graph?.CurrentNode == null) return false;
			var move = _graph.MoveToStopEdge(first, topLevel: Submenus);
			if (move.Moved) AnnounceMove(move);
			return true;
		}

		private bool JumpEdge(bool first) {
			var focusNode = _graph?.CurrentNode;
			if (focusNode == null) return false;

			if (Submenus && _graph.HasSubmenus()) {
				var edge = _graph.MoveToSubmenuEdge(first);
				if (edge.Moved) AnnounceMove(edge);
				return true;
			}

			// In a tree: first/last sibling at the current depth.
			if (KeyGraph.InTree(focusNode)) {
				var sib = _graph.MoveToSiblingEdge(first);
				if (sib.Moved) AnnounceMove(sib);
				return true;
			}

			// First/last along the vertical axis of the current structure.
			var move = _graph.MoveToEdge(first ? GraphDir.Up : GraphDir.Down);
			if (move.Moved) AnnounceMove(move);
			return true;
		}

		private bool RegionJump(int dir) {
			var result = _graph.MoveRegion(dir);
			if (!result.Moved) return true; // no region that way → consume
			AnnounceMove(result);
			return true;
		}


		private void AnnounceMove(MoveResult result) {
			var node = result.To;
			if (node == null) return;
			if (result.Wrapped) Controls.FocusShow.Wrapped();
			else Controls.FocusShow.Moved(FocusedControl);
			Speak(ComposeMove(result.From, node, entry: false, transitionLabel: result.TransitionLabel), interrupt: true);
			_lastSpokenKey = node.Id;
			_lastSpokenNode = node;
			PressOnArrival(node);
		}

		// A node that is pressed as the player moves onto it (a tab), after its name is said.
		private void PressOnArrival(GraphNode node) {
			var ask = node?.Vtable.PressOnFocus;
			if (ask == null || node.Vtable.OnActivate == null || !ask()) return;
			Controls.ControlNodes.Queued(() => Press(node));
		}

		// Speak a press's answer, and tell the live watch it was answered: the change was just said.
		private void Answered(GraphNode node, string text) {
			Speak(text, interrupt: true);
			_live.Rebaseline();
			if (node != null && !string.IsNullOrEmpty(text)) _live.Answered(node.Id, UnityEngine.Time.unscaledTime);
		}

		// Run the focused node's vtable activation; speak its StateText as immediate feedback when it
		// declares one, and rebaseline the live watch so the same change isn't spoken twice.
		private bool VtableActivate() {
			var node = _graph.CurrentNode;
			if (node?.Vtable.OnActivate == null) return false;
			_live.Activated(node.Id, UnityEngine.Time.unscaledTime); // a button disabling itself stays silent
			_pressedHere = node.Id;
			Acted(node.Id);
			_graph.Activate();
			node = _graph.CurrentNode;
			var st = node?.Vtable.StateText;
			if (st != null) {
				Answered(node, st());
			}
			return true;
		}

		// Enter on a line with nothing of its own to press: on a screen with a usual choice, make it; on
		// one with one thing to press, press it; on one with nothing to press at all, go back.
		private void OnlyOption() {
			if (Screen == null || Screen.StartUnfocused || !Screen.EnterDoesOnlyOption || _graph.Current == null) return;
			GraphNode only = null;
			var usual = Screen.DefaultOption;
			if (usual != null && _graph.Current.Nodes.TryGetValue(usual, out var option) && option.Vtable.OnActivate != null) {
				Press(option);
				return;
			}
			foreach (var n in _graph.Current.Order) {
				if (n.Vtable.OnActivate == null && n.Vtable.OnAdjust == null && n.Vtable.OnSecondary == null && !n.Expandable) continue;
				if (only != null) return;
				only = n;
			}
			if (only == null) Screen.InvokeAction(ActionIds.Back);
			else if (only.Vtable.OnActivate != null && !Screen.HasCloseBeside(only.Id)) Press(only);
		}

		private void Press(GraphNode node) {
			_live.Activated(node.Id, UnityEngine.Time.unscaledTime);
			_pressedHere = node.Id;
			node.Vtable.OnActivate();
		}

		private bool VtableAdjust(int sign, bool large) {
			var node = _graph.CurrentNode;
			if (node?.Vtable.OnAdjust == null) return false;
			Controls.ControlNodes.Step(() => _graph.TryAdjust(sign, large));
			node = _graph.CurrentNode;
			var st = node?.Vtable.StateText;
			if (st != null) {
				Answered(node, st());
			}
			return true;
		}

		// ---- composition (GraphAnnouncer: the path diff, plus the crossed edge's line) ----

		private string ComposeMove(GraphNode from, GraphNode to, bool entry, string transitionLabel = null) {
			GraphSheet.From = entry ? null : from;
			try {
				return GraphAnnouncer.Compose(entry ? null : from, to, transitionLabel);
			} finally {
				GraphSheet.From = null;
			}
		}


		// ---- type-ahead search (keys and speech here, matching in TypeAheadSearch; landing goes via the graph) ----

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

			var kb = UnityEngine.InputSystem.Keyboard.current;
			var typed = ATSAccessibility.Input.TypedText.Take();
			if (kb != null && (kb.ctrlKey.isPressed || kb.altKey.isPressed))
				return;

			bool shift = kb != null && kb.shiftKey.isPressed;
			if (_search.IsSearchActive && !shift) {
				if (kb != null && KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.Escape)) { ClearSearch(announce: true); return; }
				if (_search.ResultCount > 0 && TickResultArrows(kb)) return;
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
		private bool TickResultArrows(UnityEngine.InputSystem.Keyboard kb) {
			int dir = kb == null ? 0 : kb.upArrowKey.isPressed ? -1 : kb.downArrowKey.isPressed ? 1 : 0;
			if (dir == 0) {
				_searchHeldDir = 0;
				// Pressed and already up again: one step.
				if (kb == null) return false;
				if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.UpArrow)) dir = -1;
				else if (KeyTaps.Pressed(kb, UnityEngine.InputSystem.Key.DownArrow)) dir = 1;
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
	}
}
