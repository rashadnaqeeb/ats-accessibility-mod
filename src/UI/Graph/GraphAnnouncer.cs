using System;
using System.Collections.Generic;
using System.Text;

namespace ATSAccessibility.UI.Graph
{
    /// <summary>
    /// Composes the spoken line for a focus change by diffing the old and new focus PATHS — each node's
    /// ancestor chain (<see cref="GraphNode.Parent"/>) plus the node itself, compared by identity. Newly-
    /// entered levels read outermost-first, then the landing control: "Difficulty settings, list, Normal,
    /// radio button, selected", recursing as deep as the hierarchy goes. Sibling moves share the whole
    /// prefix and read just the control; ascends likewise; and descending from a group onto its own child
    /// re-announces nothing but the child — the group is on the child's chain AND is the from-node, so the
    /// prefix swallows it. The paths are rebuilt on every render from the parent pointers.
    /// </summary>
    public static class GraphAnnouncer
    {
        /// <summary>The line for landing on <paramref name="to"/> having come from <paramref name="from"/>
        /// (null = from nothing: the full path reads). <paramref name="transitionLabel"/> is the crossed
        /// edge's spoken line, when it had one. Null when there is nothing to say.</summary>
        public static string Compose(GraphNode from, GraphNode to, string transitionLabel = null)
        {
            if (to == null) return null;

            var toPath = PathOf(to);
            var fromPath = from != null ? PathOf(from) : EmptyPath;

            // Common prefix by identity — levels we were already inside (or ON: descending from a group
            // onto its child keeps the group in the prefix) stay silent.
            int i = 0;
            while (i < fromPath.Count && i < toPath.Count && fromPath[i].Id.Equals(toPath[i].Id)) i++;

            var parts = new List<string>();
            if (!string.IsNullOrEmpty(transitionLabel)) parts.Add(transitionLabel);

            if (i >= toPath.Count)
            {
                // Ascended (or same node): announce just the now-innermost focus.
                var text = LeafText(to);
                if (!string.IsNullOrEmpty(text)) parts.Add(text);
            }
            else
            {
                // Coming from another stop onto a line inside an open group: the line alone. The
                // player opened that group, and did not step onto it now.
                bool otherStop = from != null && !Equals(from.StopKey, to.StopKey);
                for (int j = i; j < toPath.Count; j++)
                {
                    if (otherStop && j + 1 < toPath.Count && toPath[j].Expandable) continue;
                    // A submenu gone into by stepping on from the one before it: its name.
                    var text = SubmenuText != null && j + 1 < toPath.Count && toPath[j].Expandable ? FirstPartText(toPath[j]) : LeafText(toPath[j]);
                    if (string.IsNullOrEmpty(text)) continue;
                    // Dedupe: a level whose label just duplicates the next level down (or the control
                    // itself — "a 'Game difficulty' section wrapping the 'Game difficulty' control").
                    if (j + 1 < toPath.Count)
                    {
                        var label = FirstPartText(toPath[j]);
                        var next = FirstPartText(toPath[j + 1]);
                        if (!string.IsNullOrEmpty(label) && !string.IsNullOrEmpty(next)
                            && DuplicatesNext(label, next)) continue;
                    }
                    parts.Add(text);
                }
                // What the entered levels are about comes last, after the control.
                for (int j = i; j < toPath.Count; j++)
                    foreach (var part in EffectiveAnnouncements(toPath[j]))
                        if (part.Kind == AnnouncementKinds.Hint)
                        {
                            var hint = PartText(part);
                            // Not when the control's own description has just said it.
                            if (!string.IsNullOrEmpty(hint) && !parts.Exists(p => p.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0)) parts.Add(hint);
                        }
            }

            if (parts.Count == 0) return null;
            var sb = new StringBuilder();
            for (int p = 0; p < parts.Count; p++)
            {
                if (p > 0) sb.Append(", ");
                sb.Append(parts[p]);
            }
            return sb.ToString();
        }

