using System;

namespace ATSAccessibility.Settings
{
    /// <summary>
    /// One mod setting (or category) in the persisted tree. Ported from SayTheSpire2. The leaf types
    /// (<see cref="BoolSetting"/>, <see cref="IntSetting"/>, <see cref="ChoiceSetting"/>,
    /// <see cref="BindingSetting"/>) carry a typed value; <see cref="CategorySetting"/> nests children.
    /// <see cref="FullPath"/> (the dot-path down the tree) is the serialization key, so reorganizing the
    /// menu doesn't break saved settings as long as keys are stable. Labels resolve their
    /// <see cref="LocalizationKey"/> from whichever table holds it (the <c>common</c> table when none
    /// does), with the raw label as a last resort, or come from a live <see cref="LabelProvider"/>.
    /// </summary>
    public abstract class Setting
    {
        public string Key { get; }
        public CategorySetting Parent { get; internal set; }

        private readonly string _labelFallback;
        public string LocalizationKey { get; }

        /// <summary>Restore this setting to its registration-time default (the Reset buttons in the
        /// mod menu). Value types Set() their stored Default (firing Changed so live consumers apply);
        /// categories recurse; bindings restore the default combos.</summary>
        public virtual void ResetToDefault() { }

        /// <summary>Live label override (e.g. a binding showing its current key); wins over the loc key.</summary>
        public Func<string> LabelProvider { get; set; }

        public string Label => LabelProvider != null
            ? LabelProvider()
            // A label given without a localization key may itself be a string key.
            : ResolveLabel(!string.IsNullOrEmpty(LocalizationKey) ? LocalizationKey : _labelFallback, _labelFallback);

        /// <summary>A settings string by key, from the table that holds it (else <c>common</c>).</summary>
        internal static string ResolveLabel(string key, string fallback)
            => string.IsNullOrEmpty(key) ? fallback : ATSAccessibility.Localization.LocalizationManager.GetOrDefault(
                ATSAccessibility.Localization.LocalizationManager.TableOf(key) ?? "common", key, fallback);

        /// <summary>Whether this node's key is part of its serialized path. UI-only grouping categories
        /// can opt out so reorganizing the menu doesn't move saved keys.</summary>
        public virtual bool IncludeInPath => true;

        /// <summary>The string key of a line that says what the setting does, spoken with it as its
        /// description. Null for a setting whose name says enough.</summary>
        public string DescriptionKey { get; set; }

        /// <summary>Order among its siblings in the settings menu: lower comes first, equal ones keep
        /// the order they were added in.</summary>
        public int SortPriority { get; set; }

        /// <summary>When true the settings menu skips this node (state edited indirectly).</summary>
        public bool Hidden { get; set; }

        /// <summary>Asked on every render of the settings menu: false leaves the node out for now (a
        /// speech rate while a screen reader speaks). Null means always shown.</summary>
        public Func<bool> VisibleWhen { get; set; }

        /// <summary>Whether the settings menu shows this node right now.</summary>
        public bool Visible => !Hidden && (VisibleWhen == null || VisibleWhen());

        protected Setting(string key, string label, string localizationKey = "")
        {
            Key = key;
            _labelFallback = label;
            LocalizationKey = localizationKey;
        }

        public string FullPath
        {
            get
            {
                var parentPath = (Parent == null || Parent.IsRoot) ? string.Empty : Parent.FullPath;
                if (!IncludeInPath) return parentPath;
                if (string.IsNullOrEmpty(parentPath)) return Key;
                return parentPath + "." + Key;
            }
        }

        public virtual bool IsRoot => false;

        /// <summary>The value to serialize (null for categories and buttons, which hold none; null for a
        /// nullable override that inherits, which saves as JSON null).</summary>
        public abstract object BoxedValue { get; }

        /// <summary>Whether the setting holds its registration-time default. Only settings that differ
        /// from their default are written to the file, so a default changed in a later version takes
        /// effect on a machine that never changed the setting. Categories and buttons hold no value and
        /// always answer true.</summary>
        public abstract bool IsDefault { get; }

        /// <summary>Load a value from deserialized JSON (a Newtonsoft JToken).</summary>
        public abstract void LoadValue(object value);
    }
}
