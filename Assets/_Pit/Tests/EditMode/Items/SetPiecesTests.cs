using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;

namespace Pit.Tests.Items
{
    /// <summary>
    /// Which sets the worn pieces count for and which of those give their bonuses (SetPieces, which the stats, the item card and the
    /// tooltip ask), on the shipped sets: a step's gloves and boots are in its robe, light and heavy set. battered_cuirass (heavy)
    /// and leather_armor (light) are in none.
    /// </summary>
    public sealed class SetPiecesTests
    {
        private BlobAssetReference<ContentBlob> _content;

        [OneTimeSetUp]
        public void OneTimeSetUp()
        {
            _content = new ContentBlobBuilder().Build(new ShippedContent().Create());
        }

        [OneTimeTearDown]
        public void OneTimeTearDown()
        {
            _content.Dispose();
        }

        /// <summary>A set counts all its worn pieces, a shared one too.</summary>
        [TestCase("", "")]
        [TestCase("greywatch_gloves greywatch_boots", "greywatch_armor_set 2, greywatch_leathers_set 2, greywatch_robe_set 2")]
        [TestCase("greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_armor_set 2, greywatch_leathers_set 3, greywatch_robe_set 3")]
        [TestCase("militia_hood militia_robe", "militia_robe_set 2")]
        public void Read_Counts(string gear, string counts)
        {
            using var equipment = Wear(gear);
            ref var content = ref _content.Value;
            var worn = default(SetPieces).Read(equipment, ref content);

            var found = new List<string>();
            for (int i = 0; i < content.Sets.Length; i++)
            {
                int count = worn.CountOf(content.Sets[i].Id);
                if (count > 0)
                {
                    found.Add($"{content.Sets[i].Key} {count}");
                }
            }

            found.Sort(StringComparer.Ordinal);
            Assert.That(string.Join(", ", found), Is.EqualTo(counts));
        }

        /// <summary>A worn piece shows its set that gives the bonuses; any other the one that gives them, else has the most worn pieces, a tie as for the bonuses.</summary>
        [TestCase("greywatch_gloves", "greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_robe_set")]
        [TestCase("greywatch_boots", "greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_robe_set")]
        [TestCase("greywatch_cap", "greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_leathers_set")]
        [TestCase("greywatch_gloves", "greywatch_cap battered_cuirass", "greywatch_leathers_set")]
        [TestCase("greywatch_gloves", "greywatch_hood greywatch_armor", "greywatch_armor_set")]
        [TestCase("greywatch_gloves", "battered_cuirass", "greywatch_armor_set")]
        [TestCase("greywatch_gloves", "", "greywatch_robe_set")]
        [TestCase("greywatch_cap", "greywatch_hood greywatch_robe", "greywatch_leathers_set")]
        [TestCase("battered_cuirass", "greywatch_hood greywatch_robe", "")]
        public void ShownSetOf(string item, string gear, string set)
        {
            using var equipment = Wear(gear);
            ref var content = ref _content.Value;
            var rule = default(SetPieces);

            var shown = rule.ShownSetOf(ref content.Items[content.FindItem(new ContentId(item))], rule.Read(equipment, ref content), ref content);

            Assert.That(shown, Is.EqualTo(set.Length > 0 ? new ContentId(set) : default));
        }

        /// <summary>
        /// Of the sets that share a worn piece one gives its bonuses, each reached step's once: the one with the most worn pieces, at a
        /// tie the one of the worn armor's type, whatever set that armor is from, then the first (robe, light, heavy). Sets that share
        /// none give theirs together.
        /// </summary>
        [TestCase("", "")]
        [TestCase("greywatch_gloves greywatch_boots", "greywatch_robe_set 2")]
        [TestCase("battered_cuirass greywatch_gloves greywatch_boots", "greywatch_armor_set 2")]
        [TestCase("leather_armor greywatch_gloves greywatch_boots", "greywatch_leathers_set 2")]
        [TestCase("greywatch_cap greywatch_robe", "", TestName = "AddReachedSteps_APieceOfEachOfTwoSets_None")]
        [TestCase("greywatch_cap greywatch_robe greywatch_gloves", "greywatch_robe_set 2")]
        [TestCase("greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_robe_set 2")]
        [TestCase("greywatch_cap greywatch_gloves", "greywatch_leathers_set 2")]
        [TestCase("greywatch_hood battered_cuirass greywatch_gloves greywatch_boots", "greywatch_robe_set 2", TestName = "AddReachedSteps_MostWornBeforeTheArmorsType")]
        [TestCase("greywatch_hood greywatch_robe greywatch_gloves greywatch_boots", "greywatch_robe_set 2, greywatch_robe_set 4")]
        [TestCase("greywatch_helmet greywatch_armor greywatch_gloves greywatch_boots", "greywatch_armor_set 2, greywatch_armor_set 4")]
        [TestCase("militia_hood militia_robe greywatch_gloves greywatch_boots", "greywatch_robe_set 2, militia_robe_set 2")]
        [TestCase("greywatch_hood militia_armor militia_gloves greywatch_boots", "greywatch_robe_set 2, militia_armor_set 2")]
        public void AddReachedSteps_OneOfTheSetsThatShareAPiece(string gear, string steps)
        {
            AssertReached(_content, gear, steps);
        }

