using System;
using System.Collections.Generic;

namespace ATSAccessibility.UI.Graph
{
    // Groups as submenus instead of a tree: the player is on one level at a time, and Up and Down run
    // through everything on that level, from one submenu into the next, never over the headers. A
    // submenu is open only while focus is inside it, so a render holds the level focus is on and the
    // levels above it. A step out of the submenu looks at a render with everything open to find what
    // comes next.
    public sealed partial class KeyGraph
    {
        /// <summary>Builds the screen with every group open.</summary>
        public Func<GraphRender> RenderAll;

        /// <summary>The group a node is in, or null on the top level.</summary>
        public static GraphNode SubmenuOf(GraphNode node)
        {
            for (var p = node?.Parent; p != null; p = p.Parent)
                if (p.Expandable) return p;
            return null;
        }

        private static int LevelOf(GraphNode node)
        {
            int level = 0;
            for (var p = SubmenuOf(node); p != null; p = SubmenuOf(p)) level++;
            return level;
        }

        private static bool SameSubmenu(GraphNode a, GraphNode b)
        {
            if (!Equals(a.StopKey, b.StopKey)) return false;
            var x = SubmenuOf(a);
            var y = SubmenuOf(b);
            return x == null ? y == null : y != null && x.Id.Equals(y.Id);
        }

        /// <summary>Whether the focused Tab stop has submenus.</summary>
        public bool HasSubmenus()
        {
            var node = CurrentNode;
            if (node == null) return false;
            foreach (var n in _current.Order)
                if (n.Expandable && Equals(n.StopKey, node.StopKey)) return true;
            return false;
        }

        // The first cell of a node's row.
        private static GraphNode RowHead(GraphRender render, GraphNode node)
        {
            Transition left;
            for (int i = 0; i < 100 && node.Transitions.TryGetValue(GraphDir.Left, out left) && left != null; i++)
            {
                var next = render.NodeAt(left.Destination);
                if (next == null || next == node) break;
                node = next;
            }
            return node;
        }

        private static bool IsRowHead(GraphRender render, GraphNode node) => ReferenceEquals(RowHead(render, node), node);

        /// <summary>Down (1) or Up (-1) on the focused level, on into the next submenu, and from one end
        /// to the other.</summary>
        public MoveResult StepOnLevel(int dir)
        {
            var result = default(MoveResult);
            if (!Rerender()) return result;
            var node = CurrentNode;
            result.From = result.To = node;
            if (node == null) return result;

            Transition t;
            node.Transitions.TryGetValue(dir > 0 ? GraphDir.Down : GraphDir.Up, out t);
            var next = t != null ? _current.NodeAt(t.Destination) : null;
            if (next != null && next != node && SameSubmenu(next, node))
            {
                SetCurrent(next);
                result.To = next;
                result.Moved = true;
                result.TransitionLabel = t.Label;
                return result;
            }
            return Cross(node, dir, bySubmenu: false);
        }

        /// <summary>The first line of the next (1) or previous (-1) submenu on the focused level.</summary>
        public MoveResult StepSubmenu(int dir)
        {
            var result = default(MoveResult);
            if (!Rerender()) return result;
            var node = CurrentNode;
            result.From = result.To = node;
            return node == null ? result : Cross(node, dir, bySubmenu: true);
        }

        // A line on the level, or a group whose lines the screen has only while the group is open (the
        // game fills them in): that one is opened to see what is inside.
        private struct Stop
        {
            public GraphNode Node;
            public bool Closed;
            public ControlId Submenu => Closed ? Node.Id : SubmenuOf(Node)?.Id;
        }

        private MoveResult Cross(GraphNode node, int dir, bool bySubmenu)
        {
            var result = new MoveResult { From = node, To = node };
            var all = RenderAll?.Invoke() ?? _current;
            int level = LevelOf(node);
            var filled = new HashSet<ControlId>();
            foreach (var n in all.Order)
            {
                var submenu = SubmenuOf(n);
                if (submenu != null) filled.Add(submenu.Id);
            }
            var stops = new List<Stop>();
            foreach (var n in all.Order)
            {
                if (!Equals(n.StopKey, node.StopKey)) continue;
                int at = LevelOf(n);
                if (at == level && IsRowHead(all, n)) stops.Add(new Stop { Node = n });
                else if (at == level - 1 && n.Expandable && n.Vtable.OnExpand != null && !filled.Contains(n.Id)) stops.Add(new Stop { Node = n, Closed = true });
            }

            var here = RowHead(_current, node).Id;
            var inside = SubmenuOf(node)?.Id;
            int from = stops.FindIndex(s => !s.Closed && s.Node.Id.Equals(here));
            if (from < 0) from = stops.FindIndex(s => inside != null && inside.Equals(s.Submenu));
            if (from < 0) return result;

            for (int i = 1; i <= stops.Count; i++)
            {
                int k = (((from + dir * i) % stops.Count) + stops.Count) % stops.Count;
                if (k == from || (!GoesRound && (dir > 0 ? k < from : k > from))) break;
                var stop = stops[k];
                if (bySubmenu)
                {
                    // The first line of each other submenu.
                    if (Equals(stop.Submenu, inside)) continue;
                    if (k > 0 && Equals(stops[k - 1].Submenu, stop.Submenu)) continue;
                }
                var to = stop.Closed ? OpenEnd(stop.Node, first: bySubmenu || dir > 0) : Reveal(stop.Node);
                if (to == null) continue;
                Land(to);
                result.To = CurrentNode;
                result.Moved = true;
                result.Wrapped = dir > 0 ? k < from : k > from;
                return result;
            }
            return result;
        }

