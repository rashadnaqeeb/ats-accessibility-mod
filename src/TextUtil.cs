using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace ATSAccessibility
{
    /// <summary>
    /// Cleans game-sourced strings for speech. Against the Storm's texts are TextMeshPro rich text:
    /// labels and descriptions carry tags (color, size, sprite, style, link), so the tags are
    /// stripped before speaking. Tags go and their content stays: TextMeshPro content inside a tag,
    /// sub and sup included, is real text the sighted player reads.
    /// </summary>
    public static class TextUtil
    {
        private static readonly Regex RichTextTag = new Regex("<[^>]+>", RegexOptions.Compiled);
        private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

        public static string StripRichText(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            // Strip tags to nothing: real spaces in the text are preserved, and a tag can sit
            // inside a word ("<color=#fff>W</color>ood"), where a space would split it.
            s = RichTextTag.Replace(s, "");
            s = Whitespace.Replace(s, " ");
            return s.Trim();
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
