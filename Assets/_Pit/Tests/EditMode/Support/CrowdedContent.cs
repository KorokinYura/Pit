using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content plus open locations "crowd0".. full of rats, and a "tank" warrior class sturdy enough to fight them
    /// all for a whole measurement.
    /// </summary>
    public sealed class CrowdedContent
    {
        // The spawn grid spans from FirstSpawn to the location's size minus LastSpawnMargin on both axes.
        private const float FirstSpawn = 5.5f;
        private const float LastSpawnMargin = 4.5f;

        /// <summary>
        /// <paramref name="locationCount"/> locations of <paramref name="size"/> cells, each with
        /// <paramref name="enemiesPerLocation"/> rats on a square grid of spawn points (row by row, as many columns as the
        /// count's square root rounded up, laid out as a square of that many rows spread over each axis; 26 rats in 30×30
        /// cells stand 4 cells apart).
        /// </summary>
        public ContentDefinitions Create(int locationCount, int enemiesPerLocation, int2 size)
        {
            var content = new TestContent().Create();
            content.Classes.Add(new ClassDefinition
            {
                Key = "tank",
                IsStarter = true,
                BodyRadius = 0.3f,
                BaseStats = new StatBlock { MaxHp = 100000, Attack = 40, Defense = 4, AttackSpeed = 100, MoveSpeed = 100 },
                BasicAttackSkill = "slash",
                Skills = new List<string> { "slash", "battle_cry" },
            });

            int columns = (int)math.ceil(math.sqrt(enemiesPerLocation));
            var spacing = columns > 1 ? (new float2(size) - FirstSpawn - LastSpawnMargin) / (columns - 1) : float2.zero;
            for (int l = 0; l < locationCount; l++)
            {
                var location = new LocationDefinition { Key = $"crowd{l}", Size = size, EntryPosition = new float2(1.5f, 1.5f) };
                for (int e = 0; e < enemiesPerLocation; e++)
                {
                    location.SpawnPoints.Add(new SpawnPointDefinition
                    {
                        Position = FirstSpawn + new float2(e % columns, e / columns) * spacing,
                        Enemy = "rat",
                        RespawnTicks = 100,
                    });
                }

                content.Locations.Add(location);
            }

            return content;
        }
    }
}
