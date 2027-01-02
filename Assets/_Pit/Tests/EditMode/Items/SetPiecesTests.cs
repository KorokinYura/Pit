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
    /// Which set each worn piece counts for (SetPieces, which the stats, the item card and the tooltip ask), on the shipped sets: a step's
    /// gloves and boots are in its robe, light and heavy set. battered_cuirass (heavy) and leather_armor (light) are in none.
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

        /// <summary>Every worn piece counts for one set: a shared one evens out the sets that have a worn piece of their own.</summary>
        [TestCase("", "")]
        [TestCase("greywatch_hood greywatch_robe greywatch_gloves greywatch_boots", "greywatch_robe_set 4")]
        [TestCase("greywatch_helmet greywatch_armor greywatch_gloves greywatch_boots", "greywatch_armor_set 4")]
        [TestCase("greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_leathers_set 2, greywatch_robe_set 2")]
        [TestCase("greywatch_cap greywatch_robe greywatch_gloves", "greywatch_leathers_set 1, greywatch_robe_set 2", TestName = "Deal_Tie_TheWornArmorsType")]
        [TestCase("greywatch_hood greywatch_armor greywatch_boots", "greywatch_armor_set 2, greywatch_robe_set 1", TestName = "Deal_Tie_TheWornArmorsTypeBeforeTheFirst")]
        [TestCase("militia_hood militia_robe greywatch_gloves greywatch_boots", "greywatch_robe_set 2, militia_robe_set 2")]
        [TestCase("greywatch_hood militia_armor militia_gloves greywatch_boots", "greywatch_robe_set 2, militia_armor_set 2")]
        public void Deal_CountsOfTheSets(string gear, string counts)
        {
            Assert.That(CountsOn(gear), Is.EqualTo(counts));
        }

        /// <summary>Shared pieces alone all go to one set: the worn armor's type decides, whatever set that armor is from, or none; else the first.</summary>
        [TestCase("greywatch_gloves greywatch_boots", "greywatch_robe_set 2")]
        [TestCase("battered_cuirass greywatch_gloves greywatch_boots", "greywatch_armor_set 2")]
        [TestCase("leather_armor greywatch_gloves greywatch_boots", "greywatch_leathers_set 2")]
        [TestCase("militia_armor greywatch_gloves greywatch_boots", "greywatch_armor_set 2, militia_armor_set 1")]
        [TestCase("greywatch_hood battered_cuirass greywatch_gloves greywatch_boots", "greywatch_robe_set 3", TestName = "Deal_OwnPieceBeforeTheWornArmorsType")]
        public void Deal_NoPieceOfTheirOwn_OneSet(string gear, string counts)
        {
            Assert.That(CountsOn(gear), Is.EqualTo(counts));
        }

        /// <summary>A worn piece shows the set it counts for; any other the one of its sets with the most counted pieces, a tie as in the dealing.</summary>
        [TestCase("greywatch_gloves", "greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_robe_set")]
        [TestCase("greywatch_boots", "greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_leathers_set")]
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

            var shown = rule.ShownSetOf(ref content.Items[content.FindItem(new ContentId(item))], rule.Deal(equipment, ref content), ref content);

            Assert.That(shown, Is.EqualTo(set.Length > 0 ? new ContentId(set) : default));
        }

        /// <summary>The bonuses are those of the counts, each step's once.</summary>
        [TestCase("greywatch_cap greywatch_robe greywatch_gloves greywatch_boots", "greywatch_leathers_set 2, greywatch_robe_set 2")]
        [TestCase("greywatch_gloves greywatch_boots", "greywatch_robe_set 2")]
        [TestCase("greywatch_helmet greywatch_armor greywatch_gloves greywatch_boots", "greywatch_armor_set 2, greywatch_armor_set 4")]
        [TestCase("greywatch_cap greywatch_robe", "")]
        public void AddReachedSteps_EachStepOnce(string gear, string steps)
        {
            using var equipment = Wear(gear);
            using var modifiers = new NativeList<StatModifier>(Allocator.Temp);
            ref var content = ref _content.Value;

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

        /// <summary>The sets with counted pieces and their counts, "greywatch_robe_set 2", by their keys.</summary>
        private string CountsOn(string gear)
        {
            using var equipment = Wear(gear);
            ref var content = ref _content.Value;
            var dealt = default(SetPieces).Deal(equipment, ref content);
            var counts = new List<string>();
            for (int i = 0; i < content.Sets.Length; i++)
            {
                int count = dealt.CountOf(content.Sets[i].Id);
                if (count > 0)
                {
                    counts.Add($"{content.Sets[i].Key} {count}");
                }
            }

            counts.Sort(StringComparer.Ordinal);
            return string.Join(", ", counts);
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
