using System;
using System.Collections.Generic;

namespace ATSAccessibility.UI.Graph
{
    /// <summary>
    /// Builds a <see cref="GraphRender"/>. Two construction styles, freely mixable in one build:
    ///
    /// <para><b>Menu mode</b> — rows of controls, wired automatically: left/right within a row, up/down
    /// between consecutive rows (two rows sharing a non-null row key get column navigation — up/down
    /// preserves the position instead of snapping to the first item). Items added outside an explicit
    /// row become single-item rows (a plain vertical menu).</para>
    ///
    /// <para><b>Raw mode</b> — <see cref="AddNode"/> + <see cref="Connect"/> for arbitrary topologies.</para>
    ///
    /// Orthogonal to both: <see cref="BeginStop"/> groups nodes into Tab-stops (arrows never cross a stop;
    /// Tab cycles them), <see cref="SetRegion"/> tags nodes with a region for Ctrl+arrow jumps, and the
    /// PARENT STACK builds the presentation hierarchy: <see cref="PushContext"/> pushes a non-focusable
    /// structural level ("Difficulty settings, list" — announced when focus enters from outside), while
    /// <see cref="BeginGroup"/> pushes a focusable, EXPANDABLE group header (a tree section) whose children
    /// only emit while it's expanded — expansion state lives in the persistent set the builder is
    /// constructed with (<see cref="GraphState.Expanded"/>), so screens hold no tree state of their own.
    /// Nesting recurses; a collapsed ancestor suppresses everything beneath it.
    /// </summary>
    public sealed class GraphBuilder
    {
        private readonly HashSet<ControlId> _expansion; // persistent expanded-group set (null = all explicit)

        public GraphBuilder(HashSet<ControlId> expansion = null) { _expansion = expansion; }

        private sealed class Row
        {
            public readonly List<GraphNode> Items = new List<GraphNode>();
            public object Key;
            public object StopKey;
        }

        private sealed class RawEdge
        {
            public ControlId From;
            public GraphDir Dir;
            public ControlId To;
            public string Label;
        }

        // Menu mode.
        private readonly List<Row> _rows = new List<Row>();
        private Row _currentRow;

        // Raw mode.
        private readonly List<GraphNode> _rawNodes = new List<GraphNode>();
        private readonly List<RawEdge> _rawEdges = new List<RawEdge>();

        // Every node in DECLARATION order regardless of mode — the render's node order (and so the
        // Tab-stop cycle) must interleave menu rows and raw nodes as the screen declared them, not
        // rows-then-raw (which would put a sheet's stop behind buttons declared after it).
        private readonly List<GraphNode> _declared = new List<GraphNode>();

        // The menu row each menu-mode node belongs to (null for raw nodes) — for stitching the
        // vertical gap where a stop mixes menu rows with raw content (a sheet below filter controls).
        private readonly Dictionary<GraphNode, Row> _rowOf = new Dictionary<GraphNode, Row>();

        // Shared.
        private readonly HashSet<ControlId> _ids = new HashSet<ControlId>();
        private ControlId _start;

        // Stop / region / parent state applied to nodes as they are added.
        private object _stopKey = AutoStopKey(0);
        private int _stopAuto = 1;
        private object _regionKey;

        // The parent stack: structural levels (PushContext) and group headers (BeginGroup). A frame whose
        // group is collapsed suppresses every declaration beneath it (the stack stays balanced regardless).
        private sealed class ParentFrame
        {
            public GraphNode Node;      // the parent node (non-focusable context, or the group header)
            public bool Suppressed;     // this frame's subtree is swallowed (collapsed, or under a collapsed ancestor)
        }

        private readonly List<ParentFrame> _parents = new List<ParentFrame>();

        private GraphNode CurrentParent => _parents.Count > 0 ? _parents[_parents.Count - 1].Node : null;
        private bool Suppressed => _parents.Count > 0 && _parents[_parents.Count - 1].Suppressed;

        private static object AutoStopKey(int index) => "stop#" + index;

        // ---- stops / regions ----

        /// <summary>Start a new Tab-stop; nodes added from here belong to it. <paramref name="key"/> must be
        /// stable across rebuilds (it keys the stop's remembered position); null auto-assigns by index,
        /// which is stable when the screen builds its stops in a fixed order.</summary>
        public GraphBuilder BeginStop(object key = null)
        {
            if (_currentRow != null) throw new InvalidOperationException("Cannot begin a stop inside an open row");
            _stopKey = key ?? AutoStopKey(_stopAuto);
            _stopAuto++;
            _regionKey = null; // regions are per-stop
            return this;
        }

