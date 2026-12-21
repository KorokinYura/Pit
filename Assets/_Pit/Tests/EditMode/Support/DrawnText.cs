using TMPro;

namespace Pit.Tests.Support
{
    /// <summary>
    /// A text as it is drawn: its markup read and gone (a rich text's color tags, the noparse round the content's words).
    /// For the bodies that read markup, the item card's and the tooltip's.
    /// </summary>
    public readonly struct DrawnText
    {
        public string Of(TMP_Text text)
        {
            text.ForceMeshUpdate();
            return text.GetParsedText();
        }
    }
}
