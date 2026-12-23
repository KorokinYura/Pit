using System;
using System.Collections.Generic;
using System.Linq;
using Pit.Tests.Support;

namespace Pit.Tests.Performance
{
    /// <summary>
    /// What the tanks of a <see cref="CrowdRun"/> fight with and how much its rats survive. As it is made: bare hands, the
    /// basic attack alone and the crowd content's rats.
    /// </summary>
    public sealed class CrowdArms
    {
        /// <summary>The item in every tank's main hand; empty for none. With the short bow the crowd shoots (<see cref="IsShooting"/>).</summary>
        public string Weapon = string.Empty;
        /// <summary>Shipped active skills every tank loops, with mana for all of them.</summary>
        public string[] Looped = Array.Empty<string>();
        /// <summary>More of them that only every second tank loops.</summary>
        public string[] LoopedByEverySecond = Array.Empty<string>();
        /// <summary>Shipped passives every tank knows that upgrade those skills.</summary>
        public string[] Upgrades = Array.Empty<string>();
        /// <summary>Every tank holds its basic attack back between those skills.</summary>
        public bool HoldsBackBasicAttack;
        /// <summary>0: the crowd content's.</summary>
        public int RatMaxHp;

        /// <summary>
        /// Every tank picks a target of its own, every second zone's rat shoots the bow's shot too, the shots are made longer
        /// and faster, and the rats are slower and see a player only <see cref="CrowdRun.ArcherAggroRange"/> away.
        /// </summary>
        public bool IsShooting => Weapon == BowContent.ShortBow;

        /// <summary>Every shipped skill the crowd's content needs.</summary>
        public IEnumerable<string> Skills => Looped.Concat(LoopedByEverySecond).Concat(Upgrades);
    }
}
