using System;

namespace ATSAccessibility.Settings
{
    /// <summary>A settings-menu BUTTON: no value, nothing persisted. Activating it runs
    /// <see cref="Run"/>. With <see cref="Value"/> the button also says where things stand (the voice
    /// picker's button says the picked voice).</summary>
    public sealed class ActionSetting : Setting
    {
        public Action Run { get; set; }

        /// <summary>Text spoken after the label, read live. Null means none.</summary>
        public Func<string> Value { get; set; }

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
