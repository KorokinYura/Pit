using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Authoring
{
    public sealed class ContentAssetConverterTests
    {
        private readonly List<ScriptableObject> _created = new List<ScriptableObject>();
        private TestMaps _maps = null!;

        [SetUp]
        public void CreateMaps()
        {
            _maps = new TestMaps();
        }

        [TearDown]
        public void DestroyAssets()
        {
            foreach (var asset in _created)
            {
                Object.DestroyImmediate(asset);
            }

            _created.Clear();
            _maps.Dispose();
        }

        [Test]
        public void Convert_UsesAssetNamesAsKeys()
        {
            var slash = Create<SkillAsset>("slash");
            var warrior = Create<ClassAsset>("warrior");
            warrior.IsStarter = true;
            warrior.Lines.AddRange(new[] { "Near.", "Sturdy." });
            warrior.BasicAttack = slash;
            warrior.AutoAttacks = false;
            warrior.Skills.Add(slash);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { slash, warrior });

            Assert.That(content.Skills[0].Key, Is.EqualTo("slash"));
            Assert.That(content.Classes[0].Key, Is.EqualTo("warrior"));
            Assert.That(content.Classes[0].IsStarter, Is.True);
            Assert.That(content.Classes[0].BasicAttackSkill, Is.EqualTo("slash"));
            Assert.That(content.Classes[0].AutoAttacks, Is.False);
            Assert.That(content.Classes[0].Skills, Is.EqualTo(new[] { "slash" }));
        }

        [Test]
        public void Converter_BakesStartingGear()
        {
            var slash = Create<SkillAsset>("slash");
            var armor = Create<ItemAsset>("cloth_armor");
            armor.Kind = ItemKind.Equipment;
            armor.Equipment = EquipmentType.Armor;
            armor.Armor = ArmorType.Robe;
            var warrior = Create<ClassAsset>("warrior");
            warrior.IsStarter = true;
            warrior.Lines.AddRange(new[] { "Near.", "Sturdy." });
            warrior.BaseStats = new StatBlock { MaxHp = 100, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 };
            warrior.BasicAttack = slash;
            warrior.Skills.Add(slash);
            warrior.StartingGear.Add(armor);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { slash, armor, warrior });
            Assert.That(content.Classes[0].StartingGear, Is.EqualTo(new[] { "cloth_armor" }));

            using var blob = new ContentBlobBuilder().Build(content);
            ref var gear = ref blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].StartingGear;
            Assert.That(gear.Length, Is.EqualTo(1), "the class blob lists the items");
            Assert.That(gear[0].ItemId, Is.EqualTo(new ContentId("cloth_armor")));
        }

        [Test]
        public void Converter_ConvertsBothLists()
        {
            var appearance = Create<AppearanceAsset>("appearance");
            appearance.MaleHairstyles.Add(new AppearanceOption { Key = "hair_short" });
            appearance.MaleHairstyles.Add(new AppearanceOption { Key = "hair_shaved" });
            appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "hair_long" });
            appearance.FemaleHairstyles.Add(new AppearanceOption { Key = "hair_bob" });
            appearance.Beards.Add(new AppearanceOption { Key = "beard_full" });
            appearance.SkinTones.Add(new SkinTone { Key = "skin_light", Color = Color.white });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { appearance });

            Assert.That(content.Appearance, Is.Not.Null);
            Assert.That(content.Appearance!.Key, Is.EqualTo("appearance"));
            Assert.That(content.Appearance.MaleHairstyles, Is.EqualTo(new[] { "hair_short", "hair_shaved" }), "in the asset's order");
            Assert.That(content.Appearance.FemaleHairstyles, Is.EqualTo(new[] { "hair_long", "hair_bob" }));
            Assert.That(content.Appearance.Beards, Is.EqualTo(new[] { "beard_full" }));
            Assert.That(content.Appearance.SkinTones, Is.EqualTo(new[] { "skin_light" }));
        }

        [Test]
        public void Convert_TwoAppearanceAssets_Throws()
        {
            var first = Create<AppearanceAsset>("appearance");
            var second = Create<AppearanceAsset>("more_appearance");

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { first, second }), Throws.ArgumentException.With.Message.Contains("more_appearance"));
        }

        /// <summary>The shipped skin tones are the colours the art was drawn for (sRGB 0-255).</summary>
        [Test]
        public void ShippedAppearance_SkinColours()
        {
            var appearance = new ShippedContent().LoadCatalog().Assets.Find(asset => asset is AppearanceAsset) as AppearanceAsset;

            Assert.That(appearance, Is.Not.Null, "the catalog lists the appearance asset");
            var expected = new Dictionary<string, Color32>
            {
                ["skin_light"] = new Color32(232, 200, 170, 255),
                ["skin_fair"] = new Color32(214, 180, 142, 255),
                ["skin_tan"] = new Color32(188, 142, 104, 255),
                ["skin_dark"] = new Color32(156, 114, 86, 255),
            };
            Assert.That(appearance!.SkinTones.Count, Is.EqualTo(expected.Count));
            foreach (var tone in appearance.SkinTones)
            {
                Assert.That((Color32)tone.Color, Is.EqualTo(expected[tone.Key]), tone.Key);
            }
        }

        [Test]
        public void ClassAsset_DefaultsTo5PercentAnd200()
        {
            var stats = Create<ClassAsset>("warrior").BaseStats;

            Assert.That((stats.BasicCritChance, stats.PhysicalCritChance, stats.MagicCritChance), Is.EqualTo((50, 50, 50)));
            Assert.That((stats.BasicCritPower, stats.PhysicalCritPower, stats.MagicCritPower), Is.EqualTo((200, 200, 200)));
            Assert.That((stats.AttackSpeed, stats.MoveSpeed), Is.EqualTo((100, 100)), "a new class can act and move");
            Assert.That(stats.CastSpeed, Is.EqualTo(100));
            var enemy = Create<EnemyAsset>("rat").Stats;
            Assert.That((enemy.AttackSpeed, enemy.MoveSpeed), Is.EqualTo((100, 100)), "a new enemy can act and move");
            Assert.That(enemy.CastSpeed, Is.EqualTo(100));
            Assert.That((enemy.BasicCritChance, enemy.PhysicalCritChance, enemy.MagicCritChance), Is.EqualTo((0, 0, 0)));
            Assert.That((enemy.BasicCritPower, enemy.PhysicalCritPower, enemy.MagicCritPower), Is.EqualTo((200, 200, 200)));
        }

        [Test]
        public void Convert_SkillKind()
        {
            var spark = Create<SkillAsset>("spark");
            spark.Kind = SkillKind.Magic;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { spark });

            Assert.That(content.Skills[0].Kind, Is.EqualTo(SkillKind.Magic));
        }

        [Test]
        public void Convert_SkillMagicDamagePercent()
        {
            var spark = Create<SkillAsset>("spark_strike");
            spark.MagicDamagePercent = 100;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { spark });

            Assert.That(content.Skills[0].MagicDamagePercent, Is.EqualTo(100));
        }

        [Test]
        public void Convert_SkillImpactTicks()
        {
            var slash = Create<SkillAsset>("slash");
            slash.ImpactTicks = 4;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { slash });

            Assert.That(content.Skills[0].ImpactTicks, Is.EqualTo(4));
        }

        [Test]
        public void Convert_SkillHits()
        {
            var twin = Create<SkillAsset>("twin");
            (twin.HitCount, twin.HitIntervalTicks) = (2, 3);
            var single = Create<SkillAsset>("single");

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { twin, single });

            Assert.That(content.Skills.ConvertAll(skill => (skill.Key, skill.HitCount, skill.HitIntervalTicks)), Is.EquivalentTo(new[] { ("twin", 2, 3), ("single", 1, 0) }));
        }

        [Test]
        public void Convert_SkillUpgrade()
        {
            var spin = Create<SkillAsset>("spin");
            var secondSpin = Create<SkillAsset>("second_spin");
            (secondSpin.IsPassive, secondSpin.UpgradedSkill, secondSpin.ExtraHits, secondSpin.ExtraAreaRadius) = (true, spin, 1, 0.5f);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { spin, secondSpin });

            Assert.That(content.Skills.ConvertAll(skill => (skill.Key, skill.UpgradedSkill, skill.ExtraHits, skill.ExtraAreaRadius)), Is.EquivalentTo(new[] { ("spin", (string?)null, 0, 0f), ("second_spin", "spin", 1, 0.5f) }));
        }

        [Test]
        public void Convert_NeedsClearLine()
        {
            var meteor = Create<SkillAsset>("meteor");
            meteor.NeedsClearLine = true;
            var rain = Create<SkillAsset>("rain");

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { meteor, rain });

            Assert.That(content.Skills.ConvertAll(skill => (skill.Key, skill.NeedsClearLine)), Is.EquivalentTo(new[] { ("meteor", true), ("rain", false) }));
        }

        [Test]
        public void Convert_ExtraEffect_AndNearSkill()
        {
            var ring = Create<SkillAsset>("ring");
            var ignite = Create<SkillAsset>("ignite");
            var burning = Create<EffectAsset>("burning");
            ring.StrikesWhoComesNear = true;
            (ignite.IsPassive, ignite.UpgradedSkill, ignite.ExtraEffect) = (true, ring, burning);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { ring, ignite, burning });

            Assert.That(content.Skills.ConvertAll(skill => (skill.Key, skill.ExtraEffect, skill.StrikesWhoComesNear)), Is.EquivalentTo(new[] { ("ring", (string?)null, true), ("ignite", "burning", false) }));
        }

        /// <summary>It would name nothing.</summary>
        [Test]
        public void Convert_UpgradedNameWithoutUpgradedSkill_Throws()
        {
            var toughness = Create<SkillAsset>("toughness");
            (toughness.IsPassive, toughness.UpgradedName) = (true, "Double spin");

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { toughness }), Throws.ArgumentException.With.Message.Contains("'toughness'").And.Message.Contains("UpgradedName"));
        }

        [Test]
        public void Convert_SkillProjectileSpeed()
        {
            var shot = Create<SkillAsset>("shoot");
            shot.ProjectileSpeed = 12f;
            shot.ProjectileClip.Frames = new[] { AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png") };

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { shot });

            Assert.That(content.Skills[0].ProjectileSpeed, Is.EqualTo(12f));
        }

        [Test]
        public void Convert_SkillArea()
        {
            var blast = Create<SkillAsset>("blast");
            (blast.AreaRadius, blast.ConeAngle, blast.MaxTargets) = (1.5f, 90, 5);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { blast });

            Assert.That((content.Skills[0].AreaRadius, content.Skills[0].ConeAngle, content.Skills[0].MaxTargets), Is.EqualTo((1.5f, 90, 5)));
        }

        [Test]
        public void Convert_SkillPushDistance()
        {
            var wave = Create<SkillAsset>("wave");
            wave.PushDistance = 2.5f;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { wave });

            Assert.That(content.Skills[0].PushDistance, Is.EqualTo(2.5f));
        }

        [Test]
        public void Convert_SkillThatPicksFarthest_AndOneThatSummons()
        {
            var leap = Create<SkillAsset>("leap");
            leap.PicksFarthest = true;
            var howl = Create<SkillAsset>("howl");
            (howl.SummonMinDistance, howl.SummonMaxDistance) = (6f, 10f);
            (howl.Summon, howl.SummonCount, howl.HealthTriggers) = (Create<EnemyAsset>("wolf"), 4, new List<int> { 70, 35 });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { leap, howl });

            Assert.That((content.Skills[0].PicksFarthest, content.Skills[0].Summon, content.Skills[0].SummonCount, content.Skills[0].HealthTriggers.Count), Is.EqualTo((true, (string?)null, 0, 0)));
            Assert.That((content.Skills[1].PicksFarthest, content.Skills[1].Summon, content.Skills[1].SummonCount), Is.EqualTo((false, "wolf", 4)));
            Assert.That((content.Skills[1].SummonMinDistance, content.Skills[1].SummonMaxDistance), Is.EqualTo((6f, 10f)));
            Assert.That(content.Skills[1].HealthTriggers, Is.EqualTo(new[] { 70, 35 }));
        }

        [Test]
        public void Convert_SkillChargeSpeed()
        {
            var charge = Create<SkillAsset>("charge");
            charge.ChargeSpeed = 10f;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { charge });

            Assert.That(content.Skills[0].ChargeSpeed, Is.EqualTo(10f));
        }

        /// <summary>It would fly unseen.</summary>
        [Test]
        public void Convert_ShotWithoutAClip_Throws()
        {
            var shot = Create<SkillAsset>("shoot");
            shot.ProjectileSpeed = 12f;

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { shot }), Throws.ArgumentException.With.Message.Contains("'shoot'").And.Message.Contains("ProjectileClip"));
        }

        /// <summary>Only a hit on one enemy that does damage plays them, a blow's as a shot's.</summary>
        [Test]
        public void Convert_ClipsOfAHitWithoutSuchAHit_Throws([Values] bool isAtTheFeet, [Values("on the user", "an area", "no damage")] string flaw)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png");
            var jab = Create<SkillAsset>("jab");
            (jab.ProjectileClip.Frames, jab.DamagePercent) = (new[] { sprite }, 100);
            (jab.HitClip.Frames, jab.StruckClip.Ground) = isAtTheFeet ? (new Sprite[0], new[] { sprite }) : (new[] { sprite }, new Sprite[0]);
            foreach (float projectileSpeed in new[] { 12f, 0f })
            {
                jab.ProjectileSpeed = projectileSpeed;
                Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { jab }), Throws.Nothing, "precondition: a shot and a blow may have one");
            }

            (jab.Target, jab.AreaRadius, jab.DamagePercent) = flaw switch
            {
                "on the user" => (SkillTarget.Self, 0f, 100),
                "an area" => (SkillTarget.Enemy, 2f, 100),
                _ => (SkillTarget.Enemy, 0f, 0),
            };

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { jab }), Throws.ArgumentException.With.Message.Contains("'jab'").And.Message.Contains(isAtTheFeet ? "StruckClip" : "HitClip"));
        }

        /// <summary>The magic part alone is damage too, and a strip alone is a clip.</summary>
        [Test]
        public void Convert_StruckClipOfAMagicBlow_Passes()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png");
            var jab = Create<SkillAsset>("jab");
            (jab.MagicDamagePercent, jab.StruckClip.Strips) = (100, new[] { new AreaStrip { Frames = new[] { sprite } } });
            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { jab }), Throws.Nothing);

            jab.MagicDamagePercent = 0;

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { jab }), Throws.ArgumentException.With.Message.Contains("StruckClip"));
        }

        /// <summary>Only an area that lands at the impact around a target falls anywhere: a shot's bursts later, and one around the user goes with it.</summary>
        [Test]
        public void Convert_FallingClipsWithoutAnAreaThatFalls_Throws([Values] bool isCircle, [Values("no area", "a shot", "around the user")] string flaw)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png");
            var rock = Create<SkillAsset>("rock");
            (rock.AreaRadius, rock.ProjectileClip.Frames) = (2f, new[] { sprite });
            (rock.CastCircle, rock.FallClip.Frames) = isCircle ? (new[] { sprite }, new Sprite[0]) : (new Sprite[0], new[] { sprite });
            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { rock }), Throws.Nothing, "precondition: an area around a target may");

            (rock.AreaRadius, rock.ProjectileSpeed, rock.Target) = flaw switch
            {
                "no area" => (0f, 0f, SkillTarget.Enemy),
                "a shot" => (2f, 12f, SkillTarget.Enemy),
                _ => (2f, 0f, SkillTarget.EnemiesAround),
            };

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { rock }), Throws.ArgumentException.With.Message.Contains("'rock'").And.Message.Contains(isCircle ? "CastCircle" : "FallClip"));
        }

        /// <summary>One of the two would never show.</summary>
        [Test]
        public void Convert_EffectWithTwoSigns_Throws()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png");
            var stunned = Create<EffectAsset>("stunned");
            stunned.MarkClip = new SpriteClip { Frames = new[] { sprite } };
            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { stunned }), Throws.Nothing, "precondition: one is fine");

            stunned.Mark = sprite;

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { stunned }), Throws.ArgumentException.With.Message.Contains("'stunned'").And.Message.Contains("MarkClip"));
        }

        /// <summary>A shot without a clip would wait over the head unseen, and one too many would never fly.</summary>
        [Test]
        public void Convert_WaitingShots_AsManyAsTheEffectLaunches([Values("missing", "too many", "without a skill", "incomplete")] string flaw)
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/_Pit/Art/Projectiles/arrow.png");
            var spike = Create<SkillAsset>("spike");
            (spike.ProjectileSpeed, spike.ProjectileClip.Frames, spike.HitCount, spike.HitIntervalTicks) = (12f, new[] { sprite }, 2, 1);
            var spikes = Create<EffectAsset>("spikes");
            spikes.LaunchedSkill = spike;
            spikes.WaitingShots = new[] { Waiting(sprite), Waiting(sprite) };
            Assert.That(new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { spike, spikes }).Effects.Single().LaunchedSkill, Is.EqualTo("spike"));

            switch (flaw)
            {
                case "missing":
                    spikes.WaitingShots = new[] { Waiting(sprite) };
                    break;
                case "too many":
                    spikes.WaitingShots = new[] { Waiting(sprite), Waiting(sprite), Waiting(sprite) };
                    break;
                case "without a skill":
                    spikes.LaunchedSkill = null;
                    break;
                default:
                    spikes.WaitingShots[1].Clip.Frames = new Sprite[0];
                    break;
            }

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { spike, spikes }), Throws.ArgumentException.With.Message.Contains("'spikes'").And.Message.Contains("WaitingShots"));
        }

        private WaitingShot Waiting(Sprite sprite)
        {
            return new WaitingShot { Clip = new SpriteClip { Frames = new[] { sprite } } };
        }

        [Test]
        public void ShippedSkills_KeepTheirKind()
        {
            var harmless = new[] { "force_wave", "enchanted_arrows", "arcane_string", "clear_mind", "robe_mastery", "two_handed_focus", "one_handed_focus", "ignite", "ice_spikes", "renewal", "mending_staff", "mana_transfer", "inner_peace", "war_blessing", "guard_blessing" };
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:SkillAsset", new[] { "Assets/_Pit/Content" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var skill = AssetDatabase.LoadAssetAtPath<SkillAsset>(path);
                // A skill with a magic damage part is a magic skill (Plan 06 M2 Task 4), the arcane archer's shots with both parts
                // too (Plan 07 M1), and so is one that raises the dead or heals by magic attack (Plan 06 M7), and those listed,
                // which deal nothing themselves: the mage's push (M8), its buff that launches the shots, the Cleric's healing over
                // time, its gift of mana and its blessings, and the passives of the mage, the arcane archer and the Cleric; every other shipped one is physical.
                bool isMagic = skill.MagicDamagePercent > 0 || skill.RevivePercent > 0 || skill.HealMagicPercent > 0 || harmless.Contains(skill.name);
                Assert.That(skill.Kind, Is.EqualTo(isMagic ? SkillKind.Magic : SkillKind.Physical), path);
                count++;
            }
            Assert.That(count, Is.GreaterThan(0));
        }

        /// <summary>The old key loads through FormerlySerializedAs, but a shipped asset is written with the field's own name.</summary>
        [Test]
        public void ShippedSkills_WrittenWithTheKindKey()
        {
            int count = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:SkillAsset", new[] { "Assets/_Pit/Content" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var lines = System.IO.File.ReadAllLines(path);
                Assert.That(lines, Has.Some.StartsWith("  Kind: "), path);
                Assert.That(lines, Has.None.StartsWith("  DamageKind: "), path);
                count++;
            }
            Assert.That(count, Is.GreaterThan(0));
        }

        /// <summary>The shipped skills are all written with the new key, so they cannot prove the rename keeps old data; this one is Magic (not the default) under the old key.</summary>
        [Test]
        public void SkillAsset_OldDamageKindKey_LoadsAsKind()
        {
            const string folder = "Assets/PitTempSkillKind";
            const string path = folder + "/old_key.asset";
            AssetDatabase.CreateFolder("Assets", "PitTempSkillKind");
            try
            {
                System.IO.File.WriteAllLines(path, new[]
                {
                    "%YAML 1.1",
                    "%TAG !u! tag:unity3d.com,2011:",
                    "--- !u!114 &11400000",
                    "MonoBehaviour:",
                    "  m_ObjectHideFlags: 0",
                    "  m_CorrespondingSourceObject: {fileID: 0}",
                    "  m_PrefabInstance: {fileID: 0}",
                    "  m_PrefabAsset: {fileID: 0}",
                    "  m_GameObject: {fileID: 0}",
                    "  m_Enabled: 1",
                    "  m_EditorHideFlags: 0",
                    "  m_Script: {fileID: 11500000, guid: 6d3da698e84db4c45a2b84daf4ffd28d, type: 3}",
                    "  m_Name: old_key",
                    "  m_EditorClassIdentifier: ",
                    "  DamageKind: 10",
                });
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);

                Assert.That(AssetDatabase.LoadAssetAtPath<SkillAsset>(path).Kind, Is.EqualTo(SkillKind.Magic));
            }
            finally
            {
                AssetDatabase.DeleteAsset(folder);
            }
        }

        [Test]
        public void ShippedUnits_CastSpeed100()
        {
            Assert.That(Load<ClassAsset>("warrior").BaseStats.CastSpeed, Is.EqualTo(100));
            Assert.That(Load<EnemyAsset>("rat").Stats.CastSpeed, Is.EqualTo(100));
            Assert.That(Load<EnemyAsset>("rat_king").Stats.CastSpeed, Is.EqualTo(100));
        }

        private T Load<T>(string name) where T : ScriptableObject
        {
            foreach (var guid in AssetDatabase.FindAssets(name + " t:" + typeof(T).Name, new[] { "Assets/_Pit/Content" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (System.IO.Path.GetFileNameWithoutExtension(path) == name)
                {
                    return AssetDatabase.LoadAssetAtPath<T>(path);
                }
            }

            Assert.Fail("No " + typeof(T).Name + " named " + name);
            return null!;
        }

        [Test]
        public void Convert_DamageOverTime()
        {
            var poison = Create<EffectAsset>("poison");
            (poison.DurationTicks, poison.HitAttackPercent, poison.HitMagicAttackPercent, poison.HitIntervalTicks) = (60, 50, 20, 30);

            var effect = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { poison }).Effects[0];

            Assert.That((effect.DurationTicks, effect.HitAttackPercent, effect.HitMagicAttackPercent, effect.HitIntervalTicks), Is.EqualTo((60, 50, 20, 30)));
        }

        [Test]
        public void Convert_HealingOverTime()
        {
            var renewal = Create<EffectAsset>("renewal_fx");
            renewal.HitsHeal = true;

            var effects = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { renewal, Create<EffectAsset>("poison") }).Effects;

            Assert.That(effects.Select(effect => (effect.Key, effect.HitsHeal)), Is.EquivalentTo(new[] { ("renewal_fx", true), ("poison", false) }));
        }

        [Test]
        public void Convert_StunAndControlImmunity()
        {
            var stunned = Create<EffectAsset>("stunned");
            var poison = Create<EffectAsset>("poison");
            stunned.IsStun = true;
            var king = Create<EnemyAsset>("rat_king");
            var rat = Create<EnemyAsset>("rat");
            king.IsControlImmune = true;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { stunned, poison, king, rat });

            Assert.That(content.Effects.Select(effect => effect.IsStun), Is.EqualTo(new[] { true, false }));
            Assert.That(content.Enemies.Select(enemy => enemy.IsControlImmune), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void Convert_IsDummy()
        {
            var dummy = Create<EnemyAsset>("training_dummy");
            var rat = Create<EnemyAsset>("rat");
            dummy.IsDummy = true;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { dummy, rat });

            Assert.That(content.Enemies.Select(enemy => enemy.IsDummy), Is.EqualTo(new[] { true, false }));
        }

        [Test]
        public void Convert_CreatureKind()
        {
            var rat = Create<EnemyAsset>("rat");
            var bandit = Create<EnemyAsset>("bandit");
            rat.Kind = CreatureKind.Beast;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { rat, bandit });

            Assert.That(content.Enemies.Select(enemy => enemy.Kind), Is.EqualTo(new[] { CreatureKind.Beast, CreatureKind.Humanoid }));
        }

        [Test]
        public void Convert_Temperament()
        {
            var rat = Create<EnemyAsset>("rat");
            var bandit = Create<EnemyAsset>("bandit");
            rat.Temperament = Temperament.Passive;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { rat, bandit });

            Assert.That(content.Enemies.Select(enemy => enemy.Temperament), Is.EqualTo(new[] { Temperament.Passive, Temperament.Aggressive }));
        }

        [Test]
        public void Convert_LeashRange()
        {
            var bandit = Create<EnemyAsset>("bandit");
            bandit.LeashRange = 12f;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { bandit });

            Assert.That(content.Enemies.Single().LeashRange, Is.EqualTo(12f));
        }

        [Test]
        public void Convert_ClanAndAssistRange()
        {
            var bandit = Create<EnemyAsset>("bandit");
            var rat = Create<EnemyAsset>("rat");
            bandit.Clan = "bandits";
            bandit.AssistRange = 5f;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { bandit, rat });

            Assert.That(content.Enemies.Select(enemy => (enemy.Clan, enemy.AssistRange)), Is.EqualTo(new[] { ("bandits", 5f), (string.Empty, 0f) }));
        }

        [Test]
        public void Convert_LootRolls()
        {
            var sword = Create<ItemAsset>("iron_sword");
            var helmet = Create<ItemAsset>("iron_helmet");
            var loot = Create<LootTableAsset>("bandit_loot");
            loot.Rolls.Add(new LootTableAsset.LootRoll { ChancePerMillion = 100, Items = { sword, helmet } });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { sword, helmet, loot });

            var roll = content.LootTables.Single().Rolls.Single();
            Assert.That(roll.ChancePerMillion, Is.EqualTo(100));
            Assert.That(roll.Items, Is.EqualTo(new[] { "iron_sword", "iron_helmet" }));
        }

        [Test]
        public void Convert_EffectReferenceBecomesKey()
        {
            var poison = Create<EffectAsset>("poison");
            var bite = Create<SkillAsset>("poison_bite");
            bite.Effect = poison;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { poison, bite });

            Assert.That(content.Skills[0].Effect, Is.EqualTo("poison"));
        }

        [Test]
        public void Convert_ItemTypeRankAndModifiers()
        {
            var cap = Create<ItemAsset>("cap");
            cap.Kind = ItemKind.Equipment;
            cap.Equipment = EquipmentType.Helmet;
            cap.Armor = ArmorType.Light;
            cap.Rank = 1;
            cap.FormerKeys.Add("old_cap");
            cap.Modifiers.Add(new StatModifierEntry { Stat = StatType.Defense, Flat = 1 });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { cap });

            var item = content.Items[0];
            Assert.That(item.Equipment, Is.EqualTo(EquipmentType.Helmet));
            Assert.That(item.Rank, Is.EqualTo(1));
            Assert.That(item.FormerKeys, Is.EqualTo(new[] { "old_cap" }));
            Assert.That(item.Modifiers[0].Stat, Is.EqualTo(StatType.Defense));
            Assert.That(item.Modifiers[0].Flat, Is.EqualTo(1));
        }

        [Test]
        public void Convert_EnhancementAndScroll()
        {
            var sword = Create<ItemAsset>("sword");
            sword.MaxEnhancementLevel = 10;
            sword.EnhancementModifiers.Add(new StatModifierEntry { Stat = StatType.Attack, Flat = 2 });
            var scroll = Create<ItemAsset>("scroll");
            scroll.Kind = ItemKind.Scroll;
            scroll.ScrollCategory = ScrollCategory.Armor;
            scroll.ScrollType = ScrollType.Stable;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { sword, scroll });

            Assert.That(content.Items[0].MaxEnhancementLevel, Is.EqualTo(10));
            Assert.That(content.Items[0].EnhancementModifiers[0].Flat, Is.EqualTo(2));
            Assert.That(content.Items[1].ScrollCategory, Is.EqualTo(ScrollCategory.Armor));
            Assert.That(content.Items[1].ScrollType, Is.EqualTo(ScrollType.Stable));
        }

        [Test]
        public void Convert_WeaponAndArmorTypes()
        {
            var axe = Create<ItemAsset>("axe");
            axe.Weapon = WeaponType.TwoHandedAxe;
            var cap = Create<ItemAsset>("cap");
            cap.Armor = ArmorType.Light;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { axe, cap });

            Assert.That((content.Items[0].Weapon, content.Items[0].Armor), Is.EqualTo((WeaponType.TwoHandedAxe, ArmorType.None)));
            Assert.That((content.Items[1].Weapon, content.Items[1].Armor), Is.EqualTo((WeaponType.None, ArmorType.Light)));
        }

        /// <summary>A class asset nobody filled in has neutral base stats, which the bake takes.</summary>
        [Test]
        public void Convert_BaseStatsAndWeaponSpeed()
        {
            var fresh = Create<ClassAsset>("fresh");
            var strong = Create<ClassAsset>("strong");
            strong.CharacterStats.Strength = 36;
            var axe = Create<ItemAsset>("axe");
            axe.AttackSpeed = 80;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { fresh, strong, axe });

            var expected = new TestContent().NeutralStats();
            Assert.That(content.Classes.Find(definition => definition.Key == "fresh").CharacterStats, Is.EqualTo(expected));
            expected.Strength = 36;
            Assert.That(content.Classes.Find(definition => definition.Key == "strong").CharacterStats, Is.EqualTo(expected));
            Assert.That(content.Items[0].AttackSpeed, Is.EqualTo(80));
        }

        [Test]
        public void Convert_SkillRequirements()
        {
            var cut = Create<SkillAsset>("cut");
            cut.Weapons = WeaponType.OneHandedSword | WeaponType.OneHandedAxe;
            var guard = Create<SkillAsset>("guard");
            guard.IsPassive = true;
            guard.Weapons = WeaponType.Shield;
            guard.Armors = ArmorType.Heavy;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { cut, guard });

            Assert.That((content.Skills[0].Weapons, content.Skills[0].Armors), Is.EqualTo((WeaponType.OneHandedSword | WeaponType.OneHandedAxe, ArmorType.None)));
            Assert.That((content.Skills[1].Weapons, content.Skills[1].Armors), Is.EqualTo((WeaponType.Shield, ArmorType.Heavy)));
        }

        [Test]
        public void Convert_ItemPriceAndShop()
        {
            var ring = Create<ItemAsset>("ring");
            ring.Price = 800;
            ring.IsSellable = false;
            var store = Create<ShopAsset>("store");
            store.Items.Add(ring);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { ring, store });

            Assert.That(content.Items[0].Price, Is.EqualTo(800));
            Assert.That(content.Items[0].IsSellable, Is.False);
            Assert.That(content.Shops[0].Key, Is.EqualTo("store"));
            Assert.That(content.Shops[0].Items, Is.EqualTo(new[] { "ring" }));
        }

        /// <summary>A set asset becomes a set definition: its key, its items' keys in order and its steps with their modifiers.</summary>
        [Test]
        public void Convert_SetItemsAndSteps()
        {
            var hood = Create<ItemAsset>("hood");
            var robe = Create<ItemAsset>("robe");
            var set = Create<SetAsset>("robe_set");
            set.Items.Add(hood);
            set.Items.Add(robe);
            set.Steps.Add(new SetStepEntry { Pieces = 2, Modifiers = { new StatModifierEntry { Stat = StatType.MagicDefense, Flat = 1, Percent = 5 } } });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { hood, robe, set });

            Assert.That(content.Sets.Count, Is.EqualTo(1));
            Assert.That(content.Sets[0].Key, Is.EqualTo("robe_set"));
            Assert.That(content.Sets[0].Items, Is.EqualTo(new[] { "hood", "robe" }));
            Assert.That(content.Sets[0].Steps.Count, Is.EqualTo(1));
            Assert.That(content.Sets[0].Steps[0].Pieces, Is.EqualTo(2));
            var modifier = content.Sets[0].Steps[0].Modifiers[0];
            Assert.That((modifier.Stat, modifier.Flat, modifier.Percent), Is.EqualTo((StatType.MagicDefense, 1, 5)));
        }

        [Test]
        public void Convert_ConsumableUseSkillAndHealAmounts()
        {
            var drink = Create<SkillAsset>("drink_heal");
            drink.HealPercent = 40;
            drink.HealAmount = 15;
            drink.HealMagicPercent = 120;
            drink.ManaPercent = 35;
            drink.ManaAmount = 25;
            var potion = Create<ItemAsset>("heal_potion");
            potion.Kind = ItemKind.Consumable;
            potion.UseSkill = drink;
            potion.UseTrigger = ConsumableTrigger.LowHealth;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { drink, potion });

            Assert.That(content.Skills[0].HealPercent, Is.EqualTo(40));
            Assert.That(content.Skills[0].HealAmount, Is.EqualTo(15));
            Assert.That(content.Skills[0].HealMagicPercent, Is.EqualTo(120));
            Assert.That((content.Skills[0].ManaPercent, content.Skills[0].ManaAmount), Is.EqualTo((35, 25)));
            Assert.That(content.Items[0].UseSkill, Is.EqualTo("drink_heal"));
            Assert.That(content.Items[0].UseTrigger, Is.EqualTo(ConsumableTrigger.LowHealth));
        }

        [Test]
        public void Convert_SkipsItsKnowersAndLeastInNeed()
        {
            var transfer = Create<SkillAsset>("mana_transfer");
            transfer.SkipsItsKnowers = true;
            var groupHeal = Create<SkillAsset>("group_heal");
            groupHeal.LeastInNeed = 2;

            var skills = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { transfer, groupHeal }).Skills;

            Assert.That(skills.Select(skill => (skill.Key, skill.SkipsItsKnowers, skill.LeastInNeed)), Is.EquivalentTo(new[] { ("mana_transfer", true, 1), ("group_heal", false, 2) }));
        }

        [Test]
        public void Convert_ItemBasicAttack_Key()
        {
            var shot = Create<SkillAsset>("bow_shot");
            var bow = Create<ItemAsset>("short_bow");
            bow.BasicAttack = shot;
            var sword = Create<ItemAsset>("sword");

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { shot, bow, sword });

            Assert.That(content.Items.Select(item => item.BasicAttackSkill), Is.EqualTo(new[] { "bow_shot", null }));
        }

        [Test]
        public void Convert_RecipeReferencesBecomeKeys()
        {
            var leather = Create<ItemAsset>("leather");
            var treated = Create<ItemAsset>("treated_leather");
            var recipe = Create<RecipeAsset>("treat_leather");
            recipe.Ingredients.Add(new RecipeIngredientEntry { Item = leather, Count = 5 });
            recipe.Result = treated;
            recipe.ResultCount = 2;
            recipe.IsKnownFromStart = true;
            var old = Create<RecipeAsset>("old_way");
            old.IsKnownToOldSaves = true;
            var page = Create<ItemAsset>("recipe_old_way");
            page.Kind = ItemKind.Recipe;
            page.TaughtRecipe = old;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { leather, treated, recipe, old, page });

            Assert.That(content.Recipes[0].Key, Is.EqualTo("treat_leather"));
            Assert.That(content.Recipes[0].Result, Is.EqualTo("treated_leather"));
            Assert.That(content.Recipes[0].ResultCount, Is.EqualTo(2));
            Assert.That(content.Recipes[0].Ingredients[0].Item, Is.EqualTo("leather"));
            Assert.That(content.Recipes[0].Ingredients[0].Count, Is.EqualTo(5));
            Assert.That(content.Recipes.Select(made => (made.IsKnownFromStart, made.IsKnownToOldSaves)), Is.EqualTo(new[] { (true, false), (false, true) }));
            Assert.That(content.Items.Select(item => item.TaughtRecipe), Is.EqualTo(new[] { null, null, "old_way" }));
        }

        [Test]
        public void Convert_LearnablePassiveAndRarity()
        {
            var slash = Create<SkillAsset>("slash");
            var toughness = Create<SkillAsset>("toughness");
            toughness.IsPassive = true;
            toughness.PassiveModifiers.Add(new StatModifierEntry { Stat = StatType.MaxHp, Percent = 10 });
            toughness.InventorySlotBonus = 5;
            toughness.PairedWeapons = WeaponType.OneHandedSword | WeaponType.OneHandedAxe;
            toughness.ShieldBeside = WeaponType.Spear;
            (toughness.NeedsPair, toughness.ParryChancePermille, toughness.CounterChancePermille) = (true, 150, 500);
            var book = Create<ItemAsset>("toughness_book");
            book.Kind = ItemKind.SkillBook;
            book.Rarity = ItemRarity.Epic;
            var warrior = Create<ClassAsset>("warrior");
            warrior.BasicAttack = slash;
            warrior.Learnable.Add(new LearnableSkillEntry { Skill = toughness, Level = 4, GoldCost = 300, Book = book });
            warrior.Learnable.Add(new LearnableSkillEntry { Skill = slash });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { slash, toughness, book, warrior });

            var learnable = content.Classes[0].Learnable;
            Assert.That(learnable[0].Skill, Is.EqualTo("toughness"));
            Assert.That(learnable[0].Level, Is.EqualTo(4));
            Assert.That(learnable[0].GoldCost, Is.EqualTo(300));
            Assert.That(learnable[0].Book, Is.EqualTo("toughness_book"));
            Assert.That(learnable[1].Book, Is.Null);
            var passive = content.Skills.Find(skill => skill.Key == "toughness");
            Assert.That(passive.IsPassive, Is.True);
            Assert.That(passive.PassiveModifiers[0].Stat, Is.EqualTo(StatType.MaxHp));
            Assert.That(passive.PassiveModifiers[0].Percent, Is.EqualTo(10));
            Assert.That(passive.InventorySlotBonus, Is.EqualTo(5));
            Assert.That(passive.PairedWeapons, Is.EqualTo(WeaponType.OneHandedSword | WeaponType.OneHandedAxe));
            Assert.That(passive.ShieldBeside, Is.EqualTo(WeaponType.Spear));
            Assert.That((passive.NeedsPair, passive.ParryChancePermille, passive.CounterChancePermille), Is.EqualTo((true, 150, 500)));
            Assert.That(content.Items[0].Rarity, Is.EqualTo(ItemRarity.Epic));
        }

        /// <summary>A skill's raises (Plan 06 M3 Task 2) convert in order, with their needs, values and book key.</summary>
        [Test]
        public void Convert_SkillRaises()
        {
            var book = Create<ItemAsset>("whirlwind_book");
            book.Kind = ItemKind.SkillBook;
            var whirlwind = Create<SkillAsset>("whirlwind");
            whirlwind.ManaCost = 8;
            whirlwind.RevivePercent = 5;
            (whirlwind.Range, whirlwind.MinRange) = (3f, 1.5f);
            whirlwind.Raises.Add(new SkillLevelEntry { Level = 7, GoldCost = 400, Range = 4f, CooldownTicks = 90, ManaCost = 9, DamagePercent = 175, MagicDamagePercent = 5, HealPercent = 1, HealAmount = 2, HealMagicPercent = 7, ManaPercent = 3, ManaAmount = 4, RevivePercent = 6, EffectPowerPercent = 120 });
            whirlwind.Raises.Add(new SkillLevelEntry { Level = 9, Book = book, PassiveModifiers = { new StatModifierEntry { Stat = StatType.MaxHp, Percent = 15 } } });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { book, whirlwind });

            var raises = content.Skills[0].Raises;
            Assert.That(raises.Count, Is.EqualTo(2));
            Assert.That((raises[0].Level, raises[0].GoldCost, raises[0].Book, raises[0].CooldownTicks), Is.EqualTo((7, 400, (string?)null, 90)));
            Assert.That((raises[0].DamagePercent, raises[0].MagicDamagePercent, raises[0].HealPercent, raises[0].HealAmount, raises[0].HealMagicPercent, raises[0].EffectPowerPercent), Is.EqualTo((175, 5, 1, 2, 7, 120)));
            Assert.That((raises[1].Level, raises[1].Book, raises[1].EffectPowerPercent), Is.EqualTo((9, "whirlwind_book", 100)));
            Assert.That((content.Skills[0].ManaCost, raises[0].ManaCost, raises[1].ManaCost), Is.EqualTo((8, 9, 0)));
            Assert.That((content.Skills[0].Range, content.Skills[0].MinRange, raises[0].Range, raises[1].Range), Is.EqualTo((3f, 1.5f, 4f, 0f)));
            Assert.That((raises[0].ManaPercent, raises[0].ManaAmount, raises[1].ManaPercent, raises[1].ManaAmount), Is.EqualTo((3, 4, 0, 0)));
            Assert.That((content.Skills[0].RevivePercent, raises[0].RevivePercent, raises[1].RevivePercent), Is.EqualTo((5, 6, 0)));
            Assert.That((raises[1].PassiveModifiers.Count, raises[1].PassiveModifiers[0].Stat, raises[1].PassiveModifiers[0].Percent), Is.EqualTo((1, StatType.MaxHp, 15)));
        }

        /// <summary>A toggle's fields (Plan 06 M4): the flag, its group, each level's drain and its effect's endless duration.</summary>
        [Test]
        public void Convert_Toggle()
        {
            var effect = Create<EffectAsset>("guard_stance_fx");
            effect.DurationTicks = 0;
            var guard = Create<SkillAsset>("guard_stance");
            guard.IsToggle = true;
            guard.ToggleGroup = "stance";
            guard.ManaDrain = 50;
            guard.Raises.Add(new SkillLevelEntry { Level = 6, ManaDrain = 60 });

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { effect, guard });

            var skill = content.Skills[0];
            Assert.That((skill.IsToggle, skill.ToggleGroup, skill.ManaDrain, skill.FirstLevel.ManaDrain, skill.Raises[0].ManaDrain), Is.EqualTo((true, "stance", 50, 50, 60)));
            Assert.That(content.Effects[0].DurationTicks, Is.Zero);
        }

        [Test]
        public void Convert_QuestReferencesBecomeKeys()
        {
            var rat = Create<EnemyAsset>("rat");
            var field = Create<LocationAsset>("field");
            field.Map = _maps.Create(new int2(20, 20));
            var tail = Create<ItemAsset>("rat_tail");
            var first = Create<QuestAsset>("first");
            var quest = Create<QuestAsset>("rat_quest");
            quest.Objectives.Add(new QuestObjectiveEntry { Kind = QuestObjectiveKind.Kill, Enemy = rat, Location = field, Count = 3 });
            quest.Objectives.Add(new QuestObjectiveEntry { Kind = QuestObjectiveKind.BringItems, Item = tail, Count = 2 });
            quest.Requires = first;
            quest.RequiredLevel = 6;
            quest.RewardGold = 30;
            quest.RewardActiveCharacterSlots = 1;
            quest.RewardFreeHires = 2;
            quest.RewardItems.Add(new QuestRewardEntry { Item = tail, Count = 2 });
            quest.Giver = Create<NpcAsset>("guard");
            quest.DoneLines.Add("Good.");
            quest.Objectives.Add(new QuestObjectiveEntry { Kind = QuestObjectiveKind.TalkTo, Npc = quest.Giver, Count = 1 });
            quest.IsTraining = true;
            quest.OpensLocations.Add(field);
            quest.IsRetired = true;

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { rat, field, tail, first, quest });

            var definition = content.Quests.Find(candidate => candidate.Key == "rat_quest");
            Assert.That((definition.Requires, definition.RequiredLevel, definition.Giver), Is.EqualTo(("first", 6, "guard")));
            Assert.That(definition.Objectives[0].Kind, Is.EqualTo(QuestObjectiveKind.Kill));
            Assert.That(definition.Objectives[0].Enemy, Is.EqualTo("rat"));
            Assert.That(definition.Objectives[0].Location, Is.EqualTo("field"));
            Assert.That(definition.Objectives[0].Item, Is.Null);
            Assert.That(definition.Objectives[0].Count, Is.EqualTo(3));
            Assert.That(definition.Objectives[1].Item, Is.EqualTo("rat_tail"));
            Assert.That(definition.Objectives[1].Enemy, Is.Null);
            Assert.That(definition.RewardGold, Is.EqualTo(30));
            Assert.That((definition.RewardActiveCharacterSlots, definition.RewardFreeHires), Is.EqualTo((1, 2)));
            Assert.That(definition.RewardItems[0].Item, Is.EqualTo("rat_tail"));
            Assert.That(definition.RewardItems[0].Count, Is.EqualTo(2));
            Assert.That((definition.Objectives[1].Npc, definition.Objectives[2].Npc), Is.EqualTo(((string?)null, "guard")));
            Assert.That((definition.IsTraining, definition.IsRetired), Is.EqualTo((true, true)));
            Assert.That(definition.OpensLocations, Is.EqualTo(new[] { "field" }));
            var plain = content.Quests.Find(candidate => candidate.Key == "first");
            Assert.That(plain.IsTraining || plain.IsRetired || plain.OpensLocations.Count > 0, Is.False);
            Assert.That((plain.Requires, plain.RequiredLevel, plain.Giver), Is.EqualTo(((string?)null, 0, (string?)null)));
        }

        /// <summary>Only an NPC says a quest's lines, it always has something to say at the claim, and no line is blank.</summary>
        [Test]
        public void Convert_QuestLines()
        {
            var guard = Create<NpcAsset>("guard");
            var quest = Create<QuestAsset>("rat_quest");
            quest.Objectives.Add(new QuestObjectiveEntry { Kind = QuestObjectiveKind.ReachLevel, Count = 1 });
            AssertAccepted("the board's quest has none");
            quest.OfferLines.Add("Rats.");
            AssertRefused("a line without a giver");
            quest.Giver = guard;
            AssertRefused("a giver without a word at the claim");
            quest.DoneLines.Add("Good.");
            AssertAccepted("a whole quest");
            quest.OfferLines.Clear();
            AssertAccepted("nothing to offer: the quest starts elsewhere");
            foreach (var lines in new[] { quest.OfferLines, quest.MetLines, quest.DoneLines })
            {
                lines.Add(" ");
                AssertRefused("a blank line");
                lines.RemoveAt(lines.Count - 1);
            }

            void AssertAccepted(string why)
            {
                Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { quest }), Throws.Nothing, why);
            }

            void AssertRefused(string why)
            {
                Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { quest }), Throws.ArgumentException.With.Message.Contains("'rat_quest'"), why);
            }
        }

        [Test]
        public void Convert_MissingReference_ReportedByBuilder()
        {
            var warrior = Create<ClassAsset>("warrior");
            (warrior.BaseStats.MaxHp, warrior.BaseStats.Defense, warrior.BaseStats.MagicDefense) = (100, 100, 100);

            var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { warrior });

            Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("warrior"));
        }

        [Test]
        public void Convert_ThenBuild_Succeeds()
        {
            var content = new ContentAssetConverter(new MapReader()).Convert(CreateFieldContent());

            var blob = new ContentBlobBuilder().Build(content);
            try
            {
                ref var rat = ref blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))];
                Assert.That(rat.XpReward, Is.EqualTo(20));
                Assert.That(rat.LootTableId, Is.EqualTo(new ContentId("rat_loot")));
                ref var field = ref blob.Value.Locations[blob.Value.LocationOrder[0]];
                Assert.That(field.Id, Is.EqualTo(new ContentId("field")));
                Assert.That(field.SpawnZones[0].EnemyId, Is.EqualTo(new ContentId("rat")));
                Assert.That(field.Walkable[3 * field.Size.x + 2], Is.False, "blocked cell (2, 3)");
                ref var buff = ref blob.Value.Effects[blob.Value.FindEffect(new ContentId("battle_cry_fx"))];
                Assert.That(buff.Modifiers[0].Percent, Is.EqualTo(20));
            }
            finally
            {
                blob.Dispose();
            }
        }

        [Test]
        public void Convert_ZoneEntry_GetsItsPaintedCells()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            var rat = field.SpawnZones[0].Enemy;
            var wolves = _maps.CreateZoneTile("zone_02_tile");
            _maps.PaintZone(field.Map!, wolves, new int2(15, 16), new int2(14, 16), new int2(2, 3), new int2(4, 7));
            field.SpawnZones.Add(new LocationAsset.SpawnZone { Tile = wolves, Enemy = rat, Count = 3, RespawnTicks = 50 });

            var zones = new ContentAssetConverter(new MapReader()).Convert(assets).Locations.Find(location => location.Key == "field").SpawnZones;

            Assert.That(zones.Count, Is.EqualTo(2), "one zone per entry, in entry order");
            Assert.That(zones[0].Cells, Is.EqualTo(new[] { new int2(10, 10) }));
            Assert.That((zones[0].Enemy, zones[0].Count, zones[0].RespawnTicks), Is.EqualTo(("rat", 1, 100)));
            Assert.That(zones[1].Cells, Is.EqualTo(new[] { new int2(4, 7), new int2(14, 16), new int2(15, 16) }), "its walkable painted cells; (2, 3) is under a wall");
            Assert.That((zones[1].Enemy, zones[1].Count, zones[1].RespawnTicks), Is.EqualTo(("rat", 3, 50)));
        }

        [Test]
        public void Convert_DeepWater_ReachesTheBlob()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            _maps.Paint(field.Map!.Ground, new int2(4, 3), _maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep));

            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));

            ref var location = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("field"))];
            int water = (3 * location.Size.x) + 4;
            int wall = (3 * location.Size.x) + 2;
            Assert.That((location.Walkable[water], location.IsLow[water]), Is.EqualTo((false, true)));
            Assert.That((location.Walkable[wall], location.IsLow[wall]), Is.EqualTo((false, false)));
        }

        [Test]
        public void Convert_TwoEntriesSameTile_Throws()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            var first = field.SpawnZones[0];
            field.SpawnZones.Add(new LocationAsset.SpawnZone { Tile = first.Tile, Enemy = first.Enemy, Count = 2, RespawnTicks = 50 });

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(assets), Throws.ArgumentException
                .With.Message.Contains("'field'").And.Message.Contains(first.Tile!.name));
        }

        [Test]
        public void Convert_EntryWithoutTile_Throws()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            field.SpawnZones.Add(new LocationAsset.SpawnZone { Enemy = field.SpawnZones[0].Enemy });

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(assets), Throws.ArgumentException
                .With.Message.Contains("'field'").And.Message.Contains("zone 1"));
        }

        [Test]
        public void Convert_EntryWithoutEnemy_Throws()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            field.SpawnZones[0].Enemy = null;

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(assets), Throws.ArgumentException
                .With.Message.Contains("'field'").And.Message.Contains("zone_01_tile"));
        }

        [Test]
        public void LocationAsset_ZoneEntryDefaults()
        {
            var entry = new LocationAsset.SpawnZone();

            Assert.That((entry.Tile, entry.Enemy, entry.Count, entry.RespawnTicks), Is.EqualTo(((MapTile?)null, (EnemyAsset?)null, 1, 100)));
        }

        [Test]
        public void Convert_LocationKey()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            Assert.That(new ContentAssetConverter(new MapReader()).Convert(assets).Locations.Single().KeyItem, Is.Empty, "an ordinary location");

            field.KeyItem = Create<ItemAsset>("lure");

            Assert.That(new ContentAssetConverter(new MapReader()).Convert(assets).Locations.Single().KeyItem, Is.EqualTo("lure"));
        }

        [Test]
        public void Convert_Passages()
        {
            var assets = CreateFieldContent();
            var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
            var cellar = Create<LocationAsset>("cellar");
            field.Passages.Add(new LocationAsset.PassagePlace { Position = new float2(4.5f, 5f), AreaMin = new float2(3f, 5f), AreaSize = new float2(1.5f, 2f), Target = cellar, IsFoundByWalking = true });
            field.Passages.Add(new LocationAsset.PassagePlace { Position = new float2(6f, 5.5f) });

            var passages = new ContentAssetConverter(new MapReader()).Convert(assets).Locations.Single().Passages;

            Assert.That(passages.Select(passage => (passage.Position, passage.Area.Min, passage.Area.Size, passage.Target, passage.IsFoundByWalking)), Is.EqualTo(new[] { (new float2(4.5f, 5f), new float2(3f, 5f), new float2(1.5f, 2f), "cellar", true), (new float2(6f, 5.5f), default, new float2(1f, 1f), "", false) }));
        }

        [Test]
        public void Convert_Npcs()
        {
            var sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 1f, 1f), Vector2.zero);
            try
            {
                var assets = CreateFieldContent();
                var field = (LocationAsset)System.Array.Find(assets, asset => asset.name == "field");
                var guard = Create<NpcAsset>("guard");
                guard.DisplayName = "Guard";
                guard.Look = new BodyLook { Idle = new SpriteClip { Frames = new[] { sprite }, FramesPerSecond = 1f }, ShadowWidth = 0.5f };
                field.Npcs.Add(new LocationAsset.NpcPlace { Npc = guard, Cell = new int2(4, 5), Faces = new float2(0f, -1f) });
                field.Npcs.Add(new LocationAsset.NpcPlace { Npc = guard, Cell = new int2(6, 5) });

                var npcs = new ContentAssetConverter(new MapReader()).Convert(assets).Locations.Single().Npcs;

                Assert.That(npcs.Select(npc => (npc.Key, npc.Cell, npc.Faces)), Is.EqualTo(new[] { ("guard", new int2(4, 5), new float2(0f, -1f)), ("guard", new int2(6, 5), new float2(-1f, 0f)) }));

                // What it can't be drawn or named without.
                AssertRefused("'guard'", () => guard.DisplayName = "", () => guard.DisplayName = "Guard");
                AssertRefused("'guard'", () => guard.Look.ShadowWidth = 0f, () => guard.Look.ShadowWidth = 0.5f);
                AssertRefused("'guard'", () => guard.Look.Idle.FramesPerSecond = 0f, () => guard.Look.Idle.FramesPerSecond = 1f);
                AssertRefused("'guard'", () => guard.AlwaysRemarks = true, () => guard.AlwaysRemarks = false);
                AssertRefused("'guard'", () => guard.Remarks.Add(" "), () => guard.Remarks.Clear());
                // What it bars is where a passage of its location leads.
                var cellar = Create<LocationAsset>("cellar");
                AssertRefused("'cellar'", () => guard.Bars = cellar, () => guard.Bars = null);
                guard.Bars = cellar;
                field.Passages.Add(new LocationAsset.PassagePlace { Position = new float2(6f, 5.5f), Target = cellar });
                Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(assets), Throws.Nothing);
                AssertRefused("NPC 1", () => field.Npcs[1].Npc = null, () => field.Npcs[1].Npc = guard);

                void AssertRefused(string named, System.Action spoil, System.Action mend)
                {
                    spoil();
                    Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(assets), Throws.ArgumentException.With.Message.Contains("'field'").And.Message.Contains(named));
                    mend();
                }
            }
            finally
            {
                Object.DestroyImmediate(sprite);
            }
        }

        /// <summary>The new game's screen shows a starter class with two lines; a class only the tavern hires needs none.</summary>
        [Test]
        public void StarterClass_WithoutItsTwoLines_Throws([Values(0, 1, 2, 3)] int lines, [Values] bool isBlank)
        {
            var archer = Create<ClassAsset>("archer");
            for (int i = 0; i < lines; i++)
            {
                archer.Lines.Add(isBlank && i == lines - 1 ? " " : "Shoots.");
            }

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { archer }), Throws.Nothing, "no starter");
            archer.IsStarter = true;
            if (lines == 2 && !isBlank)
            {
                Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { archer }), Throws.Nothing);
            }
            else
            {
                Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { archer }), Throws.ArgumentException.With.Message.Contains("'archer'").And.Message.Contains("Lines"));
            }
        }

        [Test]
        public void Location_WithoutMap_Throws()
        {
            var field = Create<LocationAsset>("field");

            Assert.That(() => new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { field }), Throws.ArgumentException.With.Message.Contains("'field'"));
        }

        [Test]
        public void Build_EntryOnBlockedCell_Throws()
        {
            var walled = Create<LocationAsset>("walled");
            walled.Map = _maps.Create(new int2(6, 6), new int2(1, 1));
            walled.EntryPosition = new float2(1.5f, 1.5f);
            var outside = Create<LocationAsset>("outside");
            outside.Map = _maps.Create(new int2(6, 6));
            outside.EntryPosition = new float2(6.5f, 1.5f);

            foreach (var location in new[] { walled, outside })
            {
                var content = new ContentAssetConverter(new MapReader()).Convert(new ScriptableObject[] { location });

                Assert.That(() => new ContentBlobBuilder().Build(content), Throws.TypeOf<System.ArgumentOutOfRangeException>().With.Message.Contains($"'{location.name}'"), location.name);
            }
        }

        [Test]
        public void ShippedZonesAndEntries_OnWalkableCells()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;

            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));

            Assert.That(blob.Value.Locations.Length, Is.EqualTo(7));
            for (int l = 0; l < blob.Value.Locations.Length; l++)
            {
                ref var location = ref blob.Value.Locations[l];
                var key = location.Key.ToString();
                Assert.That(IsWalkable(ref location, location.EntryPosition), Is.True, key + " entry");
                for (int z = 0; z < location.SpawnZones.Length; z++)
                {
                    ref var cells = ref location.SpawnZones[z].Cells;
                    for (int c = 0; c < cells.Length; c++)
                    {
                        Assert.That(IsWalkable(ref location, (float2)cells[c] + 0.5f), Is.True, $"{key} zone {z} cell {cells[c]}");
                    }
                }
            }
        }

        private bool IsWalkable(ref LocationBlob location, float2 position)
        {
            var cell = (int2)math.floor(position);
            bool isInside = cell.x >= 0 && cell.y >= 0 && cell.x < location.Size.x && cell.y < location.Size.y;
            return isInside && location.Walkable[cell.y * location.Size.x + cell.x];
        }

        [Test]
        public void ShippedContentAssets_Build()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;

            var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            try
            {
                Assert.That(blob.Value.Locations.Length, Is.EqualTo(7));
                Assert.That(blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))].XpReward, Is.EqualTo(20));
                Assert.That(blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].BaseStats.MaxHp, Is.EqualTo(100));
                Assert.That(blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].IsStarter, Is.True, "the first hire needs a starter class");
                Assert.That(blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))].BaseStats.BasicCritChance, Is.EqualTo(50), "assets saved before the crit stats take the defaults");
                Assert.That(blob.Value.Enemies[blob.Value.FindEnemy(new ContentId("rat"))].Stats.BasicCritPower, Is.EqualTo(200));
                ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("rusty_sword"))];
                Assert.That(sword.Equipment, Is.EqualTo(EquipmentType.OneHandedWeapon));
                Assert.That(sword.Modifiers[0].Flat, Is.EqualTo(15));
                Assert.That(sword.Price, Is.EqualTo(500));
                Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("rat_tail"))].Price, Is.EqualTo(6));
            }
            finally
            {
                blob.Dispose();
            }
        }

        [Test]
        public void ShippedSubscene_ListsAllContentWithItemsEconomyAndQuests()
        {
            using var subscene = new SimulationSubscene();
            var defaultsObject = new GameObject("defaults");
            try
            {
                var catalog = subscene.Catalog.Assets;
                var config = subscene.Find<SimConfigAuthoring>();
                Assert.That(config.Crystal, Is.Not.Null);
                Assert.That(config.Crystal!.name, Is.EqualTo("crystal"));
                Assert.That(config.EnhanceSuccessChancePermille, Is.EqualTo(defaultsObject.AddComponent<SimConfigAuthoring>().EnhanceSuccessChancePermille), "the default table is shipped");
                Assert.That(config.RejoinDelayTicks, Is.EqualTo(0), "fallen characters may rejoin at once until the balance report tunes it");
                Assert.That(config.RiseTicks, Is.EqualTo(10), "a raised one takes a second to get up");
                foreach (var guid in AssetDatabase.FindAssets("t:ScriptableObject", new[] { "Assets/_Pit/Content" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var asset = AssetDatabase.LoadAssetAtPath<ScriptableObject>(path);
                    // Villagers, map edges and the waters' looks are presentation only (never baked): their locations name the first two, and the NPCs,
                    // the looks' tiles name them, not the catalog. The credits are the main menu's.
                    if (asset is not ContentCatalog and not VillagerAsset and not NpcAsset and not MapEdgeAsset and not WaterLook and not CreditsAsset)
                    {
                        Assert.That(catalog, Does.Contain(asset), path + " is in the catalog");
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(defaultsObject);
            }
        }

        [Test]
        public void ShippedSubscene_ContentPassesTheShippedEconomy()
        {
            using var subscene = new SimulationSubscene();
            var catalog = subscene.Catalog.Assets;
            var economy = subscene.Find<SimConfigAuthoring>().CreateEconomyRules();

            // Throws if the crystal item is missing or mispriced, or a recipe makes more crystals than it takes.
            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(catalog), economy);

            ref var recipe = ref blob.Value.Recipes[blob.Value.FindRecipe(new ContentId("long_sword"))];
            int crystals = 0;
            for (int i = 0; i < recipe.Ingredients.Length; i++)
            {
                crystals += recipe.Ingredients[i].ItemId == economy.CrystalItemId ? recipe.Ingredients[i].Count : 0;
            }

            Assert.That(crystals, Is.EqualTo(200), "as many as the long sword dismantles into");
        }

        [Test]
        public void ShippedSubscene_EnemiesReachNoFartherThanTheShippedMinSearchRadius()
        {
            using var subscene = new SimulationSubscene();
            var rules = subscene.Find<SimConfigAuthoring>().CreateDecisionRules();

            // Throws if an enemy's basic attack or enemy-targeted skill reaches beyond MinSearchRadius.
            Assert.DoesNotThrow(() => new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(subscene.Catalog.Assets), default, rules).Dispose());
        }

        [Test]
        public void ShippedContentAssets_HaveItemsEconomyAndQuests()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;

            var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            var configObject = new GameObject("config");
            try
            {
                ref var content = ref blob.Value;
                Assert.That(content.FindItem(new ContentId("crystal")), Is.GreaterThanOrEqualTo(0));
                Assert.That(content.FindShop(new ContentId("general_store")), Is.GreaterThanOrEqualTo(0));
                Assert.That(content.Items[content.FindItem(new ContentId("weapon_scroll"))].Price, Is.EqualTo(3000), "Yura, 2026-12-06: normal scrolls cost 10x");
                Assert.That(content.Items[content.FindItem(new ContentId("armor_scroll"))].Price, Is.EqualTo(2500), "Yura, 2026-12-06: normal scrolls cost 10x");
                Assert.That(content.Items[content.FindItem(new ContentId("stable_weapon_scroll"))].Price, Is.EqualTo(30000), "Yura, 2026-12-07: stable scrolls cost 10x too");
                Assert.That(content.FindRecipe(new ContentId("long_sword")), Is.GreaterThanOrEqualTo(0));
                Assert.That(content.Quests[content.FindQuest(new ContentId("king_slayer"))].RequiredQuestId, Is.EqualTo(new ContentId("rat_hunt")));
                Assert.That(content.Skills[content.FindSkill(new ContentId("drink_bandage"))].AtLevel(1).HealAmount, Is.EqualTo(PointReads.Hundredths(30)));
                Assert.That(content.Classes[content.FindClass(new ContentId("warrior"))].Learnable.Length, Is.EqualTo(14), "pack_mule, toughness, whirlwind, second_wind, dual_wield, berserker_stance, guard_stance, blade_storm, cleave, battle_cry, second_spin, charge, rend, parry");
                int chanceTableLength = configObject.AddComponent<SimConfigAuthoring>().EnhanceSuccessChancePermille.Length;
                for (int i = 0; i < content.Items.Length; i++)
                {
                    Assert.That(content.Items[i].MaxEnhancementLevel, Is.LessThanOrEqualTo(chanceTableLength), "every level needs a chance");
                }
            }
            finally
            {
                Object.DestroyImmediate(configObject);
                blob.Dispose();
            }
        }

        /// <summary>Yura, 2026-12-08: a new character starts in its class's starting gear; the warrior in leather_armor (Yura, 2026-12-20).</summary>
        [Test]
        public void EveryShippedClass_StartingGearFitsMainSlots()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var fit = default(EquipmentFit);
            var layout = default(EquipmentLayout);

            // The builder rejects gear outside the main slots and two items for one slot.
            using var blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            int classes = 0;
            foreach (var asset in assets)
            {
                if (asset is not ClassAsset characterClass)
                {
                    continue;
                }

                classes++;
                foreach (var item in characterClass.StartingGear)
                {
                    Assert.That(item, Is.Not.Null, $"{characterClass.name}: no empty starting gear entry");
                    Assert.That(item.Kind == ItemKind.Equipment && fit.IsMain(item.Equipment), Is.True, $"{characterClass.name}: {item.name} is main-slot equipment");
                    Assert.That(item.Rank, Is.Zero, $"{characterClass.name}: {item.name} is of the starting rank");
                }
            }

            Assert.That(classes, Is.GreaterThan(0));
            ref var warrior = ref blob.Value.Classes[blob.Value.FindClass(new ContentId("warrior"))];
            Assert.That(warrior.StartingGear.Length, Is.EqualTo(2));
            Assert.That((warrior.StartingGear[0].ItemId, warrior.StartingGear[0].Slot), Is.EqualTo((new ContentId("rusty_sword"), layout.SlotOf(EquipmentSlotKind.MainHand))));
            Assert.That((warrior.StartingGear[1].ItemId, warrior.StartingGear[1].Slot), Is.EqualTo((new ContentId("leather_armor"), layout.SlotOf(EquipmentSlotKind.Armor))));
        }

        /// <summary>
        /// The shop sells every starting-rank item (economy): every rank-0 main-slot item ships in general_store. Jewelry has
        /// no rank, so it is not covered by the rule; copper_ring is checked by name (sold as a [builder] addition).
        /// </summary>
        [Test]
        public void GeneralStore_SellsEveryStartingRankItem()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var store = (ShopAsset)assets.Find(asset => asset is ShopAsset && asset.name == "general_store");
            var fit = default(EquipmentFit);
            int count = 0;
            foreach (var asset in assets)
            {
                if (asset is ItemAsset { Kind: ItemKind.Equipment, Rank: 0 } item && fit.IsMain(item.Equipment))
                {
                    Assert.That(store.Items, Does.Contain(item), $"general_store sells {item.name}");
                    count++;
                }
            }

            Assert.That(count, Is.GreaterThan(0));
            Assert.That(store.Items.Exists(item => item != null && item.name == "copper_ring"), Is.True, "the jewelry copper_ring, sold by name");
        }

        /// <summary>Yura, 2026-12-08: the copper ring is sellable like the other shop items.</summary>
        [Test]
        public void CopperRing_IsSellable()
        {
            var assets = new ShippedContent().LoadCatalog().Assets;
            var ring = (ItemAsset)assets.Find(asset => asset is ItemAsset && asset.name == "copper_ring");

            Assert.That(ring, Is.Not.Null);
            Assert.That(ring.IsSellable, Is.True);
        }

        /// <summary>A small slice of the test content as assets: a warrior, a rat with its loot, and the field.</summary>
        private ScriptableObject[] CreateFieldContent()
        {
            var slash = Create<SkillAsset>("slash");
            slash.Range = 0.5f;
            slash.CooldownTicks = 10;
            slash.DamagePercent = 100;
            var buff = Create<EffectAsset>("battle_cry_fx");
            buff.DurationTicks = 100;
            buff.Modifiers.Add(new StatModifierEntry { Stat = StatType.Attack, Percent = 20 });
            var battleCry = Create<SkillAsset>("battle_cry");
            battleCry.Target = SkillTarget.Group;
            battleCry.Range = 6f;
            battleCry.CooldownTicks = 150;
            battleCry.Effect = buff;
            var bite = Create<SkillAsset>("bite");
            bite.Range = 0.5f;
            bite.CooldownTicks = 12;
            bite.DamagePercent = 100;

            var warrior = Create<ClassAsset>("warrior");
            // The build needs a starter class.
            warrior.IsStarter = true;
            warrior.Lines.AddRange(new[] { "Near.", "Sturdy." });
            warrior.BaseStats = new StatBlock { MaxHp = 100, Attack = 12, Defense = 300, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 };
            warrior.BasicAttack = slash;
            warrior.Skills.AddRange(new[] { slash, battleCry });

            var tail = Create<ItemAsset>("rat_tail");
            tail.Kind = ItemKind.Resource;
            tail.MaxStack = 99;
            var loot = Create<LootTableAsset>("rat_loot");
            loot.Entries.Add(new LootTableAsset.LootEntry { Item = tail, ChancePermille = 1000, Min = 1, Max = 1 });

            var rat = Create<EnemyAsset>("rat");
            rat.Stats = new StatBlock { MaxHp = 30, Attack = 6, Defense = 100, MagicDefense = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 };
            rat.BasicAttack = bite;
            rat.XpReward = 20;
            rat.GoldMin = 1;
            rat.GoldMax = 3;
            rat.LootTable = loot;
            rat.AggroRange = 5f;
            rat.LeashRange = 15f;

            var field = Create<LocationAsset>("field");
            field.Map = _maps.Create(new int2(20, 20), new int2(2, 3));
            var rats = _maps.CreateZoneTile("zone_01_tile");
            _maps.PaintZone(field.Map, rats, new int2(10, 10));
            field.SpawnZones.Add(new LocationAsset.SpawnZone { Tile = rats, Enemy = rat, Count = 1, RespawnTicks = 100 });

            return new ScriptableObject[] { slash, buff, battleCry, bite, warrior, tail, loot, rat, field };
        }

        private T Create<T>(string assetName) where T : ScriptableObject
        {
            var asset = ScriptableObject.CreateInstance<T>();
            asset.name = assetName;
            _created.Add(asset);
            return asset;
        }
    }
}
