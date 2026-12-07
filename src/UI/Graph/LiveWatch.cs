using System.Collections.Generic;

namespace ATSAccessibility.UI.Graph
{
    /// <summary>
    /// Watches the FOCUSED node's live announcement parts and reports each part whose text changed,
    /// so a value the game flips under focus is spoken without re-reading the whole control. It
    /// baselines silently whenever focus lands on a new node (the focus announcement already spoke
    /// the initial state) and whenever <see cref="Rebaseline"/> is called (the change was just spoken
    /// synchronously).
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
            bool baseline = _key == null || !_key.Equals(node.Id) || _values.Count != anns.Count;
            if (baseline)
            {
                _key = node.Id;
                _values.Clear();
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
            return spoken;
        }
    }
}
