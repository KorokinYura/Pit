using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Units
{
    /// <summary>Reads and writes a unit's SkillCooldown entries; a skill without an entry has never been used and is ready.</summary>
    public struct SkillCooldownEditor
    {
        private DynamicBuffer<SkillCooldown> _cooldowns;

        public SkillCooldownEditor(DynamicBuffer<SkillCooldown> cooldowns)
        {
            _cooldowns = cooldowns;
        }

        public bool IsReady(ContentId skillId, uint tick)
        {
            return tick >= GetReadyTick(skillId);
        }

        public uint GetReadyTick(ContentId skillId)
        {
            for (int i = 0; i < _cooldowns.Length; i++)
            {
                if (_cooldowns[i].SkillId == skillId)
                {
                    return _cooldowns[i].ReadyTick;
                }
            }

            return 0;
        }

        public void SetReadyTick(ContentId skillId, uint readyTick)
        {
            for (int i = 0; i < _cooldowns.Length; i++)
            {
                if (_cooldowns[i].SkillId == skillId)
                {
                    _cooldowns[i] = new SkillCooldown { SkillId = skillId, ReadyTick = readyTick };
                    return;
                }
            }

            _cooldowns.Add(new SkillCooldown { SkillId = skillId, ReadyTick = readyTick });
        }
    }
}
