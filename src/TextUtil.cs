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
    ///   the text right after or just before the icon already says that name, as the game's
    ///   "icon, name" and "name (icon)" pairs do, the icon is dropped instead. An inflected form
    ///   of the name counts. An icon with no name is dropped.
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
        private static readonly Regex EmptyBrackets = new Regex(@"\(\s*\)|\[\s*\]|（\s*）", RegexOptions.Compiled);
        private static readonly Regex SpaceBeforePunctuation = new Regex(@"\s+(?=[,.;:!?)\]])", RegexOptions.Compiled);
        private static readonly Regex SpaceAfterOpening = new Regex(@"(?<=[(\[])\s+", RegexOptions.Compiled);
        private static readonly Regex LeadingBullet = new Regex(@"(^|\n)\s*[\u2022\u25CF\u25E6\u2023]\s*", RegexOptions.Compiled);

        /// <summary>The name <see cref="ResolveIcon"/> is asked for an arrow written in text.</summary>
        public const string ArrowIcon = "arrow";

        // How far after and before an icon its own name counts as "already said", and the
        // shortest word an inflected form is recognized for.
        private const int NameLookahead = 40;
        private const int NameLookbehind = 16;
        private const int MinStemWord = 4;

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

        /// <summary>A cleaned text's first sentence, without its full stop. The stop of a short form
        /// or an ordinal ("5 оч. репутации", "2. úroveň") does not end it.</summary>
        public static string FirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var end = SentenceEnd.Match(text);
            return (end.Success ? text.Substring(0, end.Index) : text).TrimEnd('.', '\u3002', ' ');
        }

        private static readonly Regex SentenceEnd = new Regex(@"\. (?![\p{Ll}\d])|\u3002", RegexOptions.Compiled);

        /// <summary>A cleaned text without its first sentence, its last full stop and brackets around
        /// all that is left: what an effect does, where the game's description starts with a
        /// sentence of flavour. The whole text when it is one sentence.</summary>
        public static string AfterFirstSentence(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var end = SentenceEnd.Match(text);
            string rest = end.Success ? text.Substring(end.Index + end.Length).TrimEnd('.', '\u3002', ' ') : "";
            if (rest.Length == 0) return text.TrimEnd('.', '\u3002', ' ');
            return rest[0] == '(' && rest.IndexOf(')') == rest.Length - 1 ? rest.Substring(1, rest.Length - 2) : rest;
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

        /// <summary>Whether a paragraph of the game's text is a heading in it: all of it bold or
        /// underlined, and no sentence.</summary>
        public static bool IsHeading(string paragraph)
        {
            if (paragraph == null || !HeadingMarkup.IsMatch(paragraph)) return false;
            string said = StripRichText(paragraph);
            return said.Length > 0 && said.Length <= 80 && !said.EndsWith(".") && !said.EndsWith("\u3002");
        }

        private static readonly Regex HeadingMarkup =
            new Regex(@"^(?:<[bu]>\s*)+(?:(?!</[bu]>).)+(?:</[bu]>\s*)+[:\uff1a]?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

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
        // the text beside it says the name already.
        private static string IconWord(string source, Match m)
        {
            string spoken = null;
            ResolveIcon(SpriteName(m), ref spoken);
            if (string.IsNullOrWhiteSpace(spoken)) return " ";
            if (SaysNext(source, m.Index + m.Length, spoken) || SaidBefore(source, m.Index, spoken)) return " ";
            return " " + spoken + " ";
        }

        // Whether the text following position `from`, up to the next icon or line end, mentions
        // `name` within the lookahead.
        private static bool SaysNext(string source, int from, string name)
        {
            int end = source.IndexOf("<sprite", from, System.StringComparison.OrdinalIgnoreCase);
            if (end < 0) end = source.Length;
            int lineEnd = source.IndexOf('\n', from);
            if (lineEnd >= 0 && lineEnd < end) end = lineEnd;
            string following = RichTextTag.Replace(source.Substring(from, end - from), "").TrimStart();
            if (following.Length > NameLookahead + name.Length) following = following.Substring(0, NameLookahead + name.Length);
            return Mentions(following, name);
        }

        // Whether the text just before position `to`, back to the previous icon or line start,
        // mentions `name`: the game also writes the word first and the icon after it, often in
        // brackets ("Dangerous Glades (icon)", "10 Seal Fragments icon").
        private static bool SaidBefore(string source, int to, string name)
        {
            if (to <= 0) return false;
            int from = 0;
            int previousIcon = source.LastIndexOf("<sprite", to - 1, System.StringComparison.OrdinalIgnoreCase);
            if (previousIcon >= 0)
            {
                int close = source.IndexOf('>', previousIcon);
                if (close >= 0 && close < to) from = close + 1;
            }
            int lineStart = source.LastIndexOf('\n', to - 1) + 1;
            if (lineStart > from) from = lineStart;
            string preceding = RichTextTag.Replace(source.Substring(from, to - from), "").TrimEnd();
            int window = NameLookbehind + name.Length;
            if (preceding.Length > window) preceding = preceding.Substring(preceding.Length - window);
            return Mentions(preceding, name);
        }

        // A text mentions a name when it says it as whole words, or says each of its words in
        // an inflected form, one after the other ("Mänteln" for "Mäntel", "Packs of trade goods"
        // for "Pack of Trade Goods"), or, in a script written without spaces, holds the name
        // anywhere.
        private static bool Mentions(string text, string name)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name)) return false;
            if (SaysName(text, name)) return true;
            if (Unspaced(name[0])) return text.IndexOf(name, System.StringComparison.OrdinalIgnoreCase) >= 0;

            string[] nameWords = Words(name);
            string[] textWords = Words(text);
            if (nameWords.Length == 0) return false;
            for (int start = 0; start + nameWords.Length <= textWords.Length; start++)
            {
                int matched = 0;
                while (matched < nameWords.Length && SameWord(textWords[start + matched], nameWords[matched])) matched++;
                if (matched == nameWords.Length) return true;
            }
            return false;
        }

        // Whether a word of the text is a form of a word of the name: the same word, or one that
        // shares most of its start and is at most a short ending longer. A short word must be
        // the same ("Wood" is not "Woodcutters", "Ale" is not "Alert").
        private static bool SameWord(string textWord, string nameWord)
        {
            if (string.Equals(textWord, nameWord, System.StringComparison.OrdinalIgnoreCase)) return true;
            if (nameWord.Length < MinStemWord) return false;
            int longer = System.Math.Min(3, System.Math.Max(1, nameWord.Length / 3));
            if (textWord.Length > nameWord.Length + longer) return false;
            int need = System.Math.Max(MinStemWord - 1, (nameWord.Length * 7 + 9) / 10);
            int shared = 0;
            while (shared < nameWord.Length && shared < textWord.Length
                && char.ToLowerInvariant(textWord[shared]) == char.ToLowerInvariant(nameWord[shared])) shared++;
            return shared >= need;
        }

        private static string[] Words(string text)
        {
            var words = new List<string>();
            int start = -1;
            for (int i = 0; i <= text.Length; i++)
            {
                bool inWord = i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '\'' || text[i] == '\u2019');
                if (inWord && start < 0) start = i;
                else if (!inWord && start >= 0)
                {
                    words.Add(text.Substring(start, i - start));
                    start = -1;
                }
            }
            return words.ToArray();
        }

        // Chinese, Japanese and Thai are written without spaces between words.
        private static bool Unspaced(char c) =>
            (c >= 0x0E00 && c <= 0x0E7F) || (c >= 0x2E80 && c <= 0x9FFF) || (c >= 0xF900 && c <= 0xFAFF);

        /// <summary>A heading or label without the colon some of the game's end in ("Read More:"),
        /// in any language's form of it. Null for null.</summary>
        public static string WithoutColon(string s) => s?.TrimEnd(' ', '\u00a0', ':', '\uff1a');

        /// <summary>Whether a text says a name as whole words, ignoring case ("Wood" is not said
        /// by "Woodcutters").</summary>
        public static bool SaysName(string text, string name) => IndexOfName(text, name) >= 0;

        /// <summary>Where a text says a name as whole words, ignoring case, or -1.</summary>
        public static int IndexOfName(string text, string name)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(name)) return -1;
            int at = text.IndexOf(name, System.StringComparison.OrdinalIgnoreCase);
            while (at >= 0)
            {
                bool startsWord = at == 0 || !char.IsLetterOrDigit(text[at - 1]);
                int after = at + name.Length;
                bool endsWord = after >= text.Length || !char.IsLetterOrDigit(text[after]);
                if (startsWord && endsWord) return at;
                at = text.IndexOf(name, at + 1, System.StringComparison.OrdinalIgnoreCase);
            }
            return -1;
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
