using System.Text;

namespace Pit.UI.Common
{
    /// <summary>
    /// A grid's slots' tooltip lines, made once with the view and forwarded to whichever page is shown; none while
    /// <see cref="Target"/> is null.
    /// </summary>
    public sealed class TipForward : IItemTipLines
    {
        public IItemTipLines? Target { get; set; }

        public void Write(int view, StringBuilder text)
        {
            Target?.Write(view, text);
        }
    }
}
