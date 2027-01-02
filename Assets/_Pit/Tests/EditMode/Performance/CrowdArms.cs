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
        /// <summary>In its place in the hand of every tank that loops <see cref="LoopedByEverySecond"/>; empty for the same.</summary>
        public string WeaponOfEverySecond = string.Empty;
        /// <summary>A second such weapon in every tank's off hand, so its basic attack is two blows (<see cref="CrowdRun.SecondBlows"/>).</summary>
        public bool IsPair;
        /// <summary>With <see cref="IsPair"/>, two swords: every tank knows the test content's Parry, with <see cref="ParryCounts.ChancePermille"/> for both its chances.</summary>
        public bool IsParrying;
        /// <summary>The shipped shield in every tank's off hand, beside a spear with the passive for it among <see cref="Upgrades"/>; empty for none.</summary>
        public string Shield = string.Empty;
        /// <summary>A shipped toggle every tank has switched on, with mana for it, from before the warm-up (<see cref="CrowdRun.Blocks"/>); empty for none.</summary>
        public string Stance = string.Empty;
        /// <summary>The rats are as <see cref="AreRatsShooting"/> says, whatever the tanks hold.</summary>
        public bool IsShotAt;
        /// <summary>Shipped active skills every tank loops, with mana for all of them.</summary>
        public string[] Looped = Array.Empty<string>();
        /// <summary>More of them that only every second tank loops.</summary>
        public string[] LoopedByEverySecond = Array.Empty<string>();
        /// <summary>Shipped passives every tank knows that upgrade those skills.</summary>
        public string[] Upgrades = Array.Empty<string>();
        /// <summary>Every tank's auto-attack is off: it waits between those skills.</summary>
        public bool IsAutoAttackOff;
        /// <summary>The looped skills' cooldown; 0: as shipped. A shooting crowd's looped shots have their own.</summary>
        public int LoopedCooldownTicks;
        /// <summary>
        /// Above 0 members of every group die by schedule, so that up to this many bodies lie in each, and every tank has the
        /// resurrection and its scroll on the bar (<see cref="CrowdFalls"/>); it needs the staff in its hand
        /// (<see cref="ReviveContent.Staff"/>).
        /// </summary>
        public int BodiesPerGroup;
        /// <summary>Whether those two slots are looped: false for the same crowd whose dead nobody raises.</summary>
        public bool LoopsRaising = true;
        /// <summary>Whether a taunt among <see cref="Looped"/> is used: false for the same crowd that has it on the bar and never taunts.</summary>
        public bool LoopsTaunt = true;
        /// <summary>
        /// Every tank is under manual control without an order and with its auto-attack on, which looks as far as autobattle does
        /// (<see cref="CrowdRun.AssertManual"/>).
        /// </summary>
        public bool IsManual;
        /// <summary>With <see cref="IsManual"/>: every tank holds its place, so it walks to nobody.</summary>
        public bool IsHoldingPlace;
        /// <summary>0: the crowd content's.</summary>
        public int RatMaxHp;
        /// <summary>Every rat is of one clan and helps from as far as the shipped ones do (<see cref="CrowdRun.ClanAssistRange"/>).</summary>
        public bool AreRatsOneClan;
        /// <summary>Every rat has a boar's charge (<see cref="BoarContent"/>), ready again as often as the looped skills.</summary>
        public bool AreRatsCharging;
        /// <summary>That charge is a leap at the farthest tank (SkillDefinition.PicksFarthest), from as far as the pack leader's (<see cref="PackContent"/>).</summary>
        public bool AreChargesAtTheFarthest;
        /// <summary>Damage over time of three kinds lands on every rat again and again (<see cref="CrowdWounds"/>).</summary>
        public bool IsWounding;
        /// <summary>
        /// The tanks are Clerics, one group in one location: their health and mana are set before every tick, and only some of
        /// them know the gift of mana among <see cref="Looped"/> (<see cref="CrowdCare"/>).
        /// </summary>
        public bool IsCaring;

        /// <summary>
        /// The tanks shoot: every one picks a target of its own, and the rats are as <see cref="AreRatsShooting"/> says.
        /// </summary>
        public bool IsShooting => Weapon == BowContent.ShortBow;

        /// <summary>
        /// Every second zone's rat shoots the bow's shot, which is made longer and faster, and all rats are slower and see a player
        /// only <see cref="CrowdRun.ArcherAggroRange"/> away.
        /// </summary>
        public bool AreRatsShooting => IsShooting || IsShotAt;

        /// <summary>The tanks die by schedule and can raise their dead.</summary>
        public bool IsFalling => BodiesPerGroup > 0;

        /// <summary>The tanks have the shipped taunt on the bar, looped or not (<see cref="LoopsTaunt"/>).</summary>
        public bool IsTaunting => Looped.Contains(TauntContent.Taunt);

        /// <summary>The tanks loop the shipped force wave.</summary>
        public bool IsPushing => Looped.Contains(PushContent.Wave);

        /// <summary>The tanks loop the shipped Ice spikes.</summary>
        public bool IsSpiking => Looped.Contains(MageContent.IceSpikes);

        /// <summary>The tanks loop the shipped charge, or the rats charge.</summary>
        public bool IsCharging => AreRatsCharging || Looped.Contains(ChargeContent.Charge);

        /// <summary>Every item a main hand of the crowd holds.</summary>
        public IEnumerable<string> Weapons => new[] { Weapon, WeaponOfEverySecond }.Where(weapon => weapon.Length > 0);

        /// <summary>Every shipped skill the crowd's content needs.</summary>
        public IEnumerable<string> Skills => Looped.Concat(LoopedByEverySecond).Concat(Upgrades).Concat(Stance.Length > 0 ? new[] { Stance } : Array.Empty<string>());

        /// <summary>Whether the tank of this index loops <see cref="LoopedByEverySecond"/> too.</summary>
        public bool IsEverySecond(int index) => index % 2 == 0;

        public string WeaponOf(int index) => IsEverySecond(index) && WeaponOfEverySecond.Length > 0 ? WeaponOfEverySecond : Weapon;
    }
}
