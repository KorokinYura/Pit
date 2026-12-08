using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    public sealed class ContentBlobTests
    {
        [Test]
        public void ContentId_SameKeySameValue()
        {
            Assert.That(new ContentId("rat"), Is.EqualTo(new ContentId("rat")));
        }

        [Test]
        public void ContentId_DefaultIsNone()
        {
            Assert.That(default(ContentId).IsNone, Is.True);
        }

        [Test]
        public void ContentId_FromStoredValue_EqualsKeyId()
        {
            Assert.That(new ContentId(new ContentId("rat").Value), Is.EqualTo(new ContentId("rat")));
        }

        [Test]
        public void Build_FindEnemyByKey()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            var index = blob.Value.FindEnemy(new ContentId("rat"));
            Assert.That(blob.Value.Enemies[index].XpReward, Is.EqualTo(20));
        }

        [Test]
        public void Build_UnknownId_ReturnsMinusOne()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            Assert.That(blob.Value.FindSkill(new ContentId("nope")), Is.EqualTo(-1));
        }

        [Test]
        public void Build_KeepsKeys()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId("rat_tail"))].Key.ToString(), Is.EqualTo("rat_tail"));
            Assert.That(content.Classes[content.FindClass(new ContentId("warrior"))].Key.ToString(), Is.EqualTo("warrior"));
            Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat"))].Key.ToString(), Is.EqualTo("rat"));
            Assert.That(content.Locations[content.FindLocation(new ContentId("field"))].Key.ToString(), Is.EqualTo("field"));
        }

        [Test]
        public void Build_KeyOfMaxLength_IsCopiedIntact()
        {
            var definitions = new TestContent().Create();
            var key = new string('k', 61);
            definitions.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Resource, MaxStack = 1 });
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var content = ref blob.Value;
            Assert.That(content.Items[content.FindItem(new ContentId(key))].Key.ToString(), Is.EqualTo(key));
        }

        [Test]
        public void Build_KeyTooLong_Throws()
        {
            var definitions = new TestContent().Create();
            var key = new string('k', 62);
            definitions.Items.Add(new ItemDefinition { Key = key, Kind = ItemKind.Resource, MaxStack = 1 });
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains(key.Substring(0, 20)));
        }

        [Test]
        public void Build_DuplicateKey_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Add(new ItemDefinition { Key = "rat_tail", Kind = ItemKind.Resource, MaxStack = 1 });
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("rat_tail"));
        }

        [Test]
        public void Build_UnknownReference_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Skills[0].Effect = "missing_fx";
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("missing_fx"));
        }

        [Test]
        public void Build_EnemyRangeAboveMinSearchRadius_Throws()
        {
            var rules = new DecisionRules { DefaultSearchRadius = 8f, MinSearchRadius = 3f, MaxSearchRadius = 20f };
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(new TestContent().Create(), default, rules).Dispose(), "bites reach 0.5");

            var longBite = new TestContent().Create();
            longBite.Skills.Find(skill => skill.Key == "bite").Range = 3.5f;
            Assert.That(() => new ContentBlobBuilder().Build(longBite, default, rules), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("bite"), "a basic attack");

            var longPoison = new TestContent().Create();
            longPoison.Skills.Find(skill => skill.Key == "poison_bite").Range = 3.5f;
            Assert.That(() => new ContentBlobBuilder().Build(longPoison, default, rules), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_king"), "an enemy-targeted skill");

            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(longPoison).Dispose(), "default rules skip the check");
        }

        [Test]
        public void Build_EffectWithoutDuration_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Effects.Find(e => e.Key == "poison").DurationTicks = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("poison"));
        }

        [Test]
        public void Build_BadCritStats_Throws()
        {
            var tooLikely = new TestContent().Create();
            tooLikely.Classes.Find(c => c.Key == "warrior").BaseStats.MagicCritChance = 1001;
            var negativePower = new TestContent().Create();
            negativePower.Classes.Find(c => c.Key == "warrior").BaseStats.BasicCritPower = -1;
            var negativeEnemyChance = new TestContent().Create();
            negativeEnemyChance.Enemies.Find(e => e.Key == "rat").Stats.PhysicalCritChance = -1;
            var chanceWithoutPower = new TestContent().Create();
            chanceWithoutPower.Enemies.Find(e => e.Key == "rat").Stats.BasicCritChance = 100;

            foreach (var (definitions, key) in new[] { (tooLikely, "warrior"), (negativePower, "warrior"), (negativeEnemyChance, "rat"), (chanceWithoutPower, "rat") })
            {
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains(key), key);
            }
        }

        [Test]
        public void Build_CritStats_Copied()
        {
            var definitions = new TestContent().Create();
            var warriorDefinition = definitions.Classes.Find(c => c.Key == "warrior");
            warriorDefinition.BaseStats.MagicCritChance = 1000;
            warriorDefinition.BaseStats.MagicCritPower = 200;
            using var content = new ContentBlobBuilder().Build(definitions);

            ref var warrior = ref content.Value.Classes[content.Value.FindClass(new ContentId("warrior"))];
            Assert.That(warrior.BaseStats.MagicCritChance, Is.EqualTo(1000));
        }

        [Test]
        public void Build_SkillKind_Copied()
        {
            using var content = new ContentBlobBuilder().Build(new TestContent().Create());

            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("spark"))].Kind, Is.EqualTo(SkillKind.Magic));
            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))].Kind, Is.EqualTo(SkillKind.Physical));
        }

        [Test]
        public void Build_ImpactTicks_Copied()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ImpactTicks = 4;
            using var content = new ContentBlobBuilder().Build(definitions);

            Assert.That(content.Value.Skills[content.Value.FindSkill(new ContentId("slash"))].ImpactTicks, Is.EqualTo(4));
        }

        [Test]
        public void Build_NegativeImpactTicks_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ImpactTicks = -1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));
        }

        [Test]
        public void Build_ImpactTicksAboveMax_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "slash").ImpactTicks = ContentBlobBuilder.MaxImpactTicks + 1;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("slash"));

            Skill(definitions, "slash").ImpactTicks = ContentBlobBuilder.MaxImpactTicks;
            Assert.That(() => new ContentBlobBuilder().Build(definitions).Dispose(), Throws.Nothing);
        }

        [Test]
        public void Build_ImpactTicksOnPassive_Throws()
        {
            var definitions = new TestContent().Create();
            Skill(definitions, "toughness").ImpactTicks = 2;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("toughness"));
        }

        [Test]
        public void Build_ClassCastSpeedZero_Throws()
        {
            var definitions = new TestContent().Create();
            Warrior(definitions).BaseStats.CastSpeed = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("warrior"));
        }

        [Test]
        public void Build_EnemyCastSpeedZero_Throws()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).Stats.CastSpeed = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat"));
        }

        [Test]
        public void Build_LootEntryWithMinAboveMax_Throws()
        {
            var definitions = new TestContent().Create();
            var entry = definitions.LootTables[0].Entries[0];
            entry.Min = 3;
            entry.Max = 2;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("rat_loot"));
        }

        /// <summary>The roll's upper bound is Max + 1 (exclusive), so int.MaxValue would overflow it, as with GoldMax.</summary>
        [Test]
        public void Build_LootEntryWithMaxAtIntMax_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.LootTables[0].Entries[0].Max = int.MaxValue;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("rat_loot"));
        }

        [Test]
        public void Build_UnitThatCanNotActOrMove_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Rat(d).Stats.AttackSpeed = 0, "rat"),
                (d => Rat(d).Stats.MoveSpeed = 0, "rat"),
                (d => Rat(d).Stats.MaxHp = 0, "rat"),
                (d => Rat(d).BodyRadius = 0f, "rat"),
                (d => Rat(d).BodyRadius = 0.5f, "rat"),
                (d => Warrior(d).BaseStats.AttackSpeed = 0, "warrior"),
                (d => Warrior(d).BaseStats.MaxHp = 0, "warrior"),
                (d => Warrior(d).BodyRadius = 0.6f, "warrior"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_BadEnemyRewards_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => { Rat(d).GoldMin = 10; Rat(d).GoldMax = 5; }, "rat"),
                (d => Rat(d).GoldMin = -1, "rat"),
                (d => Rat(d).GoldMax = int.MaxValue, "rat"),
                (d => Rat(d).XpReward = -1, "rat"),
                (d => Rat(d).AggroRange = -1f, "rat"),
                (d => Rat(d).AggroRange = float.NaN, "rat"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_EnemyWithEqualGoldBounds_Valid()
        {
            var definitions = new TestContent().Create();
            Rat(definitions).GoldMin = 0;
            Rat(definitions).GoldMax = 0;

            using var blob = new ContentBlobBuilder().Build(definitions);
            Assert.That(blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))].GoldMax, Is.EqualTo(0));
        }

        [Test]
        public void Build_BadSkillNumbers_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Skill(d, "battle_cry").DamagePercent = 50, "battle_cry"),
                (d => Skill(d, "drink_rage").DamagePercent = 10, "drink_rage"),
                (d => Skill(d, "slash").DamagePercent = -10, "slash"),
                (d => Skill(d, "slash").Range = -1f, "slash"),
                (d => Skill(d, "slash").CooldownTicks = -1, "slash"),
                (d => Skill(d, "slash").Range = float.NaN, "slash"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_SkillListedTwice_Throws()
        {
            var definitions = new TestContent().Create();
            Warrior(definitions).Skills.Add("battle_cry");

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("'warrior' lists skill 'battle_cry' twice"));
        }

        [Test]
        public void Build_BadLocation_Throws()
        {
            var cases = new (Action<ContentDefinitions> Break, string Key)[]
            {
                (d => Location(d, "arena").Size = new int2(0, 10), "arena"),
                (d => Location(d, "arena").Size = new int2(-2, -3), "arena"),
                (d => Location(d, "field").BlockedCells.Add(new int2(10, 10)), "field"),
                (d => Location(d, "field").SpawnPoints[0].Position = new float2(25f, 3f), "field"),
                (d => Location(d, "field").SpawnPoints[0].Position = new float2(-0.5f, 3f), "field"),
                (d => Location(d, "field").SpawnPoints[0].RespawnTicks = 0, "field"),
                (d => Location(d, "field").SpawnPoints[0].Position = new float2(float.NaN, 3f), "field"),
                (d => Location(d, "arena").EntryPosition = new float2(10.5f, 1.5f), "arena"),
                (d => Location(d, "arena").EntryPosition = new float2(float.NaN, 1.5f), "arena"),
                (d => Location(d, "arena").BlockedCells.Add(new int2(1, 1)), "arena"),
            };

            AssertEachThrows<ArgumentOutOfRangeException>(cases);
        }

        [Test]
        public void Build_LocationWalkability()
        {
            var definitions = new TestContent().Create();
            definitions.Locations.Find(l => l.Key == "arena").BlockedCells.Add(new int2(2, 3));
            using var blob = new ContentBlobBuilder().Build(definitions);
            ref var arena = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("arena"))];
            Assert.That(arena.Walkable[3 * 10 + 2], Is.False);
            Assert.That(arena.Walkable[0], Is.True);
        }

        private void AssertEachThrows<TException>((Action<ContentDefinitions> Break, string Key)[] cases) where TException : Exception
        {
            for (int i = 0; i < cases.Length; i++)
            {
                var definitions = new TestContent().Create();
                cases[i].Break(definitions);
                Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<TException>().With.Message.Contains(cases[i].Key), $"case {i}");
            }
        }

        private EnemyDefinition Rat(ContentDefinitions definitions)
        {
            return definitions.Enemies.Find(enemy => enemy.Key == "rat");
        }

        private ClassDefinition Warrior(ContentDefinitions definitions)
        {
            return definitions.Classes.Find(characterClass => characterClass.Key == "warrior");
        }

        private SkillDefinition Skill(ContentDefinitions definitions, string key)
        {
            return definitions.Skills.Find(skill => skill.Key == key);
        }

        private LocationDefinition Location(ContentDefinitions definitions, string key)
        {
            return definitions.Locations.Find(location => location.Key == key);
        }
    }
}
