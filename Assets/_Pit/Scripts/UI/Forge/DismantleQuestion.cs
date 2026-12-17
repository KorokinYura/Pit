using System.Text;
using Pit.UI.Common;

namespace Pit.UI.Forge
{
    /// <summary>The Dismantle tab's question: "Dismantle 3 items into 12 crystals?", and that enhanced items lose their levels.</summary>
    public sealed class DismantleQuestion
    {
        private const string Enhanced = "Enhanced items lose their levels.";

        private readonly StringBuilder _text = new StringBuilder(96);

        /// <param name="hasEnhanced">An enhanced item is among the lines.</param>
        public string Of(int count, long crystals, bool hasEnhanced)
        {
            var number = default(NumberText);
            _text.Clear().Append("Dismantle ");
            number.AppendGrouped(_text, count).Append(count == 1 ? " item into " : " items into ");
            number.AppendGrouped(_text, crystals).Append(crystals == 1 ? " crystal?" : " crystals?");
            if (hasEnhanced)
            {
                _text.Append('\n').Append(Enhanced);
            }

            return _text.ToString();
        }
    }
}
