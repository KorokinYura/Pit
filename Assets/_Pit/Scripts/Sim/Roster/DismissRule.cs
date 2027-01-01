using Pit.Sim.Items;
using Pit.Sim.Locations;
using Unity.Collections;

namespace Pit.Sim.Roster
{
    /// <summary>DismissRule's answer, in the order it checks; each refusal has its words (ReasonOf).</summary>
    public enum DismissCheck
    {
        Allowed = 0,
        /// <summary>No such character, or one dismissed already.</summary>
        Gone = 10,
        /// <summary>Its group is out in a location.</summary>
        Away = 20,
        HubClosed = 30,
        /// <summary>Its group waits to go back into its location after a load (ReenterLocation).</summary>
        Reentering = 40,
        Dead = 50,
        /// <summary>There is no other character.</summary>
        Last = 60,
        /// <summary>The stash can't take all it has on it.</summary>
        NoRoom = 70,
    }

    /// <summary>What DismissRule asks about a character; default for one that doesn't exist.</summary>
    public struct DismissFacts
    {
        public bool IsCharacter;
        public bool IsAway;
        public bool IsReentering;
        public bool IsDead;
    }

    /// <summary>
    /// Whether a character may go for good now. DismissCharacterSystem asks it once per request, with the count and the
    /// stash as the requests before it left them, and the tavern window asks the same call (the HireRule precedent).
    /// </summary>
    public readonly struct DismissRule
    {
        /// <param name="characterCount">Every character there is, this one, the dead and those away too.</param>
        /// <param name="items">The character's; not read for one that doesn't exist.</param>
        public DismissCheck Check(in DismissFacts character, bool isHubOpen, int characterCount, in CarriedItems items, InventoryEditor stash)
        {
            if (!character.IsCharacter)
            {
                return DismissCheck.Gone;
            }

            if (character.IsAway)
            {
                return DismissCheck.Away;
            }

            if (!isHubOpen)
            {
                return DismissCheck.HubClosed;
            }

            if (character.IsReentering)
            {
                return DismissCheck.Reentering;
            }

            if (character.IsDead)
            {
                return DismissCheck.Dead;
            }

            if (characterCount <= 1)
            {
                return DismissCheck.Last;
            }

            return items.Fit(stash) ? DismissCheck.Allowed : DismissCheck.NoRoom;
        }

        /// <summary>A refusal's words; empty for Allowed.</summary>
        public FixedString128Bytes ReasonOf(DismissCheck answer)
        {
            FixedString128Bytes reason = default;
            switch (answer)
            {
                case DismissCheck.Gone:
                    reason = RosterRefusals.DismissGone;
                    break;
                case DismissCheck.Away:
                    reason = RosterRefusals.DismissAway;
                    break;
                case DismissCheck.HubClosed:
                    reason = LocationRefusals.HubClosed;
                    break;
                case DismissCheck.Reentering:
                    reason = RosterRefusals.DismissReentering;
                    break;
                case DismissCheck.Dead:
                    reason = RosterRefusals.DismissDead;
                    break;
                case DismissCheck.Last:
                    reason = RosterRefusals.DismissLast;
                    break;
                case DismissCheck.NoRoom:
                    reason = RosterRefusals.DismissNoRoom;
                    break;
            }

            return reason;
        }
    }
}
