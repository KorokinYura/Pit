using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.UI.Common;
using Unity.Entities;

namespace Pit.UI.Skills
{
    /// <summary>
    /// Reads what one character knows and can learn for its window, as long as that is open: read-only, with no
    /// allocation once warm. The class's skills come first, then those the character knows though its class doesn't teach
    /// them (an old save's), in the order learned. A known skill comes with its level and, below its maximum, what raising
    /// it takes; one not known with what learning it takes. It walks only when the roster did (<see cref="RosterReader.HasWalked"/>: a new
    /// tick, the save's load), the first time and while a walk is owed. A character that is gone keeps its last snapshot.
    /// </summary>
    public sealed class SkillsReader
    {
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly StashCounts _stash;
        // Only for the names upgrades give.
        private readonly ContentAssetIndex _assets;
        private readonly EntityQuery _content;
        private readonly Entity _character;
        // A new reader's first read walks; so does the next one after a walk that couldn't read.
        private bool _isWalkDue = true;

        /// <param name="content">Of <see cref="ContentDatabase"/>.</param>
        public SkillsReader(World world, RosterReader roster, StashCounts stash, ContentAssetIndex assets, EntityQuery content, Entity character)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _stash = stash;
            _assets = assets;
            _content = content;
            _character = character;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<SkillsSnapshot> Snapshot { get; } = new ObservableData<SkillsSnapshot>(new SkillsSnapshot());

        /// <summary>Call after <see cref="RosterReader.Read"/> of the same frame.</summary>
        public void Read()
        {
            _isWalkDue |= _roster.HasWalked;
            if (!_isWalkDue
                || !_entityManager.HasBuffer<KnownSkill>(_character)
                || !_entityManager.HasBuffer<InventorySlot>(_character)
                || !_content.TryGetSingleton<ContentDatabase>(out var content)
                || !_roster.Snapshot.Value.TryFindCharacter(_character, out var character))
            {
                return;
            }

            _isWalkDue = false;
            var skills = Snapshot.Value;
            var user = default(SkillUseCheck).UserOf(_entityManager, _character, _assets, ref content.Blob.Value);
            // Each taken once per read: every row asks them.
            var known = _entityManager.GetBuffer<KnownSkill>(_character, true);
            bool isStunned = default(SkillUseCheck).IsStunned(_entityManager, _character);
            // No short circuit: each is read.
            bool isChanged = skills.SetOwner(character.Name, character.IsDead) | skills.SetUser(user) | ReadRows(skills, character, user.Gear, isStunned, known, content.Blob);
            if (isChanged)
            {
                Snapshot.Set(skills);
            }
        }

        private bool ReadRows(SkillsSnapshot skills, in RosterCharacter character, GearTypes gear, bool isStunned, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            int classIndex = content.Value.FindClass(character.ClassId);
            if (classIndex < 0)
            {
                return skills.EndRowsAt(0);
            }

            ref var characterClass = ref content.Value.Classes[classIndex];
            bool isChanged = false;
            int count = 0;
            for (int i = 0; i < characterClass.SkillIds.Length; i++)
            {
                var skill = characterClass.SkillIds[i];
                if (skill == characterClass.BasicAttackSkillId)
                {
                    continue;
                }

                var row = default(KnownLevels).IndexOf(known, skill) >= 0
                    ? ReadKnown(skill, character, gear, isStunned, known, content)
                    : new SkillRow(skill, IsPassive(skill, ref content.Value));
                isChanged |= skills.SetRow(count++, row);
            }

            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                isChanged |= skills.SetRow(count++, ReadLearnable(characterClass.Learnable[i], character, gear, isStunned, known, content));
            }

            for (int i = 0; i < known.Length; i++)
            {
                if (!characterClass.HasStartingSkill(known[i].SkillId) && characterClass.FindLearnable(known[i].SkillId) < 0)
                {
                    isChanged |= skills.SetRow(count++, ReadKnown(known[i].SkillId, character, gear, isStunned, known, content));
                }
            }

            return isChanged | skills.EndRowsAt(count);
        }

        private SkillRow ReadLearnable(in LearnableSkillBlob learnable, in RosterCharacter character, GearTypes gear, bool isStunned, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            if (default(KnownLevels).IndexOf(known, learnable.SkillId) >= 0)
            {
                return ReadKnown(learnable.SkillId, character, gear, isStunned, known, content);
            }

            CountBooks(learnable.Needs.BookItemId, content, out int books, out int stashed);
            return new SkillRow(learnable.SkillId, IsPassive(learnable.SkillId, ref content.Value), learnable.Needs, character.Level, _roster.Snapshot.Value.Gold, books, stashed);
        }

        /// <summary>A known skill at its level, with its next level's needs below the maximum; one the content lacks at level 1 of 1.</summary>
        private SkillRow ReadKnown(ContentId skillId, in RosterCharacter character, GearTypes gear, bool isStunned, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            int index = content.Value.FindSkill(skillId);
            if (index < 0)
            {
                return new SkillRow(skillId, false, AvailabilityOf(skillId, 1, character, gear, ref content.Value), false, 1, 1, default, character.Level, 0, 0, SkillRow.NoStash);
            }

            ref var skill = ref content.Value.Skills[index];
            int level = default(KnownLevels).LevelIn(known, ref skill);
            var availability = AvailabilityOf(skillId, level, character, gear, ref content.Value);
            bool isHeld = default(SkillUseCheck).IsHeldByStun(ref content.Value, skillId, isStunned);
            // A copy of plain values; at the maximum the maximum's own, which the row doesn't read.
            var next = skill.AtLevel(level + 1).Needs;
            int books = 0;
            int stashed = SkillRow.NoStash;
            if (level < skill.MaxLevel)
            {
                CountBooks(next.BookItemId, content, out books, out stashed);
            }

            return new SkillRow(skillId, skill.IsPassive, availability, isHeld, level, skill.MaxLevel, next, character.Level, _roster.Snapshot.Value.Gold, books, stashed);
        }

        /// <summary>How many of a needed book the character has and, in the hub, the stash; none for no book.</summary>
        private void CountBooks(ContentId book, BlobAssetReference<ContentBlob> content, out int books, out int stashed)
        {
            books = 0;
            stashed = SkillRow.NoStash;
            if (book.IsNone)
            {
                return;
            }

            books = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(_character, true), content).CountOf(book);
            stashed = _roster.Snapshot.Value.IsInHub(_character) ? _stash.Of(book) : SkillRow.NoStash;
        }

        /// <summary>For the bar's reasons that apply to a known skill: the window lists no consumable, so its requirements and its mana.</summary>
        private SkillAvailability AvailabilityOf(ContentId skill, int level, in RosterCharacter character, GearTypes gear, ref ContentBlob content)
        {
            return default(SkillUseCheck).Check(ref content, skill, level, default, 0, gear, character.Mana);
        }

        private bool IsPassive(ContentId skill, ref ContentBlob content)
        {
            int index = content.FindSkill(skill);
            return index >= 0 && content.Skills[index].IsPassive;
        }
    }
}
