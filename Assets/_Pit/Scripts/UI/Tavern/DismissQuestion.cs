namespace Pit.UI.Tavern
{
    /// <summary>What the tavern asks before a dismissal, in the shared dialog.</summary>
    public readonly struct DismissQuestion
    {
        public const string Title = "Dismiss";

        public string Of(string name, int level)
        {
            return $"Dismiss {name}, level {level}?\nThis can't be undone. Its items go to the stash.";
        }
    }
}
