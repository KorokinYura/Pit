using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>
    /// What the interface calls a skill for one character (SkillUser.NameOf). Spin's upgrades stand on the warrior's Learnable
    /// list in the order of the constants, but for the last two, which are on no list; each gives a name, except one.
    /// </summary>
    public sealed class SkillUserTests
    {
        private const string Spin = AreaContent.Spin;
        private const string First = "first_spin";
        private const string Second = "second_spin";
        /// <summary>Works only with a sword.</summary>
        private const string Sword = "sword_spin";
        /// <summary>Last on the list, without a name.</summary>
        private const string Nameless = "nameless_spin";
        private const string Unlisted = "unlisted_spin";
        private const string AlsoUnlisted = "also_unlisted_spin";
        /// <summary>How many upgraded skills of one character are always counted (SkillUser's list may hold more).</summary>
        private const int UpgradedSkills = 10;

        private readonly List<Object> _created = new List<Object>();
        private SimTestWorld _sim = null!;
        private ContentAssetIndex _assets = null!;
        // So that no two have one name.
        private int _hired;

        [SetUp]
        public void SetUp()
        {
            try
            {
                var content = new AreaContent().Add(new TestContent().Create());
                var warrior = content.Classes.Find(characterClass => characterClass.Key == "warrior");
                var spin = content.Skills.Find(skill => skill.Key == Spin);
                spin.HitIntervalTicks = 1;
                var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
                _created.Add(catalog);
                AddAsset(catalog, Spin).DisplayName = "Spin";
                foreach (string upgrade in new[] { First, Second, Sword, Nameless, Unlisted, AlsoUnlisted })
                {
                    content.Skills.Add(new SkillDefinition { Key = upgrade, IsPassive = true, UpgradedSkill = Spin, ExtraHits = 1, Weapons = upgrade == Sword ? WeaponType.OneHandedSword : WeaponType.None });
                    AddAsset(catalog, upgrade).UpgradedName = upgrade == Nameless ? "" : NameBy(upgrade);
                }

                foreach (string upgrade in new[] { First, Second, Sword, Nameless })
                {
                    warrior.Learnable.Add(new LearnableSkillDefinition { Skill = upgrade });
                }

                for (int i = 0; i < UpgradedSkills; i++)
                {
                    content.Skills.Add(new SkillDefinition { Key = SkillKey(i), Target = SkillTarget.EnemiesAround, Range = AreaContent.SpinRange, CooldownTicks = 10, DamagePercent = 100, HitIntervalTicks = 1 });
                    content.Skills.Add(new SkillDefinition { Key = UpgradeKey(i), IsPassive = true, UpgradedSkill = SkillKey(i), ExtraHits = 1 });
                    AddAsset(catalog, UpgradeKey(i)).UpgradedName = NameBy(UpgradeKey(i));
                }

                _sim = new SimTestWorld(content, decisions: false);
                _assets = new ContentAssetIndex(catalog);
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _sim?.Dispose();
            _sim = null!;
            foreach (var created in _created)
            {
                Object.DestroyImmediate(created);
            }

            _created.Clear();
        }

        [Test]
        public void NameOf_NoUpgrade_OwnName()
        {
            Assert.That(NameFor(Hire()), Is.EqualTo("Spin"));
        }

        [Test]
        public void NameOf_KnownUpgrade_ItsName_OnlyForWhoKnowsIt()
        {
            var hero = Hire(First);
            var other = Hire();

            Assert.That(NameFor(hero), Is.EqualTo(NameBy(First)));
            Assert.That(NameFor(other), Is.EqualTo("Spin"));
        }

        [Test]
        public void NameOf_UpgradeWithoutName_OwnName()
        {
            Assert.That(NameFor(Hire(Nameless)), Is.EqualTo("Spin"));
        }

        /// <summary>The later on the class's list, whatever the order they were learned in; one without a name doesn't count.</summary>
        [Test]
        public void NameOf_SeveralUpgrades_LaterOnTheListWins()
        {
            Assert.That(NameFor(Hire(First, Second, Nameless)), Is.EqualTo(NameBy(Second)));
            Assert.That(NameFor(Hire(Nameless, Second, First)), Is.EqualTo(NameBy(Second)));
        }

        [Test]
        public void NameOf_UnlistedUpgrade_LosesToAListedOne()
        {
            Assert.That(NameFor(Hire(Unlisted)), Is.EqualTo(NameBy(Unlisted)), "alone it names the skill");
            Assert.That(NameFor(Hire(First, Unlisted)), Is.EqualTo(NameBy(First)));
            Assert.That(NameFor(Hire(Unlisted, First)), Is.EqualTo(NameBy(First)));
        }

        [Test]
        public void NameOf_TwoUnlistedUpgrades_SameWhateverTheOrder()
        {
            Assert.That(NameFor(Hire(Unlisted, AlsoUnlisted)), Is.EqualTo(NameFor(Hire(AlsoUnlisted, Unlisted))));
        }

        /// <summary>An upgrade names its skill only while its own requirements are met, and the snapshot tells that the name changed.</summary>
        [Test]
        public void NameOf_UpgradeNeedsGear_FollowsIt()
        {
            var hero = Hire(First, Sword);
            var before = UserOf(hero);
            Assert.That(NameFor(hero), Is.EqualTo(NameBy(First)), "no sword");

            _sim.Equip(hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));

            Assert.That(NameFor(hero), Is.EqualTo(NameBy(Sword)));
            Assert.That(UserOf(hero).Equals(before), Is.False);
        }

        /// <summary>Two upgrades that add the same but name the skill otherwise make another user.</summary>
        [Test]
        public void Equals_OtherNamingUpgrade_Differs()
        {
            var first = UserOf(Hire(First));

            Assert.That(first.Equals(UserOf(Hire(Second))), Is.False);
            Assert.That(first.Equals(UserOf(Hire(First))), Is.True);
        }

        /// <summary>A bigger entry must not shrink the list below ten skills: those past its end lose bonus and name.</summary>
        [Test]
        public void TenUpgradedSkills_AllCounted()
        {
            var user = UserOf(Hire(Enumerable.Range(0, UpgradedSkills).Select(UpgradeKey).ToArray()));

            for (int i = 0; i < UpgradedSkills; i++)
            {
                var skill = new ContentId(SkillKey(i));
                Assert.That((user.BonusOf(skill).Hits, user.NameOf(skill, _assets)), Is.EqualTo((1, NameBy(UpgradeKey(i)))), SkillKey(i));
            }
        }

        private string SkillKey(int index)
        {
            return $"skill_{index}";
        }

        private string UpgradeKey(int index)
        {
            return $"upgrade_{index}";
        }

        private string NameBy(string upgrade)
        {
            return $"Spin by {upgrade}";
        }

        private SkillAsset AddAsset(ContentCatalog catalog, string key)
        {
            var asset = ScriptableObject.CreateInstance<SkillAsset>();
            asset.name = key;
            _created.Add(asset);
            catalog.Assets.Add(asset);
            return asset;
        }

        /// <summary>A warrior who learned these skills in this order.</summary>
        private Entity Hire(params string[] skills)
        {
            var hero = _sim.Hire($"hero{_hired++}", "warrior");
            foreach (string skill in skills)
            {
                _sim.SetKnownLevel(hero, skill, 1);
            }

            return hero;
        }

        private string NameFor(Entity character)
        {
            return UserOf(character).NameOf(new ContentId(Spin), _assets);
        }

        private SkillUser UserOf(Entity character)
        {
            return default(SkillUseCheck).UserOf(_sim.EntityManager, character, _assets, ref _sim.GetSingleton<ContentDatabase>().Blob.Value);
        }
    }
}
