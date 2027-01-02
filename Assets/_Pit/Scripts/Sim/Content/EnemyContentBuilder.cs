#nullable enable
using System;
using System.Collections.Generic;
using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>
    /// Bakes the enemies and the loot tables they drop from.
    /// </summary>
    internal sealed class EnemyContentBuilder
    {
        private readonly ContentKeys _keys;
        private readonly UnitContentChecks _units;

        public EnemyContentBuilder(ContentKeys keys, UnitContentChecks units)
        {
            _keys = keys;
            _units = units;
        }

        public void BuildEnemies(ref BlobBuilder builder, ref ContentBlob root, List<EnemyDefinition> definitions, List<SkillDefinition> skills, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, enemy => enemy.Key);
            RejectSharedLootTables(sorted);
            var array = builder.Allocate(ref root.Enemies, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                entry.Key = _keys.ToFixedKey(definition.Key);
                _units.RejectBadCritStats(definition.Stats, definition.Key);
                _units.RejectEnemyMana(definition.Stats, definition.Key);
                _units.RejectBaseRegeneration(definition.Stats, definition.Key);
                _units.RejectModifierOnlyStats(definition.Stats, definition.Key);
                _units.RejectBadEnemyBlock(definition.Stats, definition.Key);
                _units.RejectBadEnemyResistance(definition.Stats, definition.Key);
                _units.RejectMissingDefense(definition.Stats, definition.Key);
                _units.RejectBadBody(definition.Stats, definition.BodyRadius, ContentBlobBuilder.MaxWideBodyRadius, definition.Key);
                RejectBadRewards(definition);
                RejectUnknownKind(definition);
                RejectBeastGold(definition);
                RejectBadLeash(definition);
                RejectUnknownTemperament(definition);
                RejectBadClan(definition);
                RejectBadDummy(definition);
                entry.Stats = definition.Stats;
                entry.BodyRadius = definition.BodyRadius;
                entry.BasicAttackSkillId = _keys.ResolveRequired(definition.BasicAttackSkill, ids.Skills, "skill", definition.Key);
                entry.XpReward = definition.XpReward;
                entry.GoldMin = definition.GoldMin;
                entry.GoldMax = definition.GoldMax;
                entry.LootTableId = _keys.ResolveOptional(definition.LootTable, ids.LootTables, "loot table", definition.Key);
                entry.AggroRange = definition.AggroRange;
                entry.LeashRange = definition.LeashRange;
                entry.Temperament = definition.Temperament;
                entry.ClanId = string.IsNullOrEmpty(definition.Clan) ? default : new ContentId(definition.Clan);
                entry.AssistRange = definition.AssistRange;
                entry.IsControlImmune = definition.IsControlImmune || definition.IsDummy;
                entry.IsDummy = definition.IsDummy;
                _keys.BuildSkillIds(ref builder, ref entry.SkillIds, definition.Skills, ids, definition.Key);
                entry.CanCharge = skills.Exists(skill => skill.ChargeSpeed > 0f && definition.Skills.Contains(skill.Key));
                entry.SummonSkillId = FindSummonSkill(definition, sorted, skills, ids);
                _units.RejectPassiveAttack(definition.BasicAttackSkill, ids, definition.Key);
                RejectPassiveSkill(definition, ids);
            }
        }

        /// <summary>
        /// The one skill by which the enemy calls others (SkillDefinition.Summon), none without one. Two would share one count
        /// (SummonState). Whom it calls acts, fits on any cell and calls nobody itself.
        /// </summary>
        private ContentId FindSummonSkill(EnemyDefinition definition, List<EnemyDefinition> enemies, List<SkillDefinition> skills, KnownIds ids)
        {
            var calls = skills.FindAll(skill => skill.SummonCount > 0 && definition.Skills.Contains(skill.Key));
            if (calls.Count == 0)
            {
                return default;
            }

            if (calls.Count > 1)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' has two skills that call others, '{calls[0].Key}' and '{calls[1].Key}'; it may have one.");
            }

            var called = enemies.Find(enemy => enemy.Key == calls[0].Summon);
            var calledId = new ContentId(called.Key);
            if (called.IsDummy || ids.WideEnemies.Contains(calledId) || ids.SummoningEnemies.Contains(calledId))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' calls '{called.Key}', which must be no dummy, narrower than BodyRadius {ContentBlobBuilder.MaxNarrowBodyRadius} and call nobody itself.");
            }

            return new ContentId(calls[0].Key);
        }

        /// <summary>An enemy only uses skills: it knows none, so a passive in its list would do nothing.</summary>
        private void RejectPassiveSkill(EnemyDefinition definition, KnownIds ids)
        {
            var passive = definition.Skills.Find(key => ids.PassiveSkills.Contains(new ContentId(key)));
            if (passive != null)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' lists the passive skill '{passive}'; only characters know passive skills.");
            }
        }

        /// <summary>
        /// Every enemy type has its own loot table, so one enemy's drops are tuned without touching another's: an enemy
        /// without one, or two enemies with the same one, throw ArgumentException naming the enemy keys. A dummy has none.
        /// </summary>
        private void RejectSharedLootTables(List<EnemyDefinition> enemies)
        {
            var owners = new Dictionary<string, string>();
            foreach (var enemy in enemies)
            {
                if (enemy.IsDummy)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(enemy.LootTable))
                {
                    throw new ArgumentException($"Enemy '{enemy.Key}' has no loot table; every enemy type needs its own.", nameof(enemies));
                }

                if (owners.TryGetValue(enemy.LootTable!, out var owner))
                {
                    throw new ArgumentException($"Enemies '{owner}' and '{enemy.Key}' share the loot table '{enemy.LootTable}'; every enemy type needs its own.", nameof(enemies));
                }

                owners.Add(enemy.LootTable!, enemy.Key);
            }
        }

        /// <summary>The gold roll needs 0 ≤ GoldMin ≤ GoldMax &lt; int.MaxValue (its upper bound is exclusive); experience is never negative.</summary>
        private void RejectBadRewards(EnemyDefinition definition)
        {
            if (definition.GoldMin < 0 || definition.GoldMax < definition.GoldMin || definition.GoldMax == int.MaxValue || definition.XpReward < 0 || !(definition.AggroRange >= 0f))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' needs 0 ≤ GoldMin ≤ GoldMax < {int.MaxValue}, XpReward ≥ 0 and AggroRange ≥ 0.");
            }
        }

        private void RejectUnknownKind(EnemyDefinition definition)
        {
            if (!Enum.IsDefined(typeof(CreatureKind), definition.Kind))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' has no known creature kind ({definition.Kind}).");
            }
        }

        /// <summary>Only a humanoid carries gold; what a beast pays is in its loot table.</summary>
        private void RejectBeastGold(EnemyDefinition definition)
        {
            if (definition.Kind != CreatureKind.Humanoid && definition.GoldMax > 0)
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' is a {definition.Kind} and needs GoldMin and GoldMax 0 ({definition.GoldMin}, {definition.GoldMax}): only humanoids drop gold.");
            }
        }

        /// <summary>
        /// Compares the two numbers only. AggroRange is from edge to edge and LeashRange from center to center, so an enemy with both
        /// alike still sees a little farther than its territory.
        /// </summary>
        private void RejectBadLeash(EnemyDefinition definition)
        {
            if (!(definition.LeashRange >= definition.AggroRange) || float.IsInfinity(definition.LeashRange))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' needs a finite LeashRange of at least its AggroRange ({definition.LeashRange}, {definition.AggroRange}).");
            }
        }

        private void RejectUnknownTemperament(EnemyDefinition definition)
        {
            if (!Enum.IsDefined(typeof(Temperament), definition.Temperament))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' has no known temperament ({definition.Temperament}).");
            }
        }

        /// <summary>A clan without a range would help nobody, a range without a clan has nobody to help.</summary>
        private void RejectBadClan(EnemyDefinition definition)
        {
            bool isInRange = string.IsNullOrEmpty(definition.Clan) ? definition.AssistRange == 0f : definition.AssistRange > 0f;
            if (!isInRange || float.IsInfinity(definition.AssistRange))
            {
                throw new ArgumentOutOfRangeException(nameof(definition), $"Enemy '{definition.Key}' needs a finite AssistRange above 0 with a clan and 0 without one ('{definition.Clan}', {definition.AssistRange}).");
            }
        }

        /// <summary>A dummy never acts and gives nothing, so a field that says otherwise is a mistake.</summary>
        private void RejectBadDummy(EnemyDefinition definition)
        {
            if (!definition.IsDummy)
            {
                return;
            }

            bool isGiving = definition.XpReward != 0 || definition.GoldMax != 0 || !string.IsNullOrEmpty(definition.LootTable);
            bool isActing = definition.AggroRange != 0f || definition.Temperament != Temperament.Passive || !string.IsNullOrEmpty(definition.Clan) || definition.Skills.Count > 0;
            if (isGiving || isActing)
            {
                throw new ArgumentException($"Enemy '{definition.Key}' is a dummy: it needs no experience, gold, loot table, clan or skills, AggroRange 0 and the {Temperament.Passive} temperament.", nameof(definition));
            }
        }

        public void BuildLootTables(ref BlobBuilder builder, ref ContentBlob root, List<LootTableDefinition> definitions, KnownIds ids)
        {
            var sorted = _keys.SortById(definitions, table => table.Key);
            var array = builder.Allocate(ref root.LootTables, sorted.Count);
            for (int i = 0; i < sorted.Count; i++)
            {
                var definition = sorted[i];
                ref var entry = ref array[i];
                entry.Id = new ContentId(definition.Key);
                var entries = builder.Allocate(ref entry.Entries, definition.Entries.Count);
                for (int e = 0; e < definition.Entries.Count; e++)
                {
                    var loot = definition.Entries[e];
                    // The count roll's upper bound is Max + 1 (exclusive), so Max can't be int.MaxValue (as GoldMax).
                    if (loot.ChancePermille < 0 || loot.ChancePermille > 1000 || loot.Min < 1 || loot.Max < loot.Min || loot.Max == int.MaxValue)
                    {
                        throw new ArgumentOutOfRangeException(nameof(definitions), $"Loot table '{definition.Key}' entry '{loot.Item}' needs a chance in 0..1000 and 1 <= Min <= Max < {int.MaxValue}.");
                    }

                    entries[e] = new LootEntryBlob
                    {
                        ItemId = _keys.ResolveRequired(loot.Item, ids.Items, "item", definition.Key),
                        ChancePermille = loot.ChancePermille,
                        Min = loot.Min,
                        Max = loot.Max,
                    };
                }

                BuildLootRolls(ref builder, ref entry.Rolls, definition, ids);
            }
        }

        private void BuildLootRolls(ref BlobBuilder builder, ref BlobArray<LootRollBlob> rolls, LootTableDefinition definition, KnownIds ids)
        {
            var array = builder.Allocate(ref rolls, definition.Rolls.Count);
            for (int r = 0; r < definition.Rolls.Count; r++)
            {
                var roll = definition.Rolls[r];
                if (roll.ChancePerMillion < 1 || roll.ChancePerMillion > 1_000_000 || roll.Items.Count == 0)
                {
                    throw new ArgumentOutOfRangeException(nameof(definition), $"Loot table '{definition.Key}' roll {r} needs a chance in 1..1000000 ({roll.ChancePerMillion}) and at least one item.");
                }

                array[r].ChancePerMillion = roll.ChancePerMillion;
                var items = builder.Allocate(ref array[r].ItemIds, roll.Items.Count);
                var listed = new HashSet<ContentId>();
                for (int i = 0; i < roll.Items.Count; i++)
                {
                    items[i] = _keys.ResolveRequired(roll.Items[i], ids.Items, "item", definition.Key);
                    if (!listed.Add(items[i]))
                    {
                        throw new ArgumentOutOfRangeException(nameof(definition), $"Loot table '{definition.Key}' roll {r} lists '{roll.Items[i]}' twice; its items are equally likely.");
                    }
                }
            }
        }
    }
}
