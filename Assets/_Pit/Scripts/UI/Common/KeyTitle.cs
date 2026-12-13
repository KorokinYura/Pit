namespace Pit.UI.Common
{
    /// <summary>A control's name with the keys that do what it does, as its tooltip's title: "Inventory (I, Tab)". <c>default(KeyTitle)</c> is enough to call it.</summary>
    public readonly struct KeyTitle
    {
        /// <param name="keys">The keys as <c>KeyNames</c> writes them; "" for none, and the name stays alone.</param>
        public string Of(string name, string keys)
        {
            return keys.Length == 0 ? name : $"{name} ({keys})";
        }
    }
}
