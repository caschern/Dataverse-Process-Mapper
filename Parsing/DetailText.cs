using System.Globalization;
using System.Xml.Linq;

namespace DataverseProcessMapper.Parsing
{
    /// <summary>
    /// Shared cleanup for detail values: XML-shaped strings (fetchXml, layoutXml…)
    /// are pretty-printed with indentation; everything else is collapsed to a
    /// single line.
    ///
    /// Values are kept whole up to a generous safety cap, because the HTML and
    /// Markdown exports are documentation: a Parse JSON schema or an HTTP body
    /// cut off part-way is a wrong answer for whoever (or whatever AI) reads
    /// it. The details pane, which can't lay out a huge cell, shortens only
    /// what it displays (<see cref="ForDisplay"/>), and still copies the whole.
    /// </summary>
    internal static class DetailText
    {
        // Far past any real schema or expression; it only stops a pathological
        // blob (an inline base64 file, say) from bloating every export.
        private const int MaxLength = 100000;

        // What the details pane shows of a value before the cut-off note.
        private const int DisplayLength = 4000;
        private const int DisplayXmlLength = 20000; // whole fetchXml stays readable

        private const string CutNote = " more characters)";

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;

            var pretty = TryFormatXml(s);
            if (pretty != null) return Cap(pretty, MaxLength);

            return Cap(s.Replace("\r", " ").Replace("\n", " "), MaxLength);
        }

        /// <summary>
        /// The value as the details pane should show it: shortened with a note
        /// saying how much is left out, so a cut is never mistaken for the end.
        /// </summary>
        public static string ForDisplay(string s)
        {
            if (string.IsNullOrEmpty(s)) return s;
            return Cap(s, s.IndexOf('\n') >= 0 ? DisplayXmlLength : DisplayLength);
        }

        /// <summary>True when <see cref="Clean"/> or <see cref="ForDisplay"/> cut the value short.</summary>
        public static bool IsCut(string s)
            => !string.IsNullOrEmpty(s) && s.EndsWith(CutNote, System.StringComparison.Ordinal)
               && s.IndexOf("… (", System.StringComparison.Ordinal) >= 0;

        /// <summary>Indented multi-line rendering when the value parses as XML, else null.</summary>
        private static string TryFormatXml(string s)
        {
            var trimmed = s.TrimStart();
            if (trimmed.Length == 0 || trimmed[0] != '<') return null;
            try
            {
                return XElement.Parse(s).ToString(); // ToString() indents
            }
            catch
            {
                return null; // looked like XML but wasn't — leave as-is
            }
        }

        private static string Cap(string s, int max)
        {
            if (s.Length <= max) return s;
            var head = Head(s, max);
            return head + "… (" + (s.Length - head.Length).ToString("N0", CultureInfo.InvariantCulture) + CutNote;
        }

        // Every cut of user text goes through Head/Tail: a plain Substring can
        // split an emoji's surrogate pair, and the lone half left behind becomes
        // U+FFFD in SVG/HTML/Markdown and makes Uri.EscapeDataString throw on a
        // file name.

        /// <summary>At most the first <paramref name="length"/> chars, one fewer rather than half an emoji.</summary>
        public static string Head(string s, int length)
        {
            if (s.Length <= length) return s;
            if (length <= 0) return "";
            if (char.IsHighSurrogate(s[length - 1])) length--;
            return s.Substring(0, length);
        }

        /// <summary>At most the last <paramref name="length"/> chars, one fewer rather than half an emoji.</summary>
        public static string Tail(string s, int length)
        {
            if (s.Length <= length) return s;
            if (length <= 0) return ""; // s[s.Length] below would be out of range
            int start = s.Length - length;
            if (char.IsLowSurrogate(s[start])) start++;
            return s.Substring(start);
        }
    }
}
