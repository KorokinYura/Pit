using System;

namespace Pit.UI.Common
{
    /// <summary>Opens a web page in the system's browser; a seam, so tests open nothing. Whoever asks has checked the address.</summary>
    public interface ILinkOpener
    {
        void Open(Uri address);
    }
}