        /// <summary>Tag nodes added from here with a region (Ctrl+arrow jump target) within the current
        /// stop; null clears. Region keys must be stable across rebuilds. Without one, a node's region is
        /// the heading it stands under (<see cref="PushContext"/>).</summary>
        public GraphBuilder SetRegion(object key)
        {
            _regionKey = key;
            return this;
        }

        /// <summary>Build what type-ahead searches: the groups marked <see cref="NodeVtable.SearchInside"/>
        /// count as expanded.</summary>
        public bool ForSearch;
        private readonly HashSet<ControlId> _searchOpen = new HashSet<ControlId>();

        /// <summary>Build every group open, to see what is on a level of submenus.</summary>
        public bool OpenAll;

        // ---- the parent stack: contexts + groups ----

        /// <summary>Push one NON-FOCUSABLE level of presentation hierarchy ("Difficulty settings",
        /// "list") onto nodes added from here — pure structure: never navigable, announced when focus
        /// enters from outside. The role word is a role-kind part, so the player's role setting
        /// governs it like any control's. Close with <see cref="PopContext"/>.</summary>
        /// <param name="hint">What the level is about: spoken after the control focus lands on.</param>
        public GraphBuilder PushContext(string label, string role = null, bool positions = true, Func<string> hint = null)
        {
            var parent = CurrentParent;
            var anns = new List<NodeAnnouncement> { new NodeAnnouncement(() => label, kind: AnnouncementKinds.Label) };
            if (!string.IsNullOrEmpty(role)) anns.Add(new NodeAnnouncement(() => role, kind: AnnouncementKinds.Role));
            if (hint != null) anns.Add(new NodeAnnouncement(hint, kind: AnnouncementKinds.Hint));
            var node = new GraphNode
            {
                // Stable synthetic identity so cross-render chain diffs match up — SCOPED BY THE STOP:
                // a purely label-pathed id collided for same-named contexts on different stops (two
                // lists both titled "Storage"), so the announcer's prefix diff thought focus never
                // left the first one and tabbing spoke just the bare item.
                Id = ControlId.Structural("ctx:" + _stopKey + ":" + (parent?.Id.StructuralKey ?? "") + "/" + label),
                Vtable = new NodeVtable { Announcements = anns },
                Parent = parent,
                Focusable = false,
                SuppressChildPositions = !positions,
            };
            _parents.Add(new ParentFrame { Node = node, Suppressed = Suppressed });
            return this;
        }

        /// <summary>A <see cref="PushContext"/> whose role word is the list's
        /// (<see cref="ListRole"/>) when two or more lines stand straight under it: a section that is
        /// sometimes one line and sometimes a list says "list" only when it is one.</summary>
        public GraphBuilder PushList(string label, Func<string> hint = null)
        {
            PushContext(label, null, positions: true, hint: hint);
            var context = CurrentParent;
            var role = ListRole;
            if (role != null)
            {
                _lists.Add(context);
                var parts = new List<NodeAnnouncement>(context.Vtable.Announcements);
                parts.Insert(1, new NodeAnnouncement(() => context.ListLines >= 2 ? role() : null, kind: AnnouncementKinds.Role));
                context.Vtable.Announcements = parts;
            }
            return this;
        }

        private readonly List<GraphNode> _lists = new List<GraphNode>();

        // How many lines stand straight under each list context.
        private void CountListLines()
        {
            if (_lists.Count == 0) return;
            foreach (var list in _lists) list.ListLines = 0;
            foreach (var n in _declared)
                if (n.Focusable && n.Parent != null && _lists.Contains(n.Parent)) n.Parent.ListLines++;
        }

        public GraphBuilder PopContext()
        {
            if (_parents.Count == 0) throw new InvalidOperationException("No context/group to pop");
            _parents.RemoveAt(_parents.Count - 1);
            return this;
        }