        /// <summary>The full readout for a landing with no prior focus (screen entry, focus restore).</summary>
        public static string ComposeFull(GraphNode to) => Compose(null, to);

        private static readonly List<GraphNode> EmptyPath = new List<GraphNode>();

        // The node's path: ancestors outermost-first, then the node itself.
        private static List<GraphNode> PathOf(GraphNode node)
        {
            var path = new List<GraphNode>();
            for (var n = node; n != null; n = n.Parent) path.Add(n);
            path.Reverse();
            return path;
        }

        /// <summary>Pluggable per-part filter — installed by the host to consult the user's announcement
        /// settings (per control type + per kind); null (tests, boot) = everything speaks. Returning false
        /// drops the part from readouts AND from the live watch.</summary>
        public static Func<ControlType, NodeAnnouncement, bool> PartFilter;

        /// <summary>
        /// A node's EFFECTIVE announcement parts: the control type's common parts (the role word) merged
        /// with the node's own — a node part overrides a common part of the same kind — sorted by the
        /// type's kind order (unknown/kindless parts append in declaration order), then filtered by the
        /// user's settings. This is the single list readouts and the live watch operate on.
        /// </summary>
        public static List<NodeAnnouncement> EffectiveAnnouncements(GraphNode node)
        {
            var result = new List<NodeAnnouncement>();
            var vt = node?.Vtable;
            if (vt == null) return result;
            var type = vt.ControlType;

            IEnumerable<NodeAnnouncement> common = null;
            try
            {
                common = type?.Common?.Invoke();
            }
            catch (Exception e)
            {
                GraphErrors.Report("control type " + type.Key + " common parts threw", e);
            }
            if (common != null)
                foreach (var c in common)
                    if (c != null && !HasKind(vt.Announcements, c.Kind)) result.Add(c);
            if (vt.Announcements != null)
                foreach (var a in vt.Announcements)
                    if (a != null) result.Add(a);

            if (type?.Order != null && type.Order.Length > 0 && result.Count > 1)
            {
                // Stable: composite key = (kind's order index, declaration index) — List.Sort alone is
                // unstable and would scramble same-bucket (kindless) parts.
                var keyed = new List<KeyValuePair<long, NodeAnnouncement>>(result.Count);
                for (int i = 0; i < result.Count; i++)
                    keyed.Add(new KeyValuePair<long, NodeAnnouncement>(
                        (long)OrderIndex(type.Order, result[i].Kind) << 32 | (uint)i, result[i]));
                keyed.Sort((x, y) => x.Key.CompareTo(y.Key));
                result.Clear();
                foreach (var kv in keyed) result.Add(kv.Value);
            }

            if (PartFilter != null)
                result.RemoveAll(a => !PartFilter(type, a));
            return result;
        }

        private static bool HasKind(IReadOnlyList<NodeAnnouncement> anns, string kind)
        {
            if (anns == null || kind == null) return false;
            foreach (var a in anns)
                if (a != null && a.Kind == kind) return true;
            return false;
        }

        // Sort key: declared kinds by their order index; everything else after (one shared bucket, with
        // the declaration-index tie-break above keeping their relative order).
        private static int OrderIndex(string[] order, string kind)
        {
            // A position is never in front of what it is the position of.
            if (kind == AnnouncementKinds.Position) return order.Length + 1;
            if (kind != null)
                for (int i = 0; i < order.Length; i++)
                    if (order[i] == kind) return i;
            return order.Length;
        }

        /// <summary>A node's own readout: its effective announcement parts, resolved live, non-empty ones
        /// joined — plus, for an expandable group, its expanded/collapsed state word. The first part is
        /// the control's label, so path dedupe's prefix check applies.</summary>
        public static string LeafText(GraphNode node) => LeafText(node, null);

