using System.Collections.Generic;

namespace ATSAccessibility.UI.Graph
{
    /// <summary>
    /// Watches the FOCUSED node's live announcement parts and reports each part whose text changed,
    /// so a value the game flips under focus is spoken without re-reading the whole control. It
    /// baselines silently whenever focus lands on a new node (the focus announcement already spoke
    /// the initial state) and whenever <see cref="Rebaseline"/> is called (the change was just spoken
    /// synchronously). A node that keeps its identity but changes its number of parts is read again
    /// as a whole, when what it says has changed.
    ///
    /// One change is never reported: a control going disabled because the player just pressed it. A
    /// Quit or Play button that greys itself out once used would otherwise say "disabled" in answer
    /// to the press. After <see cref="Activated"/>, changes of the focused node's enabled part are
    /// absorbed for <see cref="PressGrace"/> seconds; every other part still speaks.
    /// </summary>
    public sealed class LiveWatch
    {
        /// <summary>How long after a press the pressed node's enabled part may change in silence.
        /// Long enough for a button that disables itself after an awaited save.</summary>
        public const float PressGrace = 2f;

        private ControlId _key;
        private readonly List<string> _values = new List<string>();
        private ControlId _pressedKey;
        private float _pressedAt;

        /// <summary>Forget the baseline: the next <see cref="Poll"/> records the current values in
        /// silence.</summary>
        public void Rebaseline() => _key = null;

        /// <summary>A press on this node was answered in words at <paramref name="now"/> (its result
        /// or new state was spoken). The node changing its shape as a result of that press is then
        /// not read again: the answer said it.</summary>
        public void Answered(ControlId id, float now)
        {
            _answeredKey = id;
            _answeredAt = now;
        }

        private ControlId _answeredKey;
        private float _answeredAt;

        /// <summary>The player pressed (or right-clicked) this node at <paramref name="now"/>.</summary>
        public void Activated(ControlId id, float now)
        {
            _pressedKey = id;
            _pressedAt = now;
        }

        /// <summary>Compare the node's live parts with the last poll. Returns the texts to speak, in
        /// part order, or null when nothing is to be said.</summary>
        public List<string> Poll(GraphNode node, float now)
        {
            if (node == null) return null;
            var anns = GraphAnnouncer.EffectiveAnnouncements(node); // type-merged and settings-filtered
            if (anns.Count == 0) return null;
            // The same node with another number of parts has changed its shape under the focus (a
            // button that became a line of text, a line that gained a counter). The parts cannot be
            // compared one by one, so the node is read again as a whole, if what it says changed.
            bool reshaped = _key != null && _key.Equals(node.Id) && _values.Count != anns.Count;
            bool baseline = _key == null || !_key.Equals(node.Id) || reshaped;
            string whole = baseline ? Whole(anns) : null;
            string before = _whole;
            if (baseline)
            {
                _key = node.Id;
                _values.Clear();
                _whole = whole;
            }
            bool pressed = _pressedKey != null && _pressedKey.Equals(node.Id) && now - _pressedAt <= PressGrace;

            List<string> spoken = null;
            for (int i = 0; i < anns.Count; i++)
            {
                if (anns[i] == null || !anns[i].Live)
                {
                    if (baseline) _values.Add(null);
                    continue;
                }
                string v = null;
                try { v = anns[i].Text?.Invoke(); } catch { }
                if (baseline)
                {
                    _values.Add(v);
                    continue;
                }
                if (string.Equals(_values[i], v)) continue;
                _values[i] = v;
                if (string.IsNullOrEmpty(v)) continue;
                if (pressed && anns[i].Kind == AnnouncementKinds.Enabled) continue; // answered the press
                if (spoken == null) spoken = new List<string>();
                spoken.Add(v);
            }
            bool answered = _answeredKey != null && _answeredKey.Equals(node.Id) && now - _answeredAt <= PressGrace;
            if (reshaped && !answered && !string.IsNullOrEmpty(whole) && whole != before) return new List<string> { whole };
            return spoken;
        }

        // What the node says in full, at the last baseline.
        private string _whole;

        private static string Whole(List<NodeAnnouncement> anns)
        {
            var parts = new List<string>();
            foreach (var ann in anns)
            {
                string text = null;
                try { text = ann?.Text?.Invoke(); } catch { }
                if (!string.IsNullOrEmpty(text)) parts.Add(text);
            }
            return string.Join(", ", parts);
        }
    }
}
