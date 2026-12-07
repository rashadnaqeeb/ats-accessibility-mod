using System;
using Newtonsoft.Json.Linq;

namespace ATSAccessibility.Settings
{
    /// <summary>An integer setting with a range + step (→ a slider in the menu).</summary>
    public sealed class IntSetting : Setting
    {
        public int Default { get; }
        public int Min { get; }
        public int Max { get; }
        public int Step { get; }
        public int Value { get; private set; }
        public event Action<int> Changed;

        public IntSetting(string key, string label, int defaultValue, int min, int max, int step = 1,
            string localizationKey = "") : base(key, label, localizationKey)
        {
            Min = min;
            Max = max;
            Step = Math.Max(1, step);
            Default = Clamp(defaultValue, min, max);
            Value = Default;
        }

        // Math.Clamp does not exist on net472.
        internal static int Clamp(int value, int min, int max) => value < min ? min : value > max ? max : value;

        public int Get() => Value;

        public override void ResetToDefault() => Set(Default);

        public void Set(int value)
        {
            value = Clamp(value, Min, Max);
            if (Value == value) return;
            Value = value;
            ModSettings.MarkDirty();
            Changed?.Invoke(value);
        }

        public override object BoxedValue => Value;
        public override bool IsDefault => Value == Default;

        public override void LoadValue(object value)
        {
            if (value is JToken t && (t.Type == JTokenType.Integer || t.Type == JTokenType.Float))
            {
                var v = Clamp(t.Value<int>(), Min, Max);
                if (v != Value) { Value = v; Changed?.Invoke(v); }
            }
        }
    }
}
