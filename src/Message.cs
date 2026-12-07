using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;

namespace ATSAccessibility
{
    /// <summary>
    /// One of the mod's own strings with its {variables}, resolved when it is spoken:
    /// localization lookup, then variable substitution, then rich-text strip (a variable is
    /// often game text, which is TextMeshPro rich text). Ported from SayTheSpire2. Variables
    /// are stored as Messages, so a Message passed as one resolves with its parent.
    ///
    /// The mod's own words come from the string tables under <c>assets/locale</c>:
    /// <see cref="Localized(string, string)"/> looks a key up through
    /// <see cref="LocalizationResolver"/>, which the localization manager installs at load
    /// (<c>Loc.T</c> is the shorthand for an immediate string). Text that comes from the game
    /// is already localized: it goes in as a variable, or past this class altogether.
    /// </summary>
    public class Message
    {
        /// <summary>table, key to localized string (or null). Installed by the localization manager at load.</summary>
        public static Func<string, string, string> LocalizationResolver { get; set; }

        private static readonly Regex VariablePattern = new Regex(@"\{(\w+)\}", RegexOptions.Compiled);

        private static readonly Message Empty = Raw(string.Empty);

        private readonly string _rawText;
        private readonly string _table;
        private readonly string _key;
        private readonly Dictionary<string, Message> _vars;

        private Message(string rawText, string table, string key, Dictionary<string, Message> vars)
        {
            _rawText = rawText; _table = table; _key = key; _vars = vars;
        }

        public static Message Localized(string table, string key) => new Message(null, table, key, null);
        public static Message Localized(string table, string key, object vars) => new Message(null, table, key, ObjectToDict(vars));

        /// <summary>A text already looked up (a plural form) with its variables.</summary>
        public static Message Raw(string text, object vars) => new Message(text, null, null, ObjectToDict(vars));

        // A variable's value that is not a Message itself.
        private static Message Raw(string text) => new Message(text, null, null, null);

        public string Resolve()
        {
            string text = _rawText
                ?? (LocalizationResolver != null ? LocalizationResolver(_table, _key) : null) ?? _key ?? "";

            if (_vars != null && _vars.Count > 0)
                text = SubstituteVars(text, _vars);

            return TextUtil.StripRichText(text);
        }

        public override string ToString() => Resolve();

        private static string SubstituteVars(string text, Dictionary<string, Message> vars)
        {
            return VariablePattern.Replace(text, m =>
                vars.TryGetValue(m.Groups[1].Value, out var v) ? v.Resolve() : m.Value);
        }

        // The properties of each anonymous type passed as variables. Labels are resolved many
        // times a second and the set of types is fixed by the code.
        private static readonly Dictionary<Type, PropertyInfo[]> Properties = new Dictionary<Type, PropertyInfo[]>();

        private static Dictionary<string, Message> ObjectToDict(object obj)
        {
            Type type = obj.GetType();
            if (!Properties.TryGetValue(type, out var properties))
                Properties[type] = properties = type.GetProperties();
            var dict = new Dictionary<string, Message>(properties.Length);
            foreach (var property in properties)
                dict[property.Name] = WrapValue(property.GetValue(obj));
            return dict;
        }

        private static Message WrapValue(object val)
        {
            if (val == null) return Empty;
            if (val is Message m) return m;
            return Raw(val.ToString());
        }
    }
}
