using System;
using UnityEngine;

namespace Pit.ContentAssets
{
    /// <summary>One work of others in the game, as the main menu's credits name it.</summary>
    [Serializable]
    public sealed class CreditEntry
    {
        [Tooltip("The work's own name.")]
        public string Title = "";
        [Tooltip("Who made it, as they ask to be named.")]
        public string Author = "";
        [Tooltip("The license's short name with its version, such as \"CC BY 4.0\".")]
        public string License = "";
        [Tooltip("The license's text; https only.")]
        public string LicenseUrl = "";
        [Tooltip("Where the work is from; https only.")]
        public string SourceUrl = "";
        [Tooltip("What we changed in it; empty: nothing.")]
        [TextArea]
        public string Changes = "";
    }
}
