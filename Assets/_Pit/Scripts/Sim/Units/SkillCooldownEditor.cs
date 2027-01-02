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

        /// <summary>
        /// Whether every basic attack the unit has ever used is ready: they share one cooldown (Plan 06 M5), so another
        /// weapon in hand gives no blow before the last one's cooldown ends.
        /// </summary>
        public bool IsBasicAttackReady(uint tick, ref ContentBlob content)
        {
            for (int i = 0; i < _cooldowns.Length; i++)
            {
                if (tick >= _cooldowns[i].ReadyTick)
                {
                    continue;
                }

                int skill = content.FindSkill(_cooldowns[i].SkillId);
                if (skill >= 0 && content.Skills[skill].IsBasicAttack)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Makes every basic attack the unit has ever used ready, since they share one cooldown.</summary>
        public void ClearBasicAttacks(uint tick, ref ContentBlob content)
        {
            for (int i = 0; i < _cooldowns.Length; i++)
            {
                int skill = tick < _cooldowns[i].ReadyTick ? content.FindSkill(_cooldowns[i].SkillId) : -1;
                if (skill >= 0 && content.Skills[skill].IsBasicAttack)
                {
                    _cooldowns[i] = new SkillCooldown { SkillId = _cooldowns[i].SkillId, ReadyTick = tick };
                }
            }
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
