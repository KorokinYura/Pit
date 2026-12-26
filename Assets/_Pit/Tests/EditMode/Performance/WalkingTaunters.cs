using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// Members of the watched group on manual control that walk up and down the first corridor of a walled crowd location and
    /// taunt by hand in turns, so that their taunts hold on enemies whose target moves (one on autobattle stands and fights).
    /// </summary>
    public sealed class WalkingTaunters
    {
        private const int TurnTicks = 40;
        private const int TauntTicks = 15;
        private const float Row = 3f;
        private const float LeftEnd = 6f;
        private const float RightEnd = 22f;

        private readonly Entity[] _walkers;
        private readonly string _location;
        private readonly int _slot;
        private readonly bool _taunts;

        /// <param name="slot">The skill-bar slot the taunt is in.</param>
        /// <param name="taunts">False: they only walk.</param>
        public WalkingTaunters(SimTestWorld sim, Entity group, Entity[] walkers, string location, int slot, bool taunts)
        {
            _walkers = walkers;
            _location = location;
            _slot = slot;
            _taunts = taunts;
            sim.Observe(group);
            foreach (var walker in walkers)
            {
                sim.SetControlMode(walker, ControlMode.Manual);
                sim.EntityManager.SetComponentData(walker, new AutoAttack { IsOn = false });
            }
        }

        /// <summary>Before a tick: the orders and the taunt that are due in it.</summary>
        public void Order(SimTestWorld sim, int tick)
        {
            if (tick % TurnTicks == 0)
            {
                var end = new float2(tick / TurnTicks % 2 == 0 ? RightEnd : LeftEnd, Row);
                foreach (var walker in _walkers)
                {
                    sim.Queue(new ManualMoveRequest { Character = walker, Position = sim.ToWorld(_location, end) });
                }
            }

            if (_taunts && tick % TauntTicks == 0)
            {
                sim.Queue(new UseSkillBarSlotRequest { Character = _walkers[tick / TauntTicks % _walkers.Length], Slot = _slot, SkillId = new ContentId(TauntContent.Taunt) });
            }
        }
    }
}
