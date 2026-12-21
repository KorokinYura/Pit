using System;
using System.Text;

namespace Pit.UI.Common
{
    /// <summary>
    /// Words that are not markup (the content's, a description, a name; a player's, a character's name) written into a text
    /// that reads markup, the item card's or the tooltip's body or name, as they are: inside noparse, so nothing in them is
    /// read as a tag. TMP ends a noparse at any closing tag named noparse, in any case and with anything after the name
    /// ("&lt;/noparse &gt;", "&lt;/NOPARSE x&gt;", "&lt;/noparse=1&gt;"), so every "&lt;/noparse" in the words is split after
    /// its "&lt;/nopars" by a closed and reopened noparse: neither half is that tag.
    /// <c>default(RawText)</c> is enough to call it.
    /// </summary>
    public readonly struct RawText
    {
        private const string Open = "<noparse>";
        private const string Close = "</noparse>";
        // A closing tag's start that TMP reads as noparse's whatever follows it, and how much of it stays before the split.
        private const string CloseName = "</noparse";
        private const int KeptOfCloseName = 8;

        /// <summary>Nothing for an empty text.</summary>
        public StringBuilder Append(StringBuilder text, string words)
        {
            if (words.Length == 0)
            {
                return text;
            }

            text.Append(Open);
            int from = 0;
            for (int end = words.IndexOf(CloseName, from, StringComparison.OrdinalIgnoreCase); end >= 0; end = words.IndexOf(CloseName, from, StringComparison.OrdinalIgnoreCase))
            {
                // "</nopars" ends at the "<" of the closing noparse after it, so it is no tag; what follows its "e" is plain.
                int split = end + KeptOfCloseName;
                text.Append(words, from, split - from).Append(Close).Append(Open);
                from = split;
            }

            return text.Append(words, from, words.Length - from).Append(Close);
        }

        /// <summary>
        /// The same for a short text that is seldom markup (a tooltip's name), inside noparse only when it has a "&lt;", where
        /// all markup starts; so a plain name stays plain to whoever reads the text.
        /// </summary>
        public StringBuilder AppendName(StringBuilder text, string words)
        {
            return words.IndexOf('<') >= 0 ? Append(text, words) : text.Append(words);
        }

        /// <summary>The same as a string, for a text built once (it allocates).</summary>
        public string Of(string words)
        {
            return Append(new StringBuilder(), words).ToString();
        }
    }
}
