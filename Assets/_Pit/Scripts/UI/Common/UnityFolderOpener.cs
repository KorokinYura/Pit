using System;
using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>Opens a folder through <see cref="Application.OpenURL"/>, as an escaped file URI, so spaces and Cyrillic in the path work.</summary>
    public sealed class UnityFolderOpener : IFolderOpener
    {
        public void Open(string folder)
        {
            Application.OpenURL(UrlOf(folder));
        }

        /// <summary>The folder's escaped file URI (file:///C:/My%20Saves/...).</summary>
        public string UrlOf(string folder)
        {
            return new Uri(folder).AbsoluteUri;
        }
    }
}
