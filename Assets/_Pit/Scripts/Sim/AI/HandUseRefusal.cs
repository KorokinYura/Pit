using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Sim.AI
{
    /// <summary>
    /// Whether SkillUsability refuses a skill-bar slot or a bag's consumable used by hand, and the words the player reads for
    /// it: the one place of the words for the swing start's refusals (those for unmet requirements are
    /// SkillRequirements.NotMet, which a toggle's switch says too, and those for too little mana Mana.NotEnough: the bottom bar
    /// says both when an aiming ends; those for a blocked line are ShotLine.NotClear, which a strike with an aimed skill says
    /// too), asked at the click (ManualCommandSystem) and again when it is used (ManualOrders). <see cref="Stunned"/> is said
    /// for a stunned character's toggles too, by their switch and by a bar change that would switch one off
    /// (SwitchToggleSystem, SetSkillBarSlotSystem), and by the bottom bar when an aiming ends. Aiming with the mouse says
    /// <see cref="NoLongerRaisable"/>, <see cref="NoEnemyThere"/>, <see cref="NoAllyThere"/> and <see cref="KnowsSkill"/>
    /// too, for a click it doesn't send, and the bottom bar <see cref="NoneLeft"/> and <see cref="NobodyToRaise"/> when an
    /// aiming ends. ManualOrders takes <see cref="Unusable"/>, <see cref="TooFarToRaise"/>,
    /// <see cref="NoLongerRaisable"/>, <see cref="StrongerEffect"/>, <see cref="OutOfRange"/>, <see cref="TooClose"/>,
    /// <see cref="NoEnemyThere"/>, <see cref="NoAllyThere"/>, <see cref="KnowsSkill"/>, <see cref="NoClearWay"/>,
    /// <see cref="NoWayThere"/> and <see cref="NoRoomThere"/> from here too: all but the first and the last two, as ShotLine.NotClear, for what
    /// SkillHits.CollectStartTargets refuses once the target is settled and SkillUsability never returns. A use that names
    /// nothing for a skill that needs it is refused at the click alone (IsUnaimed), so none ever waits.
    /// </summary>
    public struct HandUseRefusal
    {
        /// <summary>The slot's skill or item is gone from content, or its skill is a toggle, which is switched and not used.</summary>
        public const string Unusable = "This slot can't be used.";

        /// <summary>A buff, and nothing more, that none of its targets would take (StrongerEffectActive, exclusive buffs).</summary>
        public const string StrongerEffect = "A stronger or longer effect of this kind is active.";

        /// <summary>The player named nobody for a skill or an item that raises a dead member: no body lay there to point at.</summary>
        public const string NobodyToRaise = "Nobody to raise here.";

        /// <summary>
        /// The dead member the player named lies out of range and the character doesn't walk there, since an order came after the
        /// use (UseWalk.Forbidden); no other one is raised instead.
        /// </summary>
        public const string TooFarToRaise = "Too far to raise.";

        /// <summary>The dead member the player named already gets up, or its body is gone; no other one is raised instead.</summary>
        public const string NoLongerRaisable = "This one can't be raised any more.";

        /// <summary>The same for the living enemy or ally the player named, out of the skill's reach; nobody else is taken instead.</summary>
        public const string OutOfRange = "Out of range.";

        /// <summary>
        /// The enemy the player named stands nearer than the skill's MinRange, with nothing in between that stops the skill; the
        /// character doesn't step back.
        /// </summary>
        public const string TooClose = "Too close.";

        /// <summary>The one the player named is out of reach, and no path leads there (ManualOrders).</summary>
        public const string NoWayThere = "No way there.";

        /// <summary>
        /// No path leads to the target, and the only places to use the skill from stay taken by others, however long the character has
        /// waited beside them (Stands.HasWaitedForRoom).
        /// </summary>
        public const string NoRoomThere = "No room there.";

        /// <summary>
        /// A charge at the one the player named finds no way its user's body fits through, and walking clears none: no path, the
        /// enemy nearer than the skill's MinRange already (nobody walks then), the walk ended too close (ManualOrder.IsWayBlocked),
        /// or an order of the same tick took the walk away (UseWalk.Forbidden). An
        /// order during the walk drops the use without a word.
        /// </summary>
        public const string NoClearWay = "No clear way.";

        /// <summary>Whom the player named for a skill on one enemy is no living enemy here (any more); nobody else is struck instead.</summary>
        public const string NoEnemyThere = "No enemy there.";

        /// <summary>
        /// Whom the player named for a skill on one ally is no living member of the user's group here (any more); nobody else is
        /// taken instead.
        /// </summary>
        public const string NoAllyThere = "Only a living member of the group.";

        /// <summary>The ally the player named knows the skill, which is never used on one who does (SkillBlob.SkipsItsKnowers).</summary>
        public const string KnowsSkill = "Not on one who knows this skill.";

        /// <summary>The character is stunned: said before the cooldown and all else but <see cref="NoneLeft"/>, which the stun's end wouldn't cure.</summary>
        public const string Stunned = "Stunned.";

        /// <summary>The inventory holds none of the slot's item.</summary>
        public const string NoneLeft = "None left.";

        /// <summary>What is used from the bag is no consumable, or nothing the content knows; asked at the click (ManualCommandSystem).</summary>
        public const string NotConsumable = "Only a consumable can be used from the bag.";

        /// <summary>A place to aim at that is no place on the ground (SkillAim.IsMeasurableFrom); asked at the click (ManualCommandSystem).</summary>
        public const string NoPlace = "Nothing to aim at.";

        /// <summary>
        /// The skill cools down, which the bar and the bag mostly say themselves, with the seconds left. Or an aimed one comes with
        /// nothing named: its slot was pressed while the bar showed it as not usable.
        /// </summary>
        public const string NotReady = "Not ready yet.";

        /// <summary>
        /// The item is asked for before everything else, unlike at the swing start: with none left, waiting for the cooldown
        /// wouldn't help (the requirements come before the cooldown in Check itself). <paramref name="skillId"/> is the skill
        /// the slot casts (ContentBlob.UsedSkill); one missing from content is not refused here, only its item is asked for.
        /// </summary>
        public bool IsRefused(Entity character, ContentId skillId, ContentId itemId, ref SkillUsability usability, BlobAssetReference<ContentBlob> content, uint tick, out FixedString128Bytes reason)
        {
            var refusal = usability.CheckItem(character, skillId, itemId, content);
            int skillIndex = content.Value.FindSkill(skillId);
            if (refusal == SkillUseResult.None && skillIndex >= 0)
            {
                refusal = usability.Check(character, ref content.Value.Skills[skillIndex], itemId, content, tick);
            }

            return IsRefusal(refusal, out reason);
        }

        /// <summary>
        /// Whether the skill needs a place, an enemy, an ally or a dead member and the player named none: the game never picks one.
        /// Ask it at the click, after <see cref="IsRefused"/>, whose reasons are the better ones.
        /// </summary>
        public bool IsUnaimed(in SkillAim aim, ref SkillBlob skill, out FixedString128Bytes reason)
        {
            if (skill.Target == SkillTarget.FallenAlly)
            {
                reason = NobodyToRaise;
                return aim.NamedUnit == Entity.Null;
            }

            reason = NotReady;
            return skill.IsAimed ? !aim.IsPlace : skill.TakesNamedUnit && aim.NamedUnit == Entity.Null;
        }

        /// <summary>
        /// The words for what SkillUsability's CheckItem and Check return; false, with no words, for None, which refuses
        /// nothing.
        /// </summary>
        private bool IsRefusal(SkillUseResult result, out FixedString128Bytes reason)
        {
            switch (result)
            {
                case SkillUseResult.None:
                    reason = default;
                    return false;

                case SkillUseResult.NoItem:
                    reason = NoneLeft;
                    return true;

                case SkillUseResult.Stunned:
                    reason = Stunned;
                    return true;

                case SkillUseResult.OnCooldown:
                    reason = NotReady;
                    return true;

                case SkillUseResult.NoMana:
                    reason = Mana.NotEnough;
                    return true;

                case SkillUseResult.RequirementsNotMet:
                    reason = SkillRequirements.NotMet;
                    return true;

                default:
                    reason = Unusable;
                    return true;
            }
        }
    }
}
