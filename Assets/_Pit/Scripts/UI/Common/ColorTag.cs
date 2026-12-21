using UnityEngine;

namespace Pit.UI.Common
{
    /// <summary>
    /// The markup that colors a part of a text that reads markup: "&lt;color=#rrggbbaa&gt;" … <see cref="End"/>. Made once
    /// per color and kept (<c>ColorUtility.ToHtmlStringRGBA</c> allocates). <c>default(ColorTag)</c> is enough to call it.
    /// </summary>
    public readonly struct ColorTag
    {
        public const string End = "</color>";

        public string Of(Color color)
        {
            return $"<color=#{ColorUtility.ToHtmlStringRGBA(color)}>";
        }
    }
}
