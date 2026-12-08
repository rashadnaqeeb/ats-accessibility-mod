using System;
using Newtonsoft.Json.Linq;

namespace ATSAccessibility.Settings
{
    /// <summary>
    /// A bool override that inherits from a global <see cref="Fallback"/> setting (ported from
    /// SayTheSpire2). Stores <c>bool?</c>: null = inherit, true/false = explicit override. The menu renders
    /// it as a checkbox showing the RESOLVED value (the user never sees "inherit"); toggling writes an
    /// explicit value, and the secondary action <see cref="Reset"/>s it back to inherit. Like every
    /// setting it is persisted only when it differs from its default, so the file holds just real
    /// overrides (inherit saves as JSON null where the default is explicit). Used for per-element-type
    /// announcement overrides.
    /// </summary>
    public sealed class NullableBoolSetting : Setting, INullableSetting
    {
        public BoolSetting Fallback { get; }
        public bool? LocalValue { get; private set; }

        // The out-of-box state: null = inherit (the norm); an explicit value makes the override itself
        // the default (a part that is off by default while its category's global toggle is on).
        private readonly bool? _default;

        public NullableBoolSetting(string key, string label, BoolSetting fallback, string localizationKey = "",
            bool? defaultValue = null)
            : base(key, label, localizationKey)
        {
            Fallback = fallback;
            _default = defaultValue;
            LocalValue = defaultValue;
        }

        public bool IsOverridden => LocalValue.HasValue;

        /// <summary>The value that takes effect: explicit override if set, else the global fallback.</summary>
        public bool Resolved => LocalValue ?? (Fallback != null && Fallback.Get());

        public void SetExplicit(bool value)
        {
            if (LocalValue == value) return;
            LocalValue = value;
            ModSettings.MarkDirty();
        }

        /// <summary>Toggle the resolved value (writing an explicit override).</summary>
        public void ToggleExplicit() => SetExplicit(!Resolved);

        public override void ResetToDefault()
        {
            if (LocalValue == _default) return;
            LocalValue = _default; // usually inherit; an explicit construction default restores itself
            ModSettings.MarkDirty();
        }

        /// <summary>Clear the override so it follows the global fallback again.</summary>
        public void Reset()
        {
            if (!LocalValue.HasValue) return;
            LocalValue = null;
            ModSettings.MarkDirty();
        }

        public override object BoxedValue => LocalValue.HasValue ? (object)LocalValue.Value : null; // null = inherit
        public override bool IsDefault => LocalValue == _default;

        public override void LoadValue(object value)
        {
            if (value is JToken t)
            {
                if (t.Type == JTokenType.Boolean) LocalValue = t.Value<bool>();
                else if (t.Type == JTokenType.Null) LocalValue = null;
            }
        }
    }
}
