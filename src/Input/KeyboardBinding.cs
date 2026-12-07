using UnityEngine;

namespace ATSAccessibility.Input
{
    /// <summary>
    /// A keyboard combo polled against Unity Input. Phase-agnostic: it reports
    /// JustPressed/Held/Released so the dispatcher can route each phase into the
    /// navigator (OnInputJustPressed/Held/Released).
    /// </summary>
    public class KeyboardBinding : InputBinding
    {
        public KeyCode Key { get; }
        public bool Ctrl { get; }
        public bool Shift { get; }
        public bool Alt { get; }
        /// <summary>The Mac's Command key; never held on Windows. On the Mac a default Ctrl chord on a
        /// <see cref="MacCmdKey"/> is bound to Cmd instead (see <see cref="InputAction.AddBinding(KeyCode, bool, bool, bool, bool)"/>).</summary>
        public bool Cmd { get; }

        /// <summary>The key families whose Ctrl chords are Cmd chords on the Mac, moved as a whole so the
        /// modifier stays predictable: the arrows (Ctrl+arrows are Mission Control and Spaces there) and
        /// the number row (Ctrl+digits switch desktops). Everything else keeps Ctrl: Cmd can't take it
        /// all, as the game's own Mac menu owns Cmd+M (Minimize), Cmd+H and Cmd+Q.</summary>
        public static bool MacCmdKey(KeyCode k) =>
            k == KeyCode.UpArrow || k == KeyCode.DownArrow || k == KeyCode.LeftArrow || k == KeyCode.RightArrow
            || (k >= KeyCode.Alpha0 && k <= KeyCode.Alpha9);

        public KeyboardBinding(KeyCode key, bool ctrl = false, bool shift = false, bool alt = false, bool cmd = false)
        {
            Key = key;
            Ctrl = ctrl;
            Shift = shift;
            Alt = alt;
            Cmd = cmd;
        }

        private static bool CtrlHeld =>
            UnityEngine.Input.GetKey(KeyCode.LeftControl) || UnityEngine.Input.GetKey(KeyCode.RightControl);
        private static bool ShiftHeld =>
            UnityEngine.Input.GetKey(KeyCode.LeftShift) || UnityEngine.Input.GetKey(KeyCode.RightShift);
        private static bool AltHeld =>
            UnityEngine.Input.GetKey(KeyCode.LeftAlt) || UnityEngine.Input.GetKey(KeyCode.RightAlt);
        internal static bool CmdHeld => false &&
            (UnityEngine.Input.GetKey(KeyCode.LeftCommand) || UnityEngine.Input.GetKey(KeyCode.RightCommand));

        // Modifiers must match exactly so Ctrl+A doesn't also fire a bare-A binding (and, on the Mac,
        // so a Cmd chord meant for macOS or the game's menu never fires a mod action).
        private bool ModifiersMatch() => Ctrl == CtrlHeld && Shift == ShiftHeld && Alt == AltHeld && Cmd == CmdHeld;

        public override bool JustPressed() => ModifiersMatch() && UnityEngine.Input.GetKeyDown(Key);
        public override bool Held() => ModifiersMatch() && UnityEngine.Input.GetKey(Key);
        public override bool Released() => ModifiersMatch() && UnityEngine.Input.GetKeyUp(Key);

        public override string DisplayName
        {
            get
            {
                var s = "";
                if (Ctrl) s += "Ctrl+";
                if (Shift) s += "Shift+";
                if (Alt) s += false ? "Option+" : "Alt+";
                if (Cmd) s += "Cmd+";
                return s + Key;
            }
        }

        public override string Type => "keyboard";

        // "A|ctrl,shift" — the KeyCode, then a comma-list of held modifiers (omitted if none).
        public override string Serialize()
        {
            var mods = new System.Collections.Generic.List<string>();
            if (Ctrl) mods.Add("ctrl");
            if (Shift) mods.Add("shift");
            if (Alt) mods.Add("alt");
            if (Cmd) mods.Add("cmd");
            return mods.Count == 0 ? Key.ToString() : Key + "|" + string.Join(",", mods);
        }

        public static KeyboardBinding Deserialize(string data)
        {
            if (string.IsNullOrEmpty(data)) return null;
            var parts = data.Split('|');
            if (!System.Enum.TryParse(parts[0], out KeyCode key)) return null;
            bool ctrl = false, shift = false, alt = false, cmd = false;
            if (parts.Length > 1)
                foreach (var m in parts[1].Split(','))
                    switch (m) { case "ctrl": ctrl = true; break; case "shift": shift = true; break; case "alt": alt = true; break; case "cmd": cmd = true; break; }
            return new KeyboardBinding(key, ctrl, shift, alt, cmd);
        }
    }
}