        /// <summary>
        /// Push a FOCUSABLE, expandable group header (a tree section): the header emits as a navigable
        /// node here, and the children declared before <see cref="EndGroup"/> emit only while the group is
        /// expanded (a collapsed ancestor suppresses the whole subtree — recursion just works). Expansion
        /// state: <paramref name="expanded"/> when given (a screen whose expansion lives in the game's
        /// view or its own set), else the persistent expansion set the builder was constructed with, else
        /// <paramref name="defaultExpanded"/>. The engine's tree operations (Right/Left) expand/collapse
        /// via the vtable's OnExpand/OnCollapse overrides when set, else by mutating the persistent set.
        /// </summary>
        public GraphBuilder BeginGroup(ControlId id, NodeVtable vtable, bool? expanded = null,
            bool defaultExpanded = false)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            if (_currentRow != null) throw new InvalidOperationException("Cannot begin a group inside an open row");
            // The header is made first so a duplicate id's numbered key is the one the expansion set
            // is consulted with (the engine expands and collapses by the header's id).
            GraphNode header = Suppressed ? null : MakeNode(id, vtable);
            var key = header?.Id ?? id;
            if (ForSearch && vtable.SearchInside) _searchOpen.Add(key);
            bool isExpanded = OpenAll || _searchOpen.Contains(key) || (expanded ?? (_expansion != null ? _expansion.Contains(key) : defaultExpanded));

            if (header != null)
            {
                header.Expandable = true;
                header.Expanded = isExpanded;
                var row = new Row { StopKey = _stopKey };
                row.Items.Add(header);
                _rows.Add(row);
                _rowOf[header] = row;
            }
            _parents.Add(new ParentFrame
            {
                // Suppressed subtree: keep chaining from the outer parent so the stack stays coherent.
                Node = header ?? CurrentParent,
                Suppressed = Suppressed || !isExpanded,
            });
            return this;
        }

        public GraphBuilder EndGroup() => PopContext();

        /// <summary>Whether a group id is expanded in the persistent set — for screens that must avoid
        /// even BUILDING a collapsed group's children (a lazy hierarchy whose child VMs materialize on
        /// first access). Groups with an explicit expanded: argument manage their own state instead.</summary>
        public bool IsExpanded(ControlId id) 
            => id != null && (OpenAll || _searchOpen.Contains(id) || (_expansion != null && _expansion.Contains(id)));

        /// <summary>Expand a group as if the player had, for a screen that starts inside one. Call it
        /// before the group is declared, and only once: the player may close it again.</summary>
        public void Open(ControlId id) => _expansion?.Add(id);

        /// <summary>Focus starts here when the graph has no prior position (defaults to the first node).</summary>
        public GraphBuilder SetStart(ControlId id)
        {
            _start = id;
            return this;
        }

        // ---- menu mode ----

        /// <summary>Open a horizontal row. Rows sharing a non-null <paramref name="rowKey"/> with the row
        /// above/below get column-preserving vertical navigation.</summary>
        public GraphBuilder StartRow(object rowKey = null)
        {
            if (_currentRow != null) throw new InvalidOperationException("Cannot start a row while another is open");
            _currentRow = new Row { Key = rowKey, StopKey = _stopKey };
            return this;
        }

        public GraphBuilder EndRow()
        {
            if (_currentRow == null) throw new InvalidOperationException("No row to end");
            // A row whose controls are all hidden this time declares nothing.
            if (_currentRow.Items.Count > 0) _rows.Add(_currentRow);
            _currentRow = null;
            return this;
        }

        /// <summary>Add a control — into the open row, or as its own single-item row. A no-op inside a
        /// collapsed group's subtree.</summary>
        public GraphBuilder AddItem(ControlId id, NodeVtable vtable)
        {
            if (Suppressed) return this;
            var node = MakeNode(id, vtable);
            if (_currentRow != null)
            {
                _currentRow.Items.Add(node);
                _rowOf[node] = _currentRow;
            }
            else
            {
                var row = new Row { StopKey = _stopKey };
                row.Items.Add(node);
                _rows.Add(row);
                _rowOf[node] = row;
            }
            return this;
        }

        // ---- raw mode ----

        /// <summary>Add a node with no automatic wiring (raw mode; wire with <see cref="Connect"/>).
        /// A no-op inside a collapsed group's subtree.</summary>
        public GraphBuilder AddNode(ControlId id, NodeVtable vtable)
        {
            if (Suppressed) return this;
            _rawNodes.Add(MakeNode(id, vtable));
            return this;
        }

