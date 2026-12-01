using System.Collections.Generic;
using NUnit.Framework;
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
        public void Build_EffectWithoutDuration_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Effects.Find(e => e.Key == "poison").DurationTicks = 0;
            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains("poison"));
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
    }
}
