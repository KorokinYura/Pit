using System;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>Opens a page through <see cref="Application.OpenURL"/>.</summary>
    public sealed class UnityLinkOpener : ILinkOpener
    {
        public void Open(Uri address)
        {
            Application.OpenURL(address.AbsoluteUri);
        }
    }
}