        // A node of the all-open render, with the groups around it open in this one. Null when it is not
        // there after all.
        private GraphNode Reveal(GraphNode wanted)
        {
            var around = new List<ControlId>();
            for (var p = SubmenuOf(wanted); p != null; p = SubmenuOf(p)) around.Insert(0, p.Id);
            foreach (var id in around)
            {
                var group = _current.NodeAt(id);
                if (group == null) return null;
                if (group.Expanded) continue;
                SetExpanded(group, true);
                if (!Rerender()) return null;
            }
            return _current.NodeAt(wanted.Id);
        }

        // The first or last line of a group the game fills in as it opens. Null for an empty one, closed again.
        private GraphNode OpenEnd(GraphNode wanted, bool first)
        {
            var group = Reveal(wanted);
            if (group == null) return null;
            if (!group.Expanded)
            {
                SetExpanded(group, true);
                if (!Rerender()) return null;
                group = _current.NodeAt(wanted.Id);
                if (group == null) return null;
            }
            GraphNode end = null;
            foreach (var n in _current.Order)
            {
                if (!ReferenceEquals(SubmenuOf(n), group) || !IsRowHead(_current, n)) continue;
                end = n;
                if (first) break;
            }
            if (end == null)
            {
                SetExpanded(group, false);
                Rerender();
            }
            return end;
        }

        // Focus a node and close every group of its stop that it is not in.
        private void Land(GraphNode node)
        {
            SetCurrent(node);
            var around = new HashSet<ControlId>();
            for (var p = SubmenuOf(node); p != null; p = SubmenuOf(p)) around.Add(p.Id);
            bool closed = false;
            foreach (var n in new List<GraphNode>(_current.Order))
                if (n.Expandable && n.Expanded && Equals(n.StopKey, node.StopKey) && !around.Contains(n.Id))
                {
                    SetExpanded(n, false);
                    closed = true;
                }
            if (closed) Rerender();
        }

        /// <summary>Into the focused submenu, onto its first line.</summary>
        public TreeResult EnterSubmenu()
        {
            var result = new TreeResult { Kind = TreeMove.None };
            if (!Rerender()) return result;
            var node = CurrentNode;
            if (node == null) return result;
            if (!node.Expandable)
            {
                result.Kind = SubmenuOf(node) != null ? TreeMove.Leaf : TreeMove.None;
                return result;
            }
            var child = OpenEnd(node, first: true);
            if (child == null)
            {
                result.Kind = TreeMove.EmptyGroup;
                return result;
            }
            Land(child);
            result.Move = new MoveResult { From = node, To = CurrentNode, Moved = true };
            result.Kind = TreeMove.Descended;
            return result;
        }

        /// <summary>Out of a submenu, onto its line one level up.</summary>
        public TreeResult LeaveSubmenu()
        {
            var result = new TreeResult { Kind = TreeMove.None };
            if (!Rerender()) return result;
            var node = CurrentNode;
            var submenu = SubmenuOf(node);
            if (submenu == null)
            {
                if (node != null && node.Expandable) result.Kind = TreeMove.Leaf;
                return result;
            }
            Land(submenu);
            result.Move = new MoveResult { From = node, To = CurrentNode, Moved = true };
            result.Kind = TreeMove.Ascended;
            return result;
        }

        /// <summary>The first or last line of the submenu focus is in.</summary>
        public MoveResult MoveToSubmenuEdge(bool first)
        {
            var result = default(MoveResult);
            if (!Rerender()) return result;
            var node = CurrentNode;
            result.From = result.To = node;
            if (node == null) return result;
            GraphNode edge = null;
            foreach (var n in _current.Order)
            {
                if (!SameSubmenu(n, node) || !IsRowHead(_current, n)) continue;
                edge = n;
                if (first) break;
            }
            if (edge == null || edge == node) return result;
            SetCurrent(edge);
            result.To = edge;
            result.Moved = true;
            return result;
        }

        /// <summary>The first or last line of the focused Tab stop, whatever level focus is on: with
        /// <paramref name="topLevel"/> (submenus) the top level's, closing the submenu focus was in;
        /// in a tree the last line showing.</summary>
        public MoveResult MoveToStopEdge(bool first, bool topLevel)
        {
            var result = default(MoveResult);
            if (!Rerender()) return result;
            var node = CurrentNode;
            result.From = result.To = node;
            if (node == null) return result;
            GraphNode edge = null;
            foreach (var n in _current.Order)
            {
                if (!Equals(n.StopKey, node.StopKey) || !IsRowHead(_current, n)) continue;
                if (topLevel && SubmenuOf(n) != null) continue;
                edge = n;
                if (first) break;
            }
            if (edge == null || edge == node) return result;
            if (topLevel) Land(edge);
            else SetCurrent(edge);
            result.To = CurrentNode;
            result.Moved = true;
            return result;
        }

        /// <summary>Focus a node of the all-open render (a search result), opening the submenus it is
        /// in and closing the others. False when it is not there.</summary>
        public bool FocusInSubmenu(GraphNode wanted, int column)
        {
            if (!Rerender() || Reveal(wanted) == null) return false;
            var target = _current.NodeAt(SlideToColumn(_current, wanted.Id, column));
            if (target == null) return false;
            Land(target);
            return true;
        }

        /// <summary>The nodes of a stop with every group open, the top level first: a name on it is
        /// found before the same name deeper down.</summary>
        public List<GraphNode> EveryLevel(object stopKey)
        {
            var nodes = new List<GraphNode>();
            var all = RenderAll?.Invoke() ?? _current;
            for (int level = 0, seen = -1; seen != nodes.Count; level++)
            {
                seen = nodes.Count;
                foreach (var n in all.Order)
                    if (Equals(n.StopKey, stopKey) && LevelOf(n) == level) nodes.Add(n);
            }
            return nodes;
        }
    }
}
