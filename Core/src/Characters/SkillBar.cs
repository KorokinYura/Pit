using System.Collections.Generic;

namespace Pit.Core.Characters
{
    public sealed class SkillBar
    {
        public const int SlotCount = 8;

        private readonly string?[] _skills = new string?[SlotCount];
        private readonly bool[] _looped = new bool[SlotCount];

        public string? SkillAt(int slot) => _skills[slot];

        public bool IsLooped(int slot) => _looped[slot];

        public void Set(int slot, string? skillId)
        {
            _skills[slot] = skillId;
            if (skillId == null) _looped[slot] = false;
        }

        public void SetLooped(int slot, bool looped)
        {
            if (_skills[slot] == null) return;
            _looped[slot] = looped;
        }

        public IEnumerable<string> LoopedSkillsInOrder()
        {
            for (int i = 0; i < SlotCount; i++)
            {
                var s = _skills[i];
                if (_looped[i] && s != null) yield return s;
            }
        }
    }
}
