using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Who leads a group in its location, found by taking its members in order: the first one alive there and not on its
    /// way back after a Rejoin (Rejoining), or, when every living member is on its way, the first living one. The one
    /// place this rule lives.
    /// </summary>
    public struct LeaderChoice
    {
        /// <summary>Of the members taken so far; Entity.Null while none is alive there.</summary>
        public Entity Leader { get; private set; }

        /// <summary>The members after this can't change it.</summary>
        public bool IsSettled { get; private set; }

        public void Take(Entity character, bool isAliveThere, bool isRejoining)
        {
            if (IsSettled || !isAliveThere || (isRejoining && Leader != Entity.Null))
            {
                return;
            }

            Leader = character;
            IsSettled = !isRejoining;
        }
    }
}