        /// <summary>The node's own readout without the parts of one kind (null = all parts).</summary>
        public static string LeafText(GraphNode node, string withoutKind)
        {
            var anns = EffectiveAnnouncements(node);
            var sb = new StringBuilder();
            for (int i = 0; i < anns.Count; i++)
            {
                if (anns[i].Kind == AnnouncementKinds.Hint) continue; // Compose puts it last
                if (withoutKind != null && anns[i].Kind == withoutKind) continue;
                string t = PartText(anns[i]);
                if (string.IsNullOrEmpty(t)) continue;
                // A description that only says what the line has said already.
                if (anns[i].Kind == AnnouncementKinds.Tooltip && Says(sb.ToString(), t)) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(t);
            }
            if (node != null && node.Expandable && !node.Vtable.SpeaksOwnExpansion && (SubmenuText != null || ExpandedStateText != null))
            {
                // Nothing opens or closes in submenus. That the line leads into one is a role word.
                var state = SubmenuText == null ? ExpandedStateText(node.Expanded)
                    : PartFilter == null || PartFilter(node.Vtable.ControlType, RoleProbe) ? SubmenuText() : null;
                if (!string.IsNullOrEmpty(state))
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(state);
                }
            }

            // The auto-stamped sibling position, unless the node carries its own position-kind part.
            // Honors the user's per-kind setting.
            if (node != null && node.PositionCount > 1 && PositionText != null
                && !HasKind(node.Vtable.Announcements, AnnouncementKinds.Position)
                && (PartFilter == null || PartFilter(node.Vtable.ControlType, AutoPositionProbe)))
            {
                var pos = PositionText(node.PositionIndex, node.PositionCount);
                if (!string.IsNullOrEmpty(pos))
                {
                    if (sb.Length > 0) sb.Append(", ");
                    sb.Append(pos);
                }
            }
            return sb.Length > 0 ? sb.ToString() : null;
        }

        // Compared as spoken: one of the two may still have the game's markup, and the line may
        // say the description's sentence without its full stop.
        private static bool Says(string line, string text)
            => TextUtil.StripRichText(line).IndexOf(TextUtil.StripRichText(text).Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase) >= 0;

        /// <summary>Pluggable "n of m" wording (localized by the host); null = no auto positions.</summary>
        public static Func<int, int, string> PositionText;

        // A stand-in part handed to the PartFilter so the user's position-kind toggle governs the
        // auto-stamped position too.
        private static readonly NodeAnnouncement AutoPositionProbe =
            new NodeAnnouncement(() => null, kind: AnnouncementKinds.Position);

        /// <summary>Pluggable expanded/collapsed wording for group headers (localized by the host);
        /// null = groups don't speak their state.</summary>
        public static Func<bool, string> ExpandedStateText;

        /// <summary>Set while groups are submenus and not a tree: the role word of a line that leads into
        /// one.</summary>
        public static Func<string> SubmenuText;

        private static readonly NodeAnnouncement RoleProbe = new NodeAnnouncement(() => null, kind: AnnouncementKinds.Role);

        /// <summary>The first announcement part's text (the label) — for dedupe and search fallbacks.</summary>
        public static string FirstPartText(GraphNode node)
        {
            var anns = node?.Vtable?.Announcements;
            if (anns == null || anns.Count == 0) return null;
            return PartText(anns[0]);
        }

        /// <summary>One part's text resolved live, or null. A part whose closure throws is skipped (it
        /// reads as empty) and reported through <see cref="GraphErrors"/>, so one broken label cannot
        /// silence the whole control or abort the frame.</summary>
        public static string PartText(NodeAnnouncement part)
        {
            if (part?.Text == null) return null;
            try
            {
                return part.Text();
            }
            catch (Exception e)
            {
                GraphErrors.Report("announcement part threw", e);
                return null;
            }
        }

        // The next part "starts as" this label: equal, or its first comma-separated segment is the label
        // (a control's readout leads with its label: "Game difficulty, menu button").
        private static bool DuplicatesNext(string label, string next)
        {
            if (!next.StartsWith(label, StringComparison.Ordinal)) return false;
            return next.Length == label.Length || next[label.Length] == ',';
        }
    }
}
