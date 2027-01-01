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
        /// <summary>The group is the command's Target, as for the rest.</summary>
        SendGroup = 60,
        RecallGroup = 70,
        RejoinGroup = 80,
        DisbandGroup = 90,
        GroupMode = 100,
        /// <summary>The ally is the command's Target.</summary>
        Follow = 110,
        Stop = 120,
        /// <summary>The NPC is the command's Target.</summary>
        Approach = 130,
        UseBagItem = 140,
    }
}
