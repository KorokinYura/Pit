using System;
using System.Collections.Generic;
using Pit.UI.Common;

namespace Pit.Tests.Support
{
    /// <summary>A link opener that opens no browser: it writes down the addresses it was asked for.</summary>
    public sealed class RecordingLinkOpener : ILinkOpener
    {
        public List<string> Opened { get; } = new List<string>();

        public void Open(Uri address)
        {
            Opened.Add(address.AbsoluteUri);
        }
    }
}