        /// <summary>Directed edge <paramref name="from"/> → <paramref name="to"/>, with an optional spoken
        /// transition line ("lane change"). Edges to/from undeclared nodes are dropped at build.</summary>
        public GraphBuilder Connect(ControlId from, GraphDir dir, ControlId to, string label = null)
        {
            if (from == null || to == null)
                throw new ArgumentNullException(from == null ? nameof(from) : nameof(to));
            _rawEdges.Add(new RawEdge { From = from, Dir = dir, To = to, Label = label });
            return this;
        }

        // The nearest labelled level a node stands under, past any group it is in: its region when the
        // screen set none, so Ctrl+arrows jump between the headings of any list that has them.
        private object Heading()
        {
            for (var level = CurrentParent; level != null; level = level.Parent)
                if (!level.Focusable) return level.Id;
            return null;
        }

        private GraphNode MakeNode(ControlId id, NodeVtable vtable)
        {
            if (id == null) throw new ArgumentNullException(nameof(id));
            if (vtable == null || vtable.Announcements == null || vtable.Announcements.Count == 0)
                throw new ArgumentException("A control must have at least one announcement", nameof(vtable));
            var node = new GraphNode
            {
                Id = Unique(id),
                Vtable = vtable,
                Parent = CurrentParent,
                StopKey = _stopKey,
                RegionKey = _regionKey ?? Heading(),
            };
            _declared.Add(node);
            return node;
        }

        // The id a new node gets: its own, or for a colliding id a numbered one (the second
        // declaration "#2", the third "#3"), so a screen with a duplicate stays readable instead of
        // the whole build failing. The numbering follows declaration order, so it is the same every
        // rebuild and focus stays put. Each colliding id is reported once per build.
        private ControlId Unique(ControlId id)
        {
            if (_ids.Add(id)) return id;
            int n = _lastOrdinal.TryGetValue(id, out var last) ? last : 1;
            ControlId numbered;
            do
            {
                n++;
                numbered = id.WithOrdinal(n);
            } while (!_ids.Add(numbered));
            if (!_lastOrdinal.ContainsKey(id)) GraphErrors.Report("duplicate control id: " + id);
            _lastOrdinal[id] = n;
            return numbered;
        }

        // Per colliding id, the last ordinal handed out.
        private readonly Dictionary<ControlId, int> _lastOrdinal = new Dictionary<ControlId, int>();

        // ---- build ----

        /// <summary>Finalize into a render, or null when nothing was declared (treat as "closed").
        /// Menu rows and raw nodes/edges may coexist in one build (a screen mixing lists with a grid
        /// whose topology is computed): rows wire themselves; raw edges may reference any node.</summary>
        /// <summary>Finalize what was declared so far after a declaration threw partway: an open row
        /// is closed (dropped when empty) and the rest built as usual. Open contexts and groups need
        /// no closing. Null when nothing was declared.</summary>
        public GraphRender Salvage()
        {
            if (_currentRow != null)
            {
                if (_currentRow.Items.Count > 0) _rows.Add(_currentRow);
                _currentRow = null;
            }
            return Build();
        }

        public GraphRender Build()
        {
            if (_currentRow != null) throw new InvalidOperationException("Unclosed row - call EndRow()");
            if (_rawNodes.Count == 0 && _rows.Count == 0) return null;

            var render = new GraphRender();
            if (ListRole != null) ListUnnamedStops();
            CountListLines();
            foreach (var node in _declared) AddNodeTo(render, node);

            WireMenuEdges(render);
            foreach (var e in _rawEdges)
                if (render.Nodes.ContainsKey(e.From) && render.Nodes.ContainsKey(e.To))
                    render.Nodes[e.From].Transitions[e.Dir] = new Transition(e.To, e.Label);
            StitchModeBoundaries();

            render.StartKey = _start != null && render.Nodes.ContainsKey(_start)
                ? _start
                : render.Order[0].Id;
            StampPositions();
            return render;
        }

