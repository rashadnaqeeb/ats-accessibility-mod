using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using ATSAccessibility.Input;

namespace ATSAccessibility.Settings
{
    /// <summary>
    /// Wraps an <see cref="InputAction"/> so its key bindings persist like any other setting (ported from
    /// SayTheSpire2). Serializes the action's bindings as [{type, data}] and reloads them by clearing then
    /// re-adding. Auto-saves whenever the action's bindings change (a rebind), guarded so loading saved
    /// bindings doesn't re-trigger a save. The default bindings registered in code stand until a saved
    /// config overrides them; bindings equal to the defaults are not saved, so a changed default reaches
    /// players who never rebound the action. The label is the action's own spoken name.
    /// </summary>
    public sealed class BindingSetting : Setting
    {
        private readonly InputAction _action;
        private bool _loading;

        public InputAction Action => _action;

        // The default combos, captured at construction — BuildSettings runs after registration but
        // BEFORE the saved config loads, so this snapshot is the registration-time default set.
        private readonly List<(string type, string data)> _defaults;

        /// <summary>Fresh copies of the registration-time bindings, in order.</summary>
        public IEnumerable<InputBinding> Defaults
            => _defaults.Select(d => InputBinding.Deserialize(d.type, d.data)).Where(b => b != null);

        public BindingSetting(InputAction action) : base(action.Key, action.LabelKey, action.LabelKey)
        {
            _action = action;
            _defaults = action.Bindings.Select(b => (b.Type, b.Serialize())).ToList();
            _action.BindingsChanged += () => { if (!_loading) ModSettings.MarkDirty(); };
        }

        public override void ResetToDefault()
        {
            if (IsDefault) return;
            _loading = true; // one save at the end, not per AddBinding
            try
            {
                _action.ClearBindings();
                foreach (var binding in Defaults.ToList()) _action.AddBinding(binding);
            }
            finally { _loading = false; }
            ModSettings.MarkDirty();
        }

        public override object BoxedValue =>
            _action.Bindings.Select(b => new Dictionary<string, string>
            {
                { "type", b.Type },
                { "binding", b.Serialize() },
            }).ToList();

        /// <summary>True while the action has exactly its registration-time bindings, in order.</summary>
        public override bool IsDefault
        {
            get
            {
                var bindings = _action.Bindings;
                if (bindings.Count != _defaults.Count) return false;
                for (int i = 0; i < bindings.Count; i++)
                    if (bindings[i].Type != _defaults[i].type || bindings[i].Serialize() != _defaults[i].data) return false;
                return true;
            }
        }

        public override void LoadValue(object value)
        {
            if (!(value is JToken token) || token.Type != JTokenType.Array) return;
            _loading = true;
            try
            {
                _action.ClearBindings();
                foreach (var item in (JArray)token)
                {
                    if (item.Type != JTokenType.Object) continue;
                    var type = item["type"]?.ToString();
                    var data = item["binding"]?.ToString();
                    if (type == null || data == null) continue;
                    var parsed = InputBinding.Deserialize(type, data);
                    if (parsed != null) _action.AddBinding(parsed);
                }
            }
            finally { _loading = false; }
        }
    }
}
