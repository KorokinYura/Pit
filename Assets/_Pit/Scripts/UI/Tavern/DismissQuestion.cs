namespace Pit.UI.Tavern
{
    /// <summary>What the tavern asks before a dismissal, in the shared dialog.</summary>
    public readonly struct DismissQuestion
    {
        public const string Title = "Dismiss";

        /// <param name="className">As the interface shows it; the sentence has it in lower case.</param>
        public string Of(string name, int level, string className)
        {
            return $"Dismiss {name}, level {level} {className.ToLowerInvariant()}?\nThis can't be undone. Its items go to the stash.";
        }
    }
}
