namespace Pit.Tests.Support
{
    public enum SentCommandKind
    {
        Other = 0,
        Move = 10,
        Attack = 20,
        ControlMode = 30,
        UseSlot = 40,
        /// <summary>The group is the command's Target.</summary>
        ObserveGroup = 50,
    }
}
