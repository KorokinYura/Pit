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
    /// allocation once warm. A known skill comes with its level and, below its maximum, what raising it takes; one not
    /// known with what learning it takes. A character that is gone keeps its last snapshot.
    /// </summary>
    public sealed class SkillsReader
    {
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly StashCounts _stash;
        private readonly EntityQuery _content;
        private readonly Entity _character;

        /// <param name="content">Of <see cref="ContentDatabase"/>.</param>
        public SkillsReader(World world, RosterReader roster, StashCounts stash, EntityQuery content, Entity character)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _stash = stash;
            _content = content;
            _character = character;
        }

        /// <summary>Its version changes only with what is in it.</summary>
        public ObservableData<SkillsSnapshot> Snapshot { get; } = new ObservableData<SkillsSnapshot>(new SkillsSnapshot());

        /// <summary>Call after <see cref="RosterReader.Read"/> of the same frame.</summary>
        public void Read()
        {
            if (!_entityManager.HasBuffer<KnownSkill>(_character)
                || !_entityManager.HasBuffer<InventorySlot>(_character)
                || !_content.TryGetSingleton<ContentDatabase>(out var content)
                || !_roster.Snapshot.Value.TryFindCharacter(_character, out var character))
            {
                return;
            }

            var skills = Snapshot.Value;
            var gear = default(SkillUseCheck).GearOf(_entityManager, _character, ref content.Blob.Value);
            // Taken once per read: every row asks it.
            var known = _entityManager.GetBuffer<KnownSkill>(_character, true);
            // No short circuit: each is read.
            bool isChanged = skills.SetOwner(character.Name, character.IsDead) | skills.SetGear(gear) | ReadRows(skills, character, gear, known, content.Blob);
            if (isChanged)
            {
                Snapshot.Set(skills);
            }
        }

        private bool ReadRows(SkillsSnapshot skills, in RosterCharacter character, GearTypes gear, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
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

                var row = Knows(known, skill)
                    ? ReadKnown(skill, character, gear, known, content)
                    : new SkillRow(skill, IsPassive(skill, ref content.Value), false, false);
                isChanged |= skills.SetRow(count++, row);
            }

            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                isChanged |= skills.SetRow(count++, ReadLearnable(characterClass.Learnable[i], character, gear, known, content));
            }

            return isChanged | skills.EndRowsAt(count);
        }

        private SkillRow ReadLearnable(in LearnableSkillBlob learnable, in RosterCharacter character, GearTypes gear, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            if (Knows(known, learnable.SkillId))
            {
                return ReadKnown(learnable.SkillId, character, gear, known, content);
            }

            CountBooks(learnable.Needs.BookItemId, content, out int books, out int stashed);
            return new SkillRow(learnable.SkillId, IsPassive(learnable.SkillId, ref content.Value), learnable.Needs, character.Level, _roster.Snapshot.Value.Gold, books, stashed);
        }

        /// <summary>A known skill at its level, with its next level's needs below the maximum; one the content lacks at level 1 of 1.</summary>
        private SkillRow ReadKnown(ContentId skillId, in RosterCharacter character, GearTypes gear, DynamicBuffer<KnownSkill> known, BlobAssetReference<ContentBlob> content)
        {
            int index = content.Value.FindSkill(skillId);
            if (index < 0)
            {
                return new SkillRow(skillId, false, CanUse(skillId, 1, character, gear, ref content.Value), 1, 1, default, character.Level, 0, 0, SkillRow.NoStash);
            }

            ref var skill = ref content.Value.Skills[index];
            int level = default(KnownLevels).LevelIn(known, ref skill);
            bool canBeUsed = CanUse(skillId, level, character, gear, ref content.Value);
            // A copy of plain values; at the maximum the maximum's own, which the row doesn't read.
            var next = skill.AtLevel(level + 1).Needs;
            int books = 0;
            int stashed = SkillRow.NoStash;
            if (level < skill.MaxLevel)
            {
                CountBooks(next.BookItemId, content, out books, out stashed);
            }

            return new SkillRow(skillId, skill.IsPassive, canBeUsed, level, skill.MaxLevel, next, character.Level, _roster.Snapshot.Value.Gold, books, stashed);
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
        private bool CanUse(ContentId skill, int level, in RosterCharacter character, GearTypes gear, ref ContentBlob content)
        {
            return default(SkillUseCheck).Check(ref content, skill, level, default, 0, gear, character.Mana) == SkillAvailability.Usable;
        }

        private bool IsPassive(ContentId skill, ref ContentBlob content)
        {
            int index = content.FindSkill(skill);
            return index >= 0 && content.Skills[index].IsPassive;
        }

        private bool Knows(DynamicBuffer<KnownSkill> known, ContentId skill)
        {
            for (int i = 0; i < known.Length; i++)
            {
                if (known[i].SkillId == skill)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