        // Where a stop mixes MENU rows with RAW content (search/sort/filter controls above a sheet),
        // the two wiring systems don't see each other: menu auto-wiring connects only menu rows, and
        // the raw content's explicit edges stop at its own borders — leaving a vertical gap arrows
        // can't cross. Stitch it: at each menu→raw boundary (declaration order, same stop), the menu
        // row's cells gain Down edges into the first raw node still missing an Up edge, and that node
        // gains the Up back; at raw→menu boundaries the reverse. Only MISSING edges are filled — the
        // raw content's own wiring is never overridden.
        private void StitchModeBoundaries()
        {
            var byStop = new Dictionary<object, List<GraphNode>>();
            var stops = new List<object>();
            foreach (var n in _declared)
            {
                if (!byStop.TryGetValue(n.StopKey, out var list))
                {
                    list = new List<GraphNode>();
                    byStop.Add(n.StopKey, list);
                    stops.Add(n.StopKey);
                }
                list.Add(n);
            }

            foreach (var stop in stops)
            {
                var nodes = byStop[stop];
                for (int i = 1; i < nodes.Count; i++)
                {
                    var prev = nodes[i - 1];
                    var cur = nodes[i];
                    bool prevMenu = _rowOf.ContainsKey(prev);
                    bool curMenu = _rowOf.ContainsKey(cur);
                    if (prevMenu == curMenu) continue; // same mode — its own wiring covers it

                    if (prevMenu) // menu row above raw content: row cells ↓ first raw node without an Up
                    {
                        if (cur.Transitions.ContainsKey(GraphDir.Up)) continue;
                        var row = _rowOf[prev];
                        foreach (var cell in row.Items)
                            if (!cell.Transitions.ContainsKey(GraphDir.Down))
                                cell.Transitions[GraphDir.Down] = new Transition(cur.Id);
                        cur.Transitions[GraphDir.Up] = new Transition(row.Items[0].Id);
                    }
                    else // raw content above a menu row: last raw node without a Down ↕ the row
                    {
                        var row = _rowOf[cur];
                        // The raw side's bottom = the latest raw node (walking back) missing a Down.
                        GraphNode bottom = null;
                        for (int j = i - 1; j >= 0 && !_rowOf.ContainsKey(nodes[j]); j--)
                            if (!nodes[j].Transitions.ContainsKey(GraphDir.Down)) { bottom = nodes[j]; break; }
                        if (bottom == null) continue;
                        bottom.Transitions[GraphDir.Down] = new Transition(row.Items[0].Id);
                        foreach (var cell in row.Items)
                            if (!cell.Transitions.ContainsKey(GraphDir.Up))
                                cell.Transitions[GraphDir.Up] = new Transition(bottom.Id);
                    }
                }
            }
        }

        // Auto-stamp "n of m" positions among the siblings sharing a (parent, stop): the vertical
        // list/tree level arrows actually traverse. A row of several items in such a list (a
        // blueprint and its encyclopedia button) counts as one line, its first item numbered and the
        // rest not; a row that stands alone (a bar of buttons) numbers its items within the row.
        // Raw/grid nodes get none. Announced only when m > 1 (a lone button reads no position).
        private void StampPositions()
        {
            var groups = new Dictionary<object, List<GraphNode>>();
            var keys = new List<object>();
            var bars = new List<Row>();
            var rowGroup = new Dictionary<Row, object>();
            foreach (var row in _rows)
            {
                var node = row.Items[0];
                if (node.Parent != null && node.Parent.SuppressChildPositions)
                {
                    if (row.Items.Count > 1) Stamp(row.Items);
                    continue;
                }
                var key = new KeyValuePair<GraphNode, object>(node.Parent, node.StopKey);
                if (!groups.TryGetValue(key, out var list))
                {
                    list = new List<GraphNode>();
                    groups.Add(key, list);
                    keys.Add(key);
                }
                list.Add(node);
                if (row.Items.Count > 1)
                {
                    bars.Add(row);
                    rowGroup[row] = key;
                }
            }
            foreach (var key in keys) Stamp(groups[key]);
            foreach (var row in bars)
                if (groups[rowGroup[row]].Count < 2) Stamp(row.Items);
        }

        private static void Stamp(List<GraphNode> siblings)
        {
            if (siblings.Count < 2) return;
            for (int i = 0; i < siblings.Count; i++)
            {
                siblings[i].PositionIndex = i + 1;
                siblings[i].PositionCount = siblings.Count;
            }
        }

        /// <summary>The role word said on entering a stop of several lines that no heading names
        /// ("list"), so Tab into it does not sound like a lone control. Set by the host; null leaves
        /// such stops as they are (the core has no strings of its own).</summary>
        public static Func<string> UnnamedListRole;

