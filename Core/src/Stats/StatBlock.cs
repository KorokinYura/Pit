using System;
using System.Collections.Generic;

namespace Pit.Core.Stats
{
    public sealed class StatBlock
    {
        const int SpeedFloor = 10;
        const int DefaultSpeed = 100;

        readonly int[] _values;

        StatBlock(int[] values) { _values = values; }

        public static StatBlock Compute(IReadOnlyDictionary<StatType, int> baseStats, IEnumerable<StatModifier> modifiers)
        {
            var count = Enum.GetValues(typeof(StatType)).Length;
            var flat = new long[count];
            var percent = new long[count];
            foreach (var m in modifiers)
            {
                flat[(int)m.Stat] += m.Flat;
                percent[(int)m.Stat] += m.Percent;
            }

            var values = new int[count];
            for (int i = 0; i < count; i++)
            {
                var stat = (StatType)i;
                bool isSpeed = stat == StatType.AttackSpeed || stat == StatType.MoveSpeed;
                if (!baseStats.TryGetValue(stat, out var b)) b = isSpeed ? DefaultSpeed : 0;
                long v = (b + flat[i]) * (100 + percent[i]) / 100;
                long floor = isSpeed ? SpeedFloor : 0;
                if (v < floor) v = floor;
                if (v > int.MaxValue) v = int.MaxValue;
                values[i] = (int)v;
            }
            return new StatBlock(values);
        }

        public int Get(StatType s) => _values[(int)s];
    }
}
