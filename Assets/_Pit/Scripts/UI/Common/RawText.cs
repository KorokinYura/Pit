using System.Text;

namespace Pit.UI.Common
{
    /// <summary>
    /// The content's own words (a description, a name) written into a text that reads markup, the item card's or the
    /// tooltip's body, as they are: inside noparse, so nothing in them is read as a tag. Content may not contain the closing
    /// "&lt;/noparse&gt;" (ContentUiFieldsTests). <c>default(RawText)</c> is enough to call it.
    /// </summary>
    public readonly struct RawText
    {
        private const string Open = "<noparse>";
        private const string Close = "</noparse>";

        /// <summary>Nothing for an empty text.</summary>
        public StringBuilder Append(StringBuilder text, string words)
        {
            return words.Length > 0 ? text.Append(Open).Append(words).Append(Close) : text;
        }

        /// <summary>The same as a string, for a text built once (it allocates).</summary>
        public string Of(string words)
        {
            return words.Length > 0 ? Open + words + Close : words;
        }
    }
}
