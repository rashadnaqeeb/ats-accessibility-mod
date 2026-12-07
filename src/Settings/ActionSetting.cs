using System;

namespace ATSAccessibility.Settings
{
    /// <summary>A settings-menu BUTTON: no value, nothing persisted. Activating it runs
    /// <see cref="Run"/>.</summary>
    public sealed class ActionSetting : Setting
    {
        public Action Run { get; set; }

        public ActionSetting(string key, string label, string localizationKey = "", Action run = null)
            : base(key, label, localizationKey)
        {
            Run = run;
        }

        public override bool IncludeInPath => false; // never a saved key
        public override object BoxedValue => null;   // not serialized
        public override bool IsDefault => true;      // holds no value
        public override void LoadValue(object value) { }
    }
}