        /// <summary>
        /// Sets joined only through a third: here the robe set shares the gloves with the light one, the heavy set the boots. The
        /// best set gives its bonuses, and any other that shares no worn piece with one that gives.
        /// </summary>
        [TestCase("greywatch_hood greywatch_armor greywatch_gloves greywatch_boots", "greywatch_armor_set 2, greywatch_robe_set 2")]
        [TestCase("greywatch_hood leather_armor greywatch_gloves greywatch_boots", "greywatch_leathers_set 2")]
        public void AddReachedSteps_SetsJoinedThroughAThird(string gear, string steps)
        {
            var definitions = new ShippedContent().Create();
            foreach (var (key, missing) in new[] { ("greywatch_robe_set", "greywatch_boots"), ("greywatch_armor_set", "greywatch_gloves") })
            {
                var set = definitions.Sets.Find(candidate => candidate.Key == key);
                set.Items.Remove(missing);
                set.Steps.RemoveAt(1);
            }

            using var content = new ContentBlobBuilder().Build(definitions);
            AssertReached(content, gear, steps);
        }

        /// <summary>The bonuses are those of the named steps ("greywatch_robe_set 2"), each once.</summary>
        private void AssertReached(BlobAssetReference<ContentBlob> blob, string gear, string steps)
        {
            using var equipment = Wear(gear);
            using var modifiers = new NativeList<StatModifier>(Allocator.Temp);
            ref var content = ref blob.Value;

            default(SetPieces).AddReachedSteps(modifiers, equipment, ref content);

            var expected = new List<(ContentId, StatType, int, int)>();
            foreach (string step in steps.Split(", ", StringSplitOptions.RemoveEmptyEntries))
            {
                var words = step.Split(' ');
                ref var set = ref content.Sets[content.FindSet(new ContentId(words[0]))];
                for (int s = 0; s < set.Steps.Length; s++)
                {
                    for (int m = 0; set.Steps[s].Pieces == int.Parse(words[1]) && m < set.Steps[s].Modifiers.Length; m++)
                    {
                        var modifier = set.Steps[s].Modifiers[m];
                        expected.Add((set.Id, modifier.Stat, modifier.Flat, modifier.Percent));
                    }
                }
            }

            var added = new List<(ContentId, StatType, int, int)>();
            foreach (var modifier in modifiers)
            {
                added.Add((modifier.SourceSetId, modifier.Stat, modifier.Flat, modifier.Percent));
            }

            Assert.That(added, Is.EquivalentTo(expected));
        }

        /// <summary>The pieces, each in the first slot it fits.</summary>
        private NativeArray<EquipmentSlot> Wear(string gear)
        {
            ref var content = ref _content.Value;
            var layout = default(EquipmentLayout);
            var equipment = new NativeArray<EquipmentSlot>(layout.Count, Allocator.Temp);
            foreach (string key in gear.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                int item = content.FindItem(new ContentId(key));
                Assert.That(item, Is.GreaterThanOrEqualTo(0), key);
                int slot = 0;
                while (!default(EquipmentFit).Fits(content.Items[item].Equipment, layout.KindAt(slot)))
                {
                    slot++;
                }

                equipment[slot] = new EquipmentSlot { Kind = layout.KindAt(slot), ItemId = new ContentId(key) };
            }

            return equipment;
        }
    }
}