        /// <summary>This builder's <see cref="UnnamedListRole"/>.</summary>
        public Func<string> ListRole = UnnamedListRole;

        // A stop with two or more lines at its top and no heading anywhere in it: its top lines go
        // under a heading of no name that is only the role word.
        private void ListUnnamedStops()
        {
            var counts = new Dictionary<object, int>();
            var named = new HashSet<object>();
            foreach (var n in _declared)
            {
                if (UnderHeading(n)) { named.Add(n.StopKey); continue; }
                if (n.Parent == null && n.Focusable) counts[n.StopKey] = (counts.TryGetValue(n.StopKey, out int c) ? c : 0) + 1;
            }
            foreach (var pair in counts)
            {
                if (pair.Value < 2 || named.Contains(pair.Key)) continue;
                var role = ListRole;
                var list = new GraphNode
                {
                    Id = ControlId.Structural("ctx:" + pair.Key + ":list"),
                    Vtable = new NodeVtable { Announcements = new List<NodeAnnouncement> { new NodeAnnouncement(() => role(), kind: AnnouncementKinds.Role) } },
                    Focusable = false,
                };
                foreach (var n in _declared)
                    if (n.Parent == null && Equals(n.StopKey, pair.Key)) n.Parent = list;
            }
        }

        private static bool UnderHeading(GraphNode node)
        {
            for (var p = node.Parent; p != null; p = p.Parent)
                if (!p.Focusable) return true;
            return false;
        }

        private static void AddNodeTo(GraphRender render, GraphNode node)
        {
            render.Nodes.Add(node.Id, node);
            render.Order.Add(node);
        }

        // Left/right within a row; up/down between consecutive rows OF THE SAME STOP (arrows never cross a
        // Tab-stop). Shared non-null row keys preserve the column; otherwise vertical lands on first item.
        private void WireMenuEdges(GraphRender render)
        {
            // Segment rows in DECLARATION order: within a stop, consecutive menu rows chain vertically
            // only when no raw node was declared between them. Interleaved raw content (a sheet between
            // menu controls, such as a table between a filter list and a confirm button) BREAKS the
            // chain, and StitchModeBoundaries wires the seams. Without the break, menu
            // edges would skip straight over the raw block; the stitcher (which only fills missing
            // edges) would find the gap already bridged, leaving the block an unreachable island.
            var byStop = new List<List<Row>>();
            var openSegment = new Dictionary<object, List<Row>>(); // stop → its currently-open segment
            foreach (var node in _declared)
            {
                Row row;
                if (_rowOf.TryGetValue(node, out row))
                {
                    List<Row> seg;
                    if (!openSegment.TryGetValue(node.StopKey, out seg))
                    {
                        seg = new List<Row>();
                        openSegment.Add(node.StopKey, seg);
                        byStop.Add(seg);
                    }
                    if (seg.Count == 0 || seg[seg.Count - 1] != row) seg.Add(row);
                }
                else
                {
                    openSegment.Remove(node.StopKey); // raw node: close this stop's segment
                }
            }

            foreach (var rows in byStop)
            {
                for (int r = 0; r < rows.Count; r++)
                {
                    var row = rows[r];
                    for (int pos = 0; pos < row.Items.Count; pos++)
                    {
                        var node = row.Items[pos];
                        if (r > 0)
                            node.Transitions[GraphDir.Up] = new Transition(VerticalTarget(row, rows[r - 1], pos));
                        if (r < rows.Count - 1)
                            node.Transitions[GraphDir.Down] = new Transition(VerticalTarget(row, rows[r + 1], pos));
                        if (pos > 0)
                            node.Transitions[GraphDir.Left] = new Transition(row.Items[pos - 1].Id);
                        if (pos < row.Items.Count - 1)
                            node.Transitions[GraphDir.Right] = new Transition(row.Items[pos + 1].Id);
                    }
                }
            }
        }

        // Where vertical navigation from position pos lands in the adjacent row: the same position when
        // the rows share a non-null key (column nav) and it exists there, else the first item.
        private static ControlId VerticalTarget(Row from, Row to, int pos)
        {
            if (from.Key != null && to.Key != null && Equals(from.Key, to.Key) && pos < to.Items.Count)
                return to.Items[pos].Id;
            return to.Items[0].Id;
        }
    }
}
