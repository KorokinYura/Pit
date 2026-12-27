using System.Collections.Generic;
using Pit.Sim.Content;
using Pit.Sim.Stats;
using Unity.Mathematics;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Test content plus locations "crowd0".. full of rats (open, or walled in a serpentine), a "tank" warrior class
    /// sturdy enough to fight them all for a whole measurement, and stand-ins for the shipped cloth armor and boots. The attacks and the
    /// group buff swing as the shipped ones do (slash and bite 4 ticks to impact, battle_cry 5), so the measured ticks
    /// include swings.
    /// </summary>
    public sealed class CrowdedContent
    {
        // The spawn grid spans from FirstSpawn to the location's size minus LastSpawnMargin on both axes.
        private const float FirstSpawn = 5.5f;
        private const float LastSpawnMargin = 4.5f;
        private const int GapWidth = 2;
        private readonly int[] _wallRows = { 6, 12, 18, 24 };

        /// <summary>
        /// <paramref name="locationCount"/> locations of <paramref name="size"/> cells, each with
        /// <paramref name="enemiesPerLocation"/> rats, each in its own one-cell spawn zone, on a square grid (row by row, as many columns as the
        /// count's square root rounded up, laid out as a square of that many rows spread over each axis; 26 rats in 30×30
        /// cells stand 4 cells apart; a zone takes the cell its grid point falls in).
        /// </summary>
        /// <param name="walled">
        /// Wall rows at y = 6, 12, 18 and 24 across the whole width except a 2-cell gap, at the right end on rows 6 and 18 and
        /// at the left end on rows 12 and 24 (a serpentine); a grid point that would stand in a wall row moves to the cell above it.
        /// </param>
        public ContentDefinitions Create(int locationCount, int enemiesPerLocation, int2 size, bool walled = false)
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == "slash").ImpactTicks = 4;
            content.Skills.Find(skill => skill.Key == "bite").ImpactTicks = 4;
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = 5;
            content.Classes.Add(new ClassDefinition
            {
                Key = "tank",
                IsStarter = true,
                BodyRadius = 0.3f,
                BaseStats = new StatBlock { MaxHp = 100000, Attack = 40, Defense = 300, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 },
                CharacterStats = new TestContent().NeutralStats(),
                BasicAttackSkill = "slash",
                Skills = new List<string> { "slash", "battle_cry" },
            });

            // A test stand-in for the shipped cloth boots: the same key, so the shipped looks draw it and the view stress tests
            // can dress characters in four drawn pieces (the test content has a shipped weapon, helmet and cloth_armor, not
            // boots). Its stats and price are the test's own, not the shipped ones.
            content.Items.Add(new ItemDefinition { Key = "cloth_boots", Kind = ItemKind.Equipment, MaxStack = 1, Equipment = EquipmentType.Boots, Armor = ArmorType.Robe, Price = 250, Modifiers = new List<StatModifier> { new StatModifier { Stat = StatType.Defense, Flat = 1 } } });

            var testContent = new TestContent();
            int columns = (int)math.ceil(math.sqrt(enemiesPerLocation));
            var spacing = columns > 1 ? (new float2(size) - FirstSpawn - LastSpawnMargin) / (columns - 1) : float2.zero;
            for (int l = 0; l < locationCount; l++)
            {
                var location = new LocationDefinition { Key = $"crowd{l}", Size = size, EntryPosition = new float2(1.5f, 1.5f) };
                if (walled)
                {
                    AddWalls(location);
                }

                for (int e = 0; e < enemiesPerLocation; e++)
                {
                    var position = FirstSpawn + new float2(e % columns, e / columns) * spacing;
                    if (walled && System.Array.IndexOf(_wallRows, (int)math.floor(position.y)) >= 0)
                    {
                        position.y = math.floor(position.y) + 1.5f;
                    }

                    location.SpawnZones.Add(testContent.Zone("rat", 100, (int2)math.floor(position)));
                }

                content.Locations.Add(location);
            }

            return content;
        }

        private void AddWalls(LocationDefinition location)
        {
            for (int row = 0; row < _wallRows.Length; row++)
            {
                int y = _wallRows[row];
                bool gapAtRight = row % 2 == 0;
                for (int x = 0; x < location.Size.x; x++)
                {
                    bool inGap = gapAtRight ? x >= location.Size.x - GapWidth : x < GapWidth;
                    if (!inGap && y < location.Size.y)
                    {
                        location.BlockedCells.Add(new int2(x, y));
                    }
                }
            }
        }
    }
}
