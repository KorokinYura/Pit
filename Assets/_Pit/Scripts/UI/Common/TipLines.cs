using System;
using System.Text;

namespace Pit.UI.Common
{
    /// <summary>A grid's tooltip lines written by a method of their owner, made once with it.</summary>
    public sealed class TipLines : IItemTipLines
    {
        private readonly Action<int, StringBuilder> _write;

        public TipLines(Action<int, StringBuilder> write)
        {
            _write = write;
        }

        public void Write(int view, StringBuilder text)
        {
            _write(view, text);
        }
    }
}
