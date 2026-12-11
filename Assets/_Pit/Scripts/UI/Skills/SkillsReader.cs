using Pit.Presentation;
using Pit.Presentation.Items;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Unity.Entities;

namespace Pit.UI.Skills
{
    /// <summary>
    /// Reads what one character knows and can learn for its window, as long as that is open: read-only, with no
    /// allocation once warm. A character that is gone keeps its last snapshot.
    /// </summary>
    public sealed class SkillsReader
    {
        private readonly EntityManager _entityManager;
        private readonly RosterReader _roster;
        private readonly StashCounts _stash;
        private readonly EntityQuery _content;
        private readonly Entity _character;

        public SkillsReader(World world, RosterReader roster, StashCounts stash, Entity character)
        {
            _entityManager = world.EntityManager;
            _roster = roster;
            _stash = stash;
            _character = character;
            // Owned by the world and disposed with it.
            _content = _entityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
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
            // No short circuit: each is read.
            bool isChanged = skills.SetOwner(character.Name, character.IsDead) | ReadRows(skills, character, content.Blob);
            if (isChanged)
            {
                Snapshot.Set(skills);
            }
        }

        private bool ReadRows(SkillsSnapshot skills, in RosterCharacter character, BlobAssetReference<ContentBlob> content)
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
                if (skill != characterClass.BasicAttackSkillId)
                {
                    isChanged |= skills.SetRow(count++, new SkillRow(skill, IsPassive(skill, ref content.Value), Knows(skill)));
                }
            }

            for (int i = 0; i < characterClass.Learnable.Length; i++)
            {
                isChanged |= skills.SetRow(count++, ReadLearnable(characterClass.Learnable[i], character, content));
            }

            return isChanged | skills.EndRowsAt(count);
        }

        private SkillRow ReadLearnable(in LearnableSkillBlob needs, in RosterCharacter character, BlobAssetReference<ContentBlob> content)
        {
            bool isPassive = IsPassive(needs.SkillId, ref content.Value);
            if (Knows(needs.SkillId))
            {
                return new SkillRow(needs.SkillId, isPassive, true);
            }

            int books = 0;
            int stashed = SkillRow.NoStash;
            if (!needs.BookItemId.IsNone)
            {
                books = new InventoryEditor(_entityManager.GetBuffer<InventorySlot>(_character, true), content).CountOf(needs.BookItemId);
                stashed = _roster.Snapshot.Value.IsInHub(_character) ? _stash.Of(needs.BookItemId) : SkillRow.NoStash;
            }

            return new SkillRow(needs.SkillId, isPassive, needs, character.Level, _roster.Snapshot.Value.Gold, books, stashed);
        }

        private bool IsPassive(ContentId skill, ref ContentBlob content)
        {
            int index = content.FindSkill(skill);
            return index >= 0 && content.Skills[index].IsPassive;
        }

        private bool Knows(ContentId skill)
        {
            var known = _entityManager.GetBuffer<KnownSkill>(_character, true);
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
