using System.Collections.Generic;
using Pit.Core.Characters;
using Pit.Core.Content;
using Pit.Core.Effects;
using Pit.Core.Grid;
using Pit.Core.Stats;

namespace Pit.Core.Units
{
    public sealed class Unit
    {
        public int Id { get; init; }
        public Team Team { get; init; }
        public GridPos Pos { get; set; }
        public int Hp { get; set; }
        public bool IsDead => Hp <= 0;
        public Character? Character { get; set; }
        public EnemyDef? Enemy { get; set; }
        public int? GroupId { get; set; }
        /// <summary>Spawn point or entrance.</summary>
        public GridPos Home { get; set; }
        public List<ActiveEffect> Effects { get; } = new List<ActiveEffect>();
        /// <summary>Cooldowns: skill id to the tick at which it is ready again.</summary>
        public Dictionary<string, int> ReadyAtTick { get; } = new Dictionary<string, int>();
        public int NextMoveTick { get; set; }
        /// <summary>Manual move command.</summary>
        public GridPos? MoveTarget { get; set; }
        public int? TargetUnitId { get; set; }
        public int LastDamagedBy { get; set; }
        public StatBlock Stats { get; set; } = StatBlock.Compute(new Dictionary<StatType, int>(), new StatModifier[0]);
    }
}
