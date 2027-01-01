using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// Writes one request entity per call; the toggle switches are numbered from its own counter, in the order they were
    /// pressed.
    /// </summary>
    public sealed class CharacterCommandSender : ICharacterCommandSender
    {
        private readonly SimRequestWriter _writer;
        private ulong _lastPressNumber;

        public CharacterCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped)
        {
            _writer.Write(new SetSkillBarSlotRequest { Character = character, Slot = slot, SkillId = skillId, ItemId = itemId, IsLooped = isLooped });
        }

        public void SwapSkillBarSlots(Entity character, int from, in SkillBarSlot fromSeen, int to, in SkillBarSlot toSeen)
        {
            _writer.Write(new SwapSkillBarSlotsRequest
            {
                Character = character,
                From = from,
                FromSkillId = fromSeen.SkillId,
                FromItemId = fromSeen.ItemId,
                To = to,
                ToSkillId = toSeen.SkillId,
                ToItemId = toSeen.ItemId,
            });
        }

        public void SetHealThreshold(Entity character, int percent)
        {
            _writer.Write(new SetThresholdRequest { Character = character, Kind = ThresholdKind.Heal, Percent = percent });
        }

        public void SetManaThreshold(Entity character, int percent)
        {
            _writer.Write(new SetThresholdRequest { Character = character, Kind = ThresholdKind.Mana, Percent = percent });
        }

        public void SetSearchRadius(Entity character, float radius)
        {
            _writer.Write(new SetSearchRadiusRequest { Character = character, Value = radius });
        }

        public void SetAutoAttack(Entity character, bool isOn)
        {
            _writer.Write(new SetAutoActionRequest { Character = character, Kind = AutoActionKind.Attack, IsOn = isOn });
        }

        public void SetAutoLoot(Entity character, bool isOn)
        {
            _writer.Write(new SetAutoActionRequest { Character = character, Kind = AutoActionKind.Loot, IsOn = isOn });
        }

        public void LearnSkill(Entity character, ContentId skillId)
        {
            _writer.Write(new LearnSkillRequest { Character = character, SkillId = skillId });
        }

        public void RaiseSkill(Entity character, ContentId skillId)
        {
            _writer.Write(new RaiseSkillLevelRequest { Character = character, SkillId = skillId });
        }

        public void SwitchToggle(Entity character, ContentId skillId, bool isOn)
        {
            _writer.Write(new SwitchToggleRequest { Character = character, SkillId = skillId, IsOn = isOn, PressNumber = ++_lastPressNumber });
        }

        public void SetAppearance(Entity character, Appearance appearance)
        {
            _writer.Write(new SetAppearanceRequest { Character = character, Value = appearance });
        }

        public void Dismiss(Entity character)
        {
            _writer.Write(new DismissCharacterRequest { Character = character });
        }
    }
}
