using System.Collections.Generic;
using Pit.UI.Common;

namespace Pit.Tests.Support
{
    /// <summary>A folder opener that opens nothing: it writes down the folders it was asked for.</summary>
    public sealed class RecordingFolderOpener : IFolderOpener
    {
        public List<string> Opened { get; } = new List<string>();

        public void Open(string folder)
        {
            Opened.Add(folder);
        }
    }
}
