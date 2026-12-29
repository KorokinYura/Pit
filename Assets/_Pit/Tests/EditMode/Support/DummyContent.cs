using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// The test's training dummy (Plan 08 M2), as wide as a rat and with its defense, so that a hit on it takes the attack as it is;
    /// and an NPC for a test to put in a location.
    /// </summary>
    public sealed class DummyContent
    {
        public const string Dummy = "dummy";
        /// <summary>Less than one blow of a warrior takes.</summary>
        public const int Health = 10;
        public const string Npc = "guard";

        /// <summary>Adds the dummy to any content; no location holds it.</summary>
        public ContentDefinitions Add(ContentDefinitions content)
        {
            content.Enemies.Add(new EnemyDefinition
            {
                Key = Dummy,
                IsDummy = true,
                BodyRadius = 0.3f,
                Stats = new StatBlock { MaxHp = Health, Attack = 1, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                BasicAttackSkill = "bite",
                Temperament = Temperament.Passive,
                LeashRange = 1f,
            });
            return content;
        }

        /// <summary>Puts an NPC on this cell of the location, looking down its x axis.</summary>
        public void Stand(LocationDefinition location, int2 cell)
        {
            location.Npcs.Add(new NpcDefinition { Key = Npc, Cell = cell, Faces = new float2(-1f, 0f) });
        }
    }
}
