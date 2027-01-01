using System;
using System.Collections.Generic;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Discovery;
using Unity.Entities;

namespace Pit.Save.Load
{
    /// <summary>
    /// Restores the enemies met, their drops and the items found. What the loaded bags, equipment and stash hold is not added
    /// here: RecordItemsSystem finds it at the first tick.
    /// </summary>
    internal sealed class DiscoveryRestorer
    {
        private readonly LoadContext _context;
        private readonly BlobAssetReference<ContentBlob> _content;

        public DiscoveryRestorer(LoadContext context)
        {
            _context = context;
            _content = context.Content;
        }

        public void RestoreDiscoveries(SaveGame save)
        {
            // Without a character it is still a new game, which has discovered nothing.
            if (save.Characters.Count == 0)
            {
                return;
            }

            var discoveries = _context.GetSingletonEntity<Discoveries>();
            RestoreMet(save.MetEnemies ?? new List<MetEnemyRecord>(), _context.Commands.SetBuffer<MetEnemy>(discoveries));
            RestoreDrops(save.FoundDrops ?? new List<FoundDropRecord>(), _context.Commands.SetBuffer<FoundDrop>(discoveries));
            RestoreItems(save.FoundItems ?? new List<int>(), _context.Commands.SetBuffer<FoundItem>(discoveries));
        }

        private void RestoreMet(List<MetEnemyRecord> saved, DynamicBuffer<MetEnemy> met)
        {
            var known = new HashSet<ContentId>();
            foreach (var record in saved)
            {
                var enemy = new ContentId(record?.EnemyId ?? 0);
                if (record == null || _content.Value.FindEnemy(enemy) < 0)
                {
                    _context.Warn($"The save has an unknown enemy {enemy.Value} met; it is skipped.");
                    continue;
                }

                if (!known.Add(enemy))
                {
                    _context.Warn($"The save has the enemy {enemy.Value} met twice; the first is kept.");
                    continue;
                }

                if (record.Kills < 0)
                {
                    _context.Warn($"The saved kills {record.Kills} of the enemy {enemy.Value} are negative; they are loaded as 0.");
                }

                met.Add(new MetEnemy { EnemyId = enemy, Kills = Math.Max(0, record.Kills) });
            }
        }

        private void RestoreDrops(List<FoundDropRecord> saved, DynamicBuffer<FoundDrop> found)
        {
            var known = new HashSet<(ContentId Enemy, ContentId Item)>();
            foreach (var record in saved)
            {
                var enemy = new ContentId(record?.EnemyId ?? 0);
                var item = new ContentId(record?.ItemId ?? 0);
                if (_content.Value.FindEnemy(enemy) < 0 || _content.Value.FindItem(item) < 0)
                {
                    _context.Warn($"The save has a drop of an unknown enemy or item, {item.Value} from {enemy.Value}; it is skipped.");
                    continue;
                }

                if (!known.Add((enemy, item)))
                {
                    _context.Warn($"The save has the drop {item.Value} from the enemy {enemy.Value} twice; the first is kept.");
                    continue;
                }

                found.Add(new FoundDrop { EnemyId = enemy, ItemId = item });
            }
        }

        private void RestoreItems(List<int> saved, DynamicBuffer<FoundItem> found)
        {
            var known = new HashSet<ContentId>();
            foreach (int id in saved)
            {
                var item = new ContentId(id);
                if (_content.Value.FindItem(item) < 0)
                {
                    _context.Warn($"The save has an unknown item {id} found; it is skipped.");
                    continue;
                }

                if (!known.Add(item))
                {
                    _context.Warn($"The save has the item {id} found twice; the first is kept.");
                    continue;
                }

                found.Add(new FoundItem { ItemId = item });
            }
        }
    }
}
