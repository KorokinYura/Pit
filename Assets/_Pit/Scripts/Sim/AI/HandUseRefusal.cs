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
    /// Whether SkillUsability refuses a skill-bar slot used by hand, and the words the player reads for it: the one place
    /// of the words for the swing start's refusals (those for unmet requirements are SkillRequirements.NotMet, which a
    /// toggle's switch says too, and those for too little mana Mana.NotEnough: the bottom bar says both when an aiming ends;
    /// those for a shot's blocked line are ShotLine.NotClear, which a strike with an aimed shot says too),
    /// asked at the click (ManualCommandSystem) and again when the slot is used (ManualOrders).
    /// Aiming with the mouse says <see cref="TooFarToRaise"/>, <see cref="NoLongerRaisable"/>, <see cref="OutOfRange"/>,
    /// <see cref="NoEnemyThere"/> and <see cref="NoAllyThere"/> too, for a click or a second press it doesn't send, and the bottom bar <see cref="NoneLeft"/> and <see cref="NobodyToRaise"/> when an aiming ends.
    /// ManualOrders takes <see cref="Unusable"/>, <see cref="NobodyToRaise"/>, <see cref="TooFarToRaise"/>,
    /// <see cref="NoLongerRaisable"/>, <see cref="StrongerEffect"/>, <see cref="OutOfRange"/>, <see cref="NoEnemyThere"/> and
    /// <see cref="NoAllyThere"/> from here too: the last four, as ShotLine.NotClear, for what SkillHits.CollectStartTargets refuses
    /// once the target is settled and SkillUsability never returns.
    /// </summary>
    public struct HandUseRefusal
    {
        /// <summary>The slot's skill or item is gone from content, or its skill is a toggle, which is switched and not used.</summary>
        public const string Unusable = "This slot can't be used.";

        /// <summary>A buff, and nothing more, that none of its targets would take (StrongerEffectActive, exclusive buffs).</summary>
        public const string StrongerEffect = "A stronger or longer effect of this kind is active.";

        /// <summary>No dead member of the group whose body can be raised lies in range of a skill or an item that raises one.</summary>
        public const string NobodyToRaise = "Nobody to raise in range.";

        /// <summary>The dead member the player named lies out of range; no other one is raised instead.</summary>
        public const string TooFarToRaise = "Too far to raise.";

        /// <summary>The dead member the player named already gets up, or its body is gone; no other one is raised instead.</summary>
        public const string NoLongerRaisable = "This one can't be raised any more.";

        /// <summary>The living enemy or ally the player named is out of the skill's reach; nobody else is taken instead.</summary>
        public const string OutOfRange = "Out of range.";

        /// <summary>Whom the player named for a skill on one enemy is no living enemy here (any more); nobody else is struck instead.</summary>
        public const string NoEnemyThere = "No enemy there.";

        /// <summary>
        /// Whom the player named for a skill on one ally is no living member of the user's group here (any more); nobody else is
        /// taken instead.
        /// </summary>
        public const string NoAllyThere = "Only a living member of the group.";

        /// <summary>The inventory holds none of the slot's item.</summary>
        public const string NoneLeft = "None left.";

        /// <summary>A place to aim at that is no place on the ground (SkillAim.IsMeasurableFrom); asked at the click (ManualCommandSystem).</summary>
        public const string NoPlace = "Nothing to aim at.";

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

                case SkillUseResult.OnCooldown:
                    reason = "Not ready yet.";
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
