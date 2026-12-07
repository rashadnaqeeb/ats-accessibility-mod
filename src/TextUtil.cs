using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ATSAccessibility
{
    /// <summary>
    /// Cleans game-sourced strings for speech. Against the Storm's texts are TextMeshPro rich text:
    /// labels and descriptions carry tags (color, size, style, link) and icons
    /// (<c>&lt;sprite name="[mat raw] wood"&gt;</c>), and the game's number formats use typographic
    /// signs a speech synthesizer skips. Everything the mod speaks passes through
    /// <see cref="StripRichText"/>, so a screen never cleans text itself.
    ///
    /// What happens to a string:
    /// - An icon becomes the localized name of what it shows ("5 [wood icon]" reads "5 Wood"). When
    ///   the text right after the icon already says that name, as the game's "icon, name" pairs
    ///   do, the icon is dropped instead. An icon with no name is dropped.
    /// - Every other tag goes and its content stays: content inside a tag, sub and sup included, is
    ///   real text the sighted player reads.
    /// - The non-breaking hyphen and en dash the game uses as a minus sign before a number become a
    ///   plain minus. Arrows become the word for them. Non-breaking and zero-width spaces, list
    ///   bullets and brackets left empty by a dropped icon go.
    /// - Whitespace, line breaks included, collapses to single spaces.
    ///
    /// This file uses only the base class library, so the tests compile it without the game. The
    /// icon names come from the game: <see cref="ResolveIcon"/> is implemented beside the tooltip
    /// code in the module, and by a stand-in in the tests.
    /// </summary>
    public static partial class TextUtil
    {
        // <sprite name="x"> or <sprite name=x>, with any other attributes. An unquoted name may
        // hold spaces ("[mat raw] wood") and runs to the end of the tag.
        private static readonly Regex SpriteTag = new Regex(
            "<sprite\\b[^>]*?\\bname\\s*=\\s*(?:\"(?<q>[^\"]*)\"|(?<u>[^>]*))[^>]*>",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);
        // A further attribute after an unquoted name: <sprite name=wood tint=1>.
        private static readonly Regex TrailingAttribute = new Regex(@"\s+\w+\s*=.*$", RegexOptions.Compiled);
        // A tag opens with a letter, a slash or the colour shorthand's hash, so a bare "<" in
        // prose ("a < b", "->") is left alone.
        private static readonly Regex RichTextTag = new Regex("</?[a-zA-Z#][^<>]*>", RegexOptions.Compiled);
        private static readonly Regex LineBreakTag = new Regex(@"<br\s*/?>", RegexOptions.Compiled | RegexOptions.IgnoreCase);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);
        // "‑5" and "–5": the game's minus signs, only where a number follows.
        private static readonly Regex TypographicMinus = new Regex(@"[\u2011\u2013\u2212](?=\d)", RegexOptions.Compiled);
        private static readonly Regex Arrow = new Regex(@"\s*(?:->|\u2192)\s*", RegexOptions.Compiled);
        private static readonly Regex EmptyBrackets = new Regex(@"\(\s*\)|\[\s*\]", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunctuation = new Regex(@"\s+(?=[,.;:!?)\]])", RegexOptions.Compiled);
        private static readonly Regex SpaceAfterOpening = new Regex(@"(?<=[(\[])\s+", RegexOptions.Compiled);
        private static readonly Regex LeadingBullet = new Regex(@"(^|\n)\s*[\u2022\u25CF\u25E6\u2023]\s*", RegexOptions.Compiled);

        /// <summary>The name <see cref="ResolveIcon"/> is asked for an arrow written in text.</summary>
        public const string ArrowIcon = "arrow";

        // How far after an icon its own name counts as "already said".
        private const int NameLookahead = 40;

        /// <summary>The localized name of an icon, by the sprite name inside its tag. Leaves
        /// <paramref name="spoken"/> null for an icon that has no name to speak.</summary>
        static partial void ResolveIcon(string name, ref string spoken);

        /// <summary>A game string as clean speech, on one line. See the class remarks.</summary>
        public static string StripRichText(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            if (s.IndexOf('<') >= 0)
            {
                s = LineBreakTag.Replace(s, "\n");
                if (s.IndexOf("<sprite", System.StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string source = s;
                    s = SpriteTag.Replace(source, m => IconWord(source, m));
                }
                // Strip tags to nothing: real spaces in the text are preserved, and a tag can sit
                // inside a word ("<color=#fff>W</color>ood"), where a space would split it.
                s = RichTextTag.Replace(s, "");
            }
            s = Symbols(s);
            s = Whitespace.Replace(s, " ");
            return s.Trim();
        }

        /// <summary>A multi-line game string as its paragraphs, markup intact, blank lines
        /// dropped. Each is cleaned when it is spoken.</summary>
        public static IEnumerable<string> Paragraphs(string s)
        {
            if (string.IsNullOrEmpty(s)) yield break;
            if (s.IndexOf('<') >= 0) s = LineBreakTag.Replace(s, "\n");
            foreach (string part in s.Split('\n'))
            {
                if (string.IsNullOrWhiteSpace(StripRichText(part))) continue;
                yield return part.Trim();
            }
        }

        /// <summary>The sprite names of the icons in a game string, in order.</summary>
        public static IEnumerable<string> IconsIn(string s)
        {
            if (string.IsNullOrEmpty(s) || s.IndexOf("<sprite", System.StringComparison.OrdinalIgnoreCase) < 0) yield break;
            foreach (Match m in SpriteTag.Matches(s))
            {
                string name = SpriteName(m);
                if (name.Length > 0) yield return name;
            }
        }

        private static string SpriteName(Match m)
        {
            if (m.Groups["q"].Success) return m.Groups["q"].Value.Trim();
            return TrailingAttribute.Replace(m.Groups["u"].Value, "").Trim();
        }

        // What an icon tag becomes: its name between spaces, or one space when it has no name or
        // the text after it says the name already.
        private static string IconWord(string source, Match m)
        {
            string spoken = null;
            ResolveIcon(SpriteName(m), ref spoken);
            if (string.IsNullOrWhiteSpace(spoken)) return " ";
            if (SaysNext(source, m.Index + m.Length, spoken)) return " ";
            return " " + spoken + " ";
        }

        // Whether the text following position `from`, up to the next icon or line end, says `name`
        // as whole words within the lookahead.
        private static bool SaysNext(string source, int from, string name)
        {
            int end = source.IndexOf("<sprite", from, System.StringComparison.OrdinalIgnoreCase);
            if (end < 0) end = source.Length;
            int lineEnd = source.IndexOf('\n', from);
            if (lineEnd >= 0 && lineEnd < end) end = lineEnd;
            string following = RichTextTag.Replace(source.Substring(from, end - from), "").TrimStart();
            if (following.Length > NameLookahead + name.Length) following = following.Substring(0, NameLookahead + name.Length);

            return SaysName(following, name);
        }

        /// <summary>Whether a text says a name as whole words, ignoring case ("Wood" is not said
        /// by "Woodcutters").</summary>
        public static bool SaysName(string text, string name)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name)) return false;
            int at = text.IndexOf(name, System.StringComparison.OrdinalIgnoreCase);
            while (at >= 0)
            {
                bool startsWord = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
                int after = at + name.Length;
                bool endsWord = after >= text.Length || !char.IsLetterOrDigit(text[after]);
                if (startsWord && endsWord) return true;
                at = text.IndexOf(name, at + 1, System.StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }

        private static string Symbols(string s)
        {
            bool plain = true;
            for (int i = 0; i < s.Length && plain; i++)
            {
                char c = s[i];
                if (c > 0x7F || c == '-' || c == '(' || c == '[' || c == ' ') plain = false;
            }
            if (plain) return s;

            s = s.Replace('\u00A0', ' ').Replace('\u202F', ' ').Replace("\u200B", "").Replace("\uFEFF", "");
            s = TypographicMinus.Replace(s, "-");
            s = LeadingBullet.Replace(s, "$1");
            if (s.IndexOf("->", System.StringComparison.Ordinal) >= 0 || s.IndexOf('\u2192') >= 0)
            {
                string word = null;
                ResolveIcon(ArrowIcon, ref word);
                s = Arrow.Replace(s, string.IsNullOrWhiteSpace(word) ? " " : " " + word + " ");
            }
            s = EmptyBrackets.Replace(s, "");
            s = SpaceBeforePunctuation.Replace(s, "");
            s = SpaceAfterOpening.Replace(s, "");
            return s;
        }

        /// <summary>Fold accents away for matching ("Séance" matches "seance"); ligatures œ/æ expand.
        /// Ported from OniAccess (VisionNotIncluded) with permission.</summary>
        public static string RemoveDiacritics(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            var decomposed = text.Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(decomposed.Length);
            for (int i = 0; i < decomposed.Length; i++)
            {
                char c = decomposed[i];
                switch (c)
                {
                    case 'œ': case 'Œ': sb.Append("oe"); break;
                    case 'æ': case 'Æ': sb.Append("ae"); break;
                    default:
                        if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                            sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
