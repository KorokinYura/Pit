#nullable enable
using System;
using System.Collections.Generic;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the locations: their walkable cells, connected regions, spawn zones, NPCs and passages, with the checks that keep a wide
    /// enemy out of tight space.
    /// </summary>
    internal sealed class LocationContentBuilder
    {
        private readonly ContentKeys _keys;

        public LocationContentBuilder(ContentKeys keys)
        {
            _keys = keys;
        }

        public void BuildLocations(ref BlobBuilder builder, ref ContentBlob root, List<LocationDefinition> definitions, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, location => location.Key);
            var array = builder.Allocate(ref root.Locations, sorted.Count);
            var openedBy = new Dictionary<ContentId, string>();
            for (int i = 0; i < sorted.Count; i++)
            {
                BuildLocation(ref builder, ref array[i], sorted[i], ids);
                array[i].KeyItemId = BuildKey(sorted[i], openedBy, ids);
            }

            var order = builder.Allocate(ref root.LocationOrder, definitions.Count);
            for (int i = 0; i < definitions.Count; i++)
            {
                order[i] = sorted.IndexOf(definitions[i]);
            }
        }

        /// <summary>
        /// A location with a key is a boss's: a group has it for itself and is put in by the key alone, so it has enemies and nobody
        /// else, no way on, and is not the hub. A key opens one location; <paramref name="openedBy"/> is what the locations before use.
        /// </summary>
        private ContentId BuildKey(LocationDefinition definition, Dictionary<ContentId, string> openedBy, KnownIds ids)
        {
            if (string.IsNullOrEmpty(definition.KeyItem))
            {
                return default;
            }

            var key = new ContentId(definition.KeyItem!);
            if (!ids.BossKeys.Contains(key))
            {
                throw new ArgumentException($"Location '{definition.Key}' has the key '{definition.KeyItem}', which is not an item of kind BossKey.");
            }

            if (openedBy.TryGetValue(key, out var other))
            {
                throw new ArgumentException($"The boss key '{definition.KeyItem}' opens both '{other}' and '{definition.Key}'; each opens one location.");
            }

            openedBy.Add(key, definition.Key);
            if (definition.IsHub || definition.Npcs.Count > 0 || definition.Passages.Count > 0 || definition.SpawnZones.Count == 0)
            {
                throw new ArgumentException($"Location '{definition.Key}' has a key, so it is a boss's: not the hub, without NPCs and passages, with at least one spawn zone.");
            }

            return key;
        }

        private void BuildLocation(ref BlobBuilder builder, ref LocationBlob entry, LocationDefinition definition, KnownIds ids)
        {
            if (definition.Size.x < 1 || definition.Size.y < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Location '{definition.Key}' has size {definition.Size}; both sides must be at least 1.");
            }

            entry.Id = new ContentId(definition.Key);
            entry.Key = _keys.ToFixedKey(definition.Key);
            entry.Size = definition.Size;
            entry.EntryPosition = definition.EntryPosition;
            entry.IsHub = definition.IsHub;

            var walkable = builder.Allocate(ref entry.Walkable, definition.Size.x * definition.Size.y);
            for (int c = 0; c < walkable.Length; c++)
            {
                walkable[c] = true;
            }

            foreach (var cell in definition.BlockedCells)
            {
                if (!IsInside(cell, definition.Size))
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Blocked cell {cell} is outside location '{definition.Key}' of size {definition.Size}.");
                }

                walkable[cell.y * definition.Size.x + cell.x] = false;
            }

            var isLow = BuildLowCells(ref builder, ref entry.IsLow, definition, walkable);
            // Before the regions and the zones, which so see their cells as blocked.
            BuildNpcs(ref builder, ref entry.Npcs, definition, walkable, isLow);

            if (!IsOnWalkableCell(definition.EntryPosition, walkable, definition.Size))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"The entry point {definition.EntryPosition} of location '{definition.Key}' must stand on a walkable cell inside its map.");
            }

            var regions = BuildRegions(ref builder, ref entry.Regions, walkable, definition.Size);

            var zones = builder.Allocate(ref entry.SpawnZones, definition.SpawnZones.Count);
            for (int z = 0; z < definition.SpawnZones.Count; z++)
            {
                BuildSpawnZone(ref builder, ref zones[z], definition.SpawnZones[z], z, definition, walkable, regions, ids);
            }

            BuildPassages(ref builder, ref entry.Passages, definition, walkable, regions, ids);
        }

        /// <summary>
        /// A passage leads to another known location from walkable ground of the entry's region. The hub has none, and one to the
        /// hub isn't found by walking: only quests open the hub. The place it is drawn over may lie anywhere.
        /// </summary>
        private void BuildPassages(ref BlobBuilder builder, ref BlobArray<PassageBlob> target, LocationDefinition definition, BlobBuilderArray<bool> walkable, int[] regions, KnownIds ids)
        {
            var passages = builder.Allocate(ref target, definition.Passages.Count);
            var entryCell = (int2)math.floor(definition.EntryPosition);
            for (int p = 0; p < definition.Passages.Count; p++)
            {
                var passage = definition.Passages[p];
                string name = $"Passage {p} of location '{definition.Key}'";
                if (definition.IsHub)
                {
                    throw new ArgumentException($"{name}: groups leave the hub by a send, not through a passage.");
                }

                var targetId = string.IsNullOrEmpty(passage.Target) ? default : new ContentId(passage.Target);
                if (!ids.Locations.Contains(targetId) || targetId == new ContentId(definition.Key))
                {
                    throw new ArgumentException($"{name} leads to '{passage.Target}', which is not another known location.");
                }

                if (passage.IsFoundByWalking && ids.Hubs.Contains(targetId))
                {
                    throw new ArgumentException($"{name} leads to the hub, which is never found by walking; clear its IsFoundByWalking.");
                }

                var cell = (int2)math.floor(passage.Position);
                if (!IsOnWalkableCell(passage.Position, walkable, definition.Size) || regions[cell.y * definition.Size.x + cell.x] != regions[entryCell.y * definition.Size.x + entryCell.x])
                {
                    throw new ArgumentException($"{name} is at {passage.Position}, which can't be walked to from the entry.");
                }

                if (!math.all(math.isfinite(passage.Area.Min)) || !math.all(math.isfinite(passage.Area.Size)) || !math.all(passage.Area.Size > 0f))
                {
                    throw new ArgumentException($"{name} is drawn over {passage.Area.Size} cells from {passage.Area.Min}; the area must be finite and not empty.");
                }

                passages[p] = new PassageBlob { Position = passage.Position, Area = passage.Area, Target = targetId, IsFoundByWalking = passage.IsFoundByWalking };
            }
        }

        private BlobBuilderArray<bool> BuildLowCells(ref BlobBuilder builder, ref BlobArray<bool> target, LocationDefinition definition, BlobBuilderArray<bool> walkable)
        {
            var isLow = builder.Allocate(ref target, walkable.Length);
            for (int c = 0; c < isLow.Length; c++)
            {
                isLow[c] = false;
            }

            foreach (var cell in definition.LowCells)
            {
                if (!IsInside(cell, definition.Size) || walkable[cell.y * definition.Size.x + cell.x])
                {
                    throw new ArgumentException($"Low cell {cell} of location '{definition.Key}' is not one of its blocked cells.");
                }

                isLow[cell.y * definition.Size.x + cell.x] = true;
            }

            return isLow;
        }

        /// <summary>
        /// Blocks each NPC's cell as something low, so that ways go round it and shots fly over. One stands on free ground of its
        /// own: a cell that is blocked, the entry's, another NPC's or a zone's is refused.
        /// </summary>
        private void BuildNpcs(ref BlobBuilder builder, ref BlobArray<NpcBlob> target, LocationDefinition definition, BlobBuilderArray<bool> walkable, BlobBuilderArray<bool> isLow)
        {
            if (definition.IsHub && definition.Npcs.Count > 0)
            {
                throw new ArgumentException($"Location '{definition.Key}' is the hub and has {definition.Npcs.Count} NPCs, but only villagers are drawn there.");
            }

            var npcs = builder.Allocate(ref target, definition.Npcs.Count);
            var entryCell = (int2)math.floor(definition.EntryPosition);
            for (int n = 0; n < definition.Npcs.Count; n++)
            {
                var npc = definition.Npcs[n];
                string name = $"NPC {n} ('{npc.Key}') of location '{definition.Key}'";
                if (string.IsNullOrEmpty(npc.Key))
                {
                    throw new ArgumentException($"{name} names no NPC.");
                }

                if (!math.all(math.isfinite(npc.Faces)) || math.all(npc.Faces == 0f))
                {
                    throw new ArgumentException($"{name} needs a direction to face ({npc.Faces}).");
                }

                if (!IsWalkableCell(npc.Cell, walkable, definition.Size) || math.all(npc.Cell == entryCell))
                {
                    throw new ArgumentException($"{name} stands on cell {npc.Cell}, which is blocked, taken by another NPC, outside the map or the entry's.");
                }

                foreach (var zone in definition.SpawnZones)
                {
                    if (zone.Cells.Contains(npc.Cell))
                    {
                        throw new ArgumentException($"{name} stands on cell {npc.Cell}, which is in the spawn zone of '{zone.Enemy}'.");
                    }
                }

                int index = npc.Cell.y * definition.Size.x + npc.Cell.x;
                walkable[index] = false;
                isLow[index] = true;
                npcs[n] = new NpcBlob { Id = new ContentId(npc.Key), Cell = npc.Cell, Faces = npc.Faces };
            }
        }

        /// <summary>
        /// A zone's cells are baked sorted by y, then x, without repeats, so the spawn roll (an index into them) never
        /// depends on the order they were painted or listed in.
        /// </summary>
        private void BuildSpawnZone(ref BlobBuilder builder, ref SpawnZoneBlob target, SpawnZoneDefinition zone, int index, LocationDefinition location, BlobBuilderArray<bool> walkable, int[] regions, KnownIds ids)
        {
            string name = $"Spawn zone {index} of location '{location.Key}'";
            if (location.IsHub)
            {
                throw new ArgumentException($"{name}: the hub has no enemies.");
            }

            if (zone.Count < 1 || zone.Count > ContentBlobBuilder.MaxZoneEnemies)
            {
                throw new ArgumentException($"{name} needs 1 <= Count <= {ContentBlobBuilder.MaxZoneEnemies} (it has {zone.Count}).");
            }

            bool isBossLocation = ids.BossLocations.Contains(new ContentId(location.Key));
            if (isBossLocation ? zone.RespawnTicks != 0 : zone.RespawnTicks < 1)
            {
                throw new ArgumentException($"{name} has RespawnTicks {zone.RespawnTicks}: it is 0 in a boss location, where nobody comes again, and at least 1 in any other.");
            }

            var enemyId = string.IsNullOrEmpty(zone.Enemy) ? default : new ContentId(zone.Enemy);
            if (!ids.Enemies.Contains(enemyId))
            {
                throw new ArgumentException($"{name} spawns '{zone.Enemy}', which is not a known enemy.");
            }

            if (ids.SummoningEnemies.Contains(enemyId) && !isBossLocation)
            {
                throw new ArgumentException($"{name} spawns '{zone.Enemy}', which calls others; it may stand only in a boss location, where the end of the run clears them away.");
            }

            var cells = new List<int2>(new HashSet<int2>(zone.Cells));
            cells.Sort((a, b) => a.y != b.y ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
            if (cells.Count == 0)
            {
                throw new ArgumentException($"{name} has no cells.");
            }

            foreach (var cell in cells)
            {
                if (!IsWalkableCell(cell, walkable, location.Size))
                {
                    throw new ArgumentException($"{name} has cell {cell}, which is not walkable ground inside its map.");
                }
            }

            if (ids.WideEnemies.Contains(enemyId))
            {
                RejectTightSpace($"{name} spawns the wide enemy '{zone.Enemy}'", cells, walkable, regions, location.Size);
            }

            target.EnemyId = enemyId;
            target.Count = zone.Count;
            target.RespawnTicks = zone.RespawnTicks;
            var baked = builder.Allocate(ref target.Cells, cells.Count);
            for (int c = 0; c < cells.Count; c++)
            {
                baked[c] = cells[c];
            }
        }

        /// <summary>
        /// A wide enemy must fit wherever it spawns and can chase: every neighbor of its zone's cells, corners included, is
        /// walkable, and no passage in the zone's connected region is one cell wide. A cell outside the map is blocked.
        /// </summary>
        private void RejectTightSpace(string zoneName, List<int2> cells, BlobBuilderArray<bool> walkable, int[] regions, int2 size)
        {
            var zoneRegions = new HashSet<int>();
            foreach (var cell in cells)
            {
                for (int n = 0; n < 9; n++)
                {
                    if (!IsWalkableCell(cell + new int2(n % 3 - 1, n / 3 - 1), walkable, size))
                    {
                        throw new ArgumentException($"{zoneName} on cell {cell}, which has a blocked neighbor; all 8 must be walkable.");
                    }
                }

                zoneRegions.Add(regions[cell.y * size.x + cell.x]);
            }

            for (int c = 0; c < regions.Length; c++)
            {
                var cell = new int2(c % size.x, c / size.x);
                bool isInZoneRegion = zoneRegions.Contains(regions[c]);
                if (isInZoneRegion && (IsTightPassage(cell, new int2(0, 1), walkable, size) || IsTightPassage(cell, new int2(1, 0), walkable, size)))
                {
                    throw new ArgumentException($"{zoneName}, but a passage it can reach is one cell wide at cell {cell}; it must be two.");
                }
            }
        }

        /// <summary>
        /// True when walls or deep water leave only one cell of width to a body moving along <paramref name="ahead"/> (one step in x or y)
        /// through <paramref name="cell"/>: both sides of the cell are blocked, or a side of it and the other side of the
        /// walkable cell ahead (their nearest corners are one cell apart).
        /// </summary>
        private bool IsTightPassage(int2 cell, int2 ahead, BlobBuilderArray<bool> walkable, int2 size)
        {
            var side = ahead.yx;
            bool isLeftBlocked = !IsWalkableCell(cell - side, walkable, size);
            bool isRightBlocked = !IsWalkableCell(cell + side, walkable, size);
            if (isLeftBlocked && isRightBlocked)
            {
                return true;
            }

            var next = cell + ahead;
            return IsWalkableCell(next, walkable, size)
                && ((isLeftBlocked && !IsWalkableCell(next + side, walkable, size)) || (isRightBlocked && !IsWalkableCell(next - side, walkable, size)));
        }

        private bool IsOnWalkableCell(float2 position, BlobBuilderArray<bool> walkable, int2 size)
        {
            return math.all(math.isfinite(position)) && IsWalkableCell((int2)math.floor(position), walkable, size);
        }

        private bool IsWalkableCell(int2 cell, BlobBuilderArray<bool> walkable, int2 size)
        {
            return IsInside(cell, size) && walkable[cell.y * size.x + cell.x];
        }

        private bool IsInside(int2 cell, int2 size)
        {
            return cell.x >= 0 && cell.y >= 0 && cell.x < size.x && cell.y < size.y;
        }

        /// <summary>
        /// Labels each walkable cell with its connected region (4-neighbour flood fill; blocked cells get -1).
        /// Pathfinding never cuts corners, so two cells are reachable from each other exactly when their labels match.
        /// Returns the labels.
        /// </summary>
        private int[] BuildRegions(ref BlobBuilder builder, ref BlobArray<int> target, BlobBuilderArray<bool> walkable, int2 size)
        {
            var isWalkable = new bool[walkable.Length];
            for (int c = 0; c < isWalkable.Length; c++)
            {
                isWalkable[c] = walkable[c];
            }

            var labels = LabelRegions(isWalkable, size);
            var regions = builder.Allocate(ref target, labels.Length);
            for (int c = 0; c < labels.Length; c++)
            {
                regions[c] = labels[c];
            }

            return labels;
        }

        private int[] LabelRegions(bool[] walkable, int2 size)
        {
            var labels = new int[walkable.Length];
            Array.Fill(labels, -1);
            int nextRegion = 0;
            var frontier = new Queue<int>();
            for (int seed = 0; seed < walkable.Length; seed++)
            {
                if (!walkable[seed] || labels[seed] >= 0)
                {
                    continue;
                }

                labels[seed] = nextRegion;
                frontier.Enqueue(seed);
                while (frontier.Count > 0)
                {
                    int cell = frontier.Dequeue();
                    int x = cell % size.x;
                    int y = cell / size.x;
                    if (x > 0)
                    {
                        Flood(cell - 1);
                    }

                    if (x < size.x - 1)
                    {
                        Flood(cell + 1);
                    }

                    if (y > 0)
                    {
                        Flood(cell - size.x);
                    }

                    if (y < size.y - 1)
                    {
                        Flood(cell + size.x);
                    }
                }

                nextRegion++;
            }

            return labels;

            void Flood(int neighbor)
            {
                if (walkable[neighbor] && labels[neighbor] < 0)
                {
                    labels[neighbor] = nextRegion;
                    frontier.Enqueue(neighbor);
                }
            }
        }
    }
}
