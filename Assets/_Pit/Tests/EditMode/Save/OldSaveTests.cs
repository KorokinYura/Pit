using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Presentation;
using Pit.Save;
using Pit.Save.Records;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Locations;
using Pit.Sim.Quests;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Save
{
    /// <summary>
    /// Which locations a load opens, and a save from before the demo on the shipped content: it has no list of them, and its
    /// warriors had Battle cry from the hire.
    /// </summary>
    public sealed class OldSaveTests
    {
        private const string Outpost = "outpost";
        private const string Forest = "old_forest";
        private const string Den = "pack_leader_den";
        private const string Craft = "something_to_hold";
        private const string Company = "two_is_a_company";
        /// <summary>The filled slots a stash of <see cref="LoadedSmall"/> takes.</summary>
        private const int SmallStash = 5;
        /// <summary>From before the demo; all of them fill the log of <see cref="LoadedSmall"/>.</summary>
        private static readonly string[] OldQuests = { "king_slayer", "veteran", "rat_hunt", "tail_collector" };
        private static readonly string[] Shipped = { "hub", "field", "cellar", Outpost, "fields", Forest, Den };
        private static readonly string[] TestKeys = { "field", "cellar", "arena", "hub" };

        private readonly SaveWriter _writer = new SaveWriter();
        private readonly SaveSerializer _serializer = new SaveSerializer();
        private readonly SaveLoader _loader = new SaveLoader();

        /// <summary>Review Focus 3 of the demo's plan: written again after the load, the save holds all it held, and nothing was warned about.</summary>
        [Test]
        public void SaveFromBeforeTheDemo_LoadsWholeAndSilently()
        {
            var old = SaveFromBeforeTheDemo();

            using var sim = Loaded(Old(old), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var saved = _serializer.Deserialize(Old(old));
            var again = _writer.Write(sim.World);
            var (veteran, fresh) = (again.Characters[0], again.Characters[1]);
            Assert.That(veteran.LearnedSkills, Is.EqualTo(new[] { Id("battle_cry"), Id("whirlwind") }), "Double strike is the class's now, Battle cry is learned");
            Assert.That(fresh.LearnedSkills, Is.EqualTo(new[] { Id("battle_cry") }));
            Assert.That(LevelsOf(veteran), Is.EquivalentTo(LevelsOf(saved.Characters[0])), "every level paid for");
            for (int i = 0; i < saved.Characters.Count; i++)
            {
                Assert.That(Json(again.Characters[i].SkillBar), Is.EqualTo(Json(saved.Characters[i].SkillBar)), "each skill in its place");
                Assert.That(Json(again.Characters[i].Equipment), Is.EqualTo(Json(saved.Characters[i].Equipment)));
                Assert.That(Json(again.Characters[i].Inventory), Is.EqualTo(Json(saved.Characters[i].Inventory)));
            }

            Assert.That(Json(again.Stash), Is.EqualTo(Json(saved.Stash)));
            Assert.That(Json(again.Instances), Is.EqualTo(Json(saved.Instances)));
            Assert.That(Json(again.ActiveQuests), Is.EqualTo(Json(saved.ActiveQuests)));
            Assert.That(again.CompletedQuests.Take(saved.CompletedQuests.Count), Is.EqualTo(saved.CompletedQuests));
            Assert.That(again.CompletedQuests.Skip(saved.CompletedQuests.Count), Is.EquivalentTo(Training()), "the training is behind it");
            Assert.That((again.Gold, again.ActiveCharacterLimit), Is.EqualTo((saved.Gold, saved.ActiveCharacterLimit)));
            Assert.That(sim.OpenOf(Shipped), Is.EqualTo(Shipped), "nothing is closed to it");
        }

        /// <summary>The blade it kept still makes the long sword.</summary>
        [Test]
        public void SaveFromBeforeTheDemo_BladeStillCrafts()
        {
            using var sim = Loaded(Old(SaveFromBeforeTheDemo()), out _);

            sim.Craft("long_sword");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CountOf(sim.Stash, "long_sword"), Is.EqualTo(1));
        }

        /// <summary>A shield worn since before shields blocked: its holder has the block it gives now, grown with the level, and no defense of it.</summary>
        [Test]
        public void OldWornShield_BlocksWithItsNewNumbers()
        {
            using var sim = Loaded(Old(SaveFromBeforeTheDemo()), out _);
            sim.Tick();
            var veteran = sim.FindCharacter("Veteran");
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            int ownDefense = content.Value.Classes[content.Value.FindClass(new ContentId("warrior"))].BaseStats.Defense;

            var stats = sim.EntityManager.GetComponentData<FinalStats>(veteran).Value;

            Assert.That((stats.BlockChance, stats.BlockDefense), Is.EqualTo((200, 90 * 108)), "level 9 adds 8%");
            Assert.That(stats.Defense, Is.EqualTo(ownDefense * 108));
        }

        /// <summary>An old warrior that never learned Double strike has it now, as a new one does, beside its Battle cry.</summary>
        [Test]
        public void OldWarrior_HasBothSkills()
        {
            using var sim = Loaded(Old(SaveFromBeforeTheDemo()), out _);
            var fresh = sim.FindCharacter("Fresh");

            Assert.That((sim.KnownLevel(fresh, "double_strike"), sim.KnownLevel(fresh, "battle_cry")), Is.EqualTo((1, 1)));
        }

        /// <summary>
        /// Review Focus 1 of the warrior's plan: warriors that wore a pair when any two one-handed weapons made one. Only two swords are
        /// still worn; of any other pair, and of an axe alone in the off hand, the off hand's weapon is in the stash, each with a warning.
        /// </summary>
        [Test]
        public void OldPairs_OnlyTwoSwordsStayWorn_TheRestInTheStash()
        {
            var save = SaveAfterTheKing();
            var hands = new (string Name, string? Main, string Off)[]
            {
                ("Swords", "rusty_sword", "iron_sword"),
                ("SwordAndAxe", "rusty_sword", "hatchet"),
                ("AxeAndSword", "militia_axe", "militia_sword"),
                ("Staffs", "wooden_staff", "ash_staff"),
                ("AxeAlone", null, "fang_axe"),
            };
            foreach (var (name, main, off) in hands)
            {
                var warrior = new CharacterRecord { Id = (ulong)(90 + save.Characters.Count), Name = name, ClassId = Id("warrior"), Level = 9, LearnedSkills = { Id("dual_wield") } };
                if (main != null)
                {
                    warrior.Equipment.Add(new EquipmentSlotRecord { Slot = 0, ItemId = Id(main) });
                }

                warrior.Equipment.Add(new EquipmentSlotRecord { Slot = 1, ItemId = Id(off) });
                save.Characters.Add(warrior);
            }

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            var again = _writer.Write(sim.World).Characters.ToDictionary(character => character.Name);
            foreach (var (name, main, off) in hands)
            {
                bool isPair = name == "Swords";
                var worn = new[] { main, isPair ? off : null }.Where(key => key != null).Select(key => Id(key!));
                Assert.That(again[name].Equipment.Select(slot => slot.ItemId), Is.EqualTo(worn), name);
                Assert.That(sim.CountOf(sim.Stash, off), Is.EqualTo(isPair ? 0 : 1), off);
                Assert.That(report.Warnings.Count(warning => warning.Contains($"'{name}'")), Is.EqualTo(isPair ? 0 : 1), name);
            }

            Assert.That(report.Warnings, Has.Count.EqualTo(4));
        }

        /// <summary>
        /// Review Focus 1 of the warrior's plan: a warrior whose looped blow is another weapon's now keeps its weapon, its level of the blow
        /// and its bar, and nobody is warned. The blow can't be used (its slot is dimmed) until the right weapon is in its hand.
        /// </summary>
        [TestCase("whirlwind", 3, "militia_sword", "militia_greatsword")]
        [TestCase("double_strike", 2, "militia_axe", "militia_sword")]
        public void OldWarrior_BlowOfAnotherWeapon_KeptAndWorksWithTheRightOne(string blow, int level, string worn, string right)
        {
            var save = SaveAfterTheKing();
            save.Characters.Add(new CharacterRecord
            {
                Id = 90,
                Name = "Old",
                ClassId = Id("warrior"),
                Level = 9,
                LearnedSkills = { Id("whirlwind") },
                SkillLevels = { new SkillLevelRecord { Skill = Id(blow), Level = level } },
                SkillBar = { new SkillBarSlotRecord { Slot = 2, SkillId = Id(blow), IsLooped = true } },
                Equipment = { new EquipmentSlotRecord { Slot = 0, ItemId = Id(worn) } },
            });
            var saved = save.Characters.Single(character => character.Name == "Old");

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var again = _writer.Write(sim.World).Characters.Single(character => character.Name == "Old");
            Assert.That(again.LearnedSkills, Is.EqualTo(saved.LearnedSkills));
            Assert.That(LevelsOf(again)[Id(blow)], Is.EqualTo(level));
            Assert.That(Json(again.SkillBar), Is.EqualTo(Json(saved.SkillBar)));
            Assert.That(again.Equipment.Select(slot => slot.ItemId), Is.EqualTo(new[] { Id(worn) }));
            var warrior = sim.FindCharacter("Old");
            Assert.That(sim.AreRequirementsMet(warrior, blow), Is.False, worn);

            sim.Give(warrior, right, 1);
            sim.MoveItem(sim.InventoryOf(warrior), 0, sim.EquipmentOf(warrior), 0);

            Assert.That(sim.AreRequirementsMet(warrior, blow), Is.True, right);
        }

        /// <summary>A healer hired before the class became the Cleric: it is one, with its name, skill levels, bar and a skill still cooling down.</summary>
        [Test]
        public void OldHealer_LoadsAsACleric_WithAllItHad()
        {
            var save = SaveAfterTheKing();
            save.Characters.Add(new CharacterRecord
            {
                Id = 90,
                Name = "Mira",
                ClassId = Id(HealerContent.Healer),
                Level = 7,
                // Not the default.
                HealThresholdPercent = 40,
                SkillLevels =
                {
                    new SkillLevelRecord { Skill = Id(HealerContent.Heal), Level = 3 },
                    new SkillLevelRecord { Skill = Id(HealerContent.Resurrection), Level = 2 },
                    new SkillLevelRecord { Skill = Id(HealerContent.HolyBolt), Level = 3 },
                },
                SkillBar =
                {
                    new SkillBarSlotRecord { Slot = 1, SkillId = Id(HealerContent.HolyBolt), IsLooped = true },
                    new SkillBarSlotRecord { Slot = 4, SkillId = Id(HealerContent.Heal), IsLooped = true },
                    new SkillBarSlotRecord { Slot = 6, SkillId = Id(HealerContent.Resurrection) },
                },
                Cooldowns = { new SkillCooldownRecord { SkillId = Id(HealerContent.Resurrection), RemainingTicks = 590 } },
            });

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var (saved, again) = (save.Characters.Single(IsMira), _writer.Write(sim.World).Characters.Single(IsMira));
            Assert.That((again.ClassId, again.Level, again.HealThresholdPercent), Is.EqualTo((saved.ClassId, saved.Level, saved.HealThresholdPercent)));
            Assert.That(again.LearnedSkills, Is.Empty, "all three are the class's");
            Assert.That(LevelsOf(again), Is.EquivalentTo(LevelsOf(saved)));
            Assert.That(Json(again.SkillBar), Is.EqualTo(Json(saved.SkillBar)));
            Assert.That(Json(again.Cooldowns), Is.EqualTo(Json(saved.Cooldowns)));
            Assert.That(new ContentAssetIndex(new ShippedContent().LoadCatalog()).ClassName(new ContentId(again.ClassId)), Is.EqualTo("Cleric"));

            sim.Gold = 100_000;
            sim.Learn(sim.FindCharacter("Mira"), HealerContent.Renewal);
            Assert.That(sim.KnownLevel(sim.FindCharacter("Mira"), HealerContent.Renewal), Is.EqualTo(1), "it learns what the Cleric does");

            bool IsMira(CharacterRecord character) => character.Name == "Mira";
        }

        /// <summary>A warrior that learned the taunt before it became the Guardian's keeps it, on its bar and raisable; no other warrior learns it.</summary>
        [Test]
        public void OldWarrior_KeepsItsTaunt()
        {
            var save = SaveAfterTheKing();
            save.Characters.Add(new CharacterRecord
            {
                Id = 90,
                Name = "Mira",
                ClassId = Id("warrior"),
                Level = 9,
                LearnedSkills = { Id(TauntContent.Taunt) },
                SkillLevels = { new SkillLevelRecord { Skill = Id(TauntContent.Taunt), Level = 2 } },
                SkillBar = { new SkillBarSlotRecord { Slot = 3, SkillId = Id(TauntContent.Taunt), IsLooped = true } },
            });

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            var (warrior, other) = (sim.FindCharacter("Mira"), sim.FindCharacter("Bran"));
            Assert.That(sim.KnownLevel(warrior, TauntContent.Taunt), Is.EqualTo(2));
            Assert.That(sim.BarOf(warrior)[3], Is.EqualTo((new ContentId(TauntContent.Taunt), true)));
            sim.Gold = 100_000;
            sim.Raise(warrior, TauntContent.Taunt);
            Assert.That(sim.KnownLevel(warrior, TauntContent.Taunt), Is.EqualTo(3), "still raised");

            sim.SetLevel(other, 9);
            sim.Learn(other, TauntContent.Taunt);
            Assert.That(sim.KnownLevel(other, TauntContent.Taunt), Is.Zero, "the Guardian's now");
        }

        /// <summary>Only a save from before the demo gives Battle cry: a new warrior's save is one without it.</summary>
        [Test]
        public void NewWarrior_SavedAndLoaded_HasNoBattleCry()
        {
            string json;
            using (var original = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: Outpost))
            {
                original.StartGame("Bran", "warrior");
                original.Tick();
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = Loaded(json, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.KnownLevel(sim.FindCharacter("Bran"), "battle_cry"), Is.Zero);
            Assert.That(sim.KnownLevel(sim.FindCharacter("Bran"), "double_strike"), Is.EqualTo(1));
        }

        /// <summary>The next save is one with the list of open locations, and it keeps the training done.</summary>
        [Test]
        public void SaveFromBeforeTheDemo_LoadedAgain_TrainingStillDone()
        {
            string again;
            using (var first = Loaded(Old(SaveFromBeforeTheDemo()), out _))
            {
                again = _serializer.Serialize(_writer.Write(first.World));
            }

            using var sim = Loaded(again, out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.CompletedQuests.Select(id => id.Value).Where(Training().Contains), Is.EquivalentTo(Training()), "each once");
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId.Value), Is.EqualTo(new[] { Id("king_slayer") }));
        }

        /// <summary>
        /// A save from between the closed village and the training has none of it: the first quest is taken, silently, since nobody
        /// could give it. One that has any goes on as it was.
        /// </summary>
        [Test]
        public void SaveWithoutAnyOfTheTraining_BeginsIt([Values] bool isBegun)
        {
            SaveGame save;
            using (var original = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: Outpost))
            {
                original.StartGame("Bran", "warrior");
                original.Tick();
                save = _writer.Write(original.World);
            }

            save.ActiveQuests.Clear();
            if (isBegun)
            {
                save.CompletedQuests.Add(Id("report_to_the_sergeant"));
            }

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId.Value), Is.EqualTo(isBegun ? new int[0] : new[] { Id("report_to_the_sergeant") }));
        }

        /// <summary>
        /// Review Focus 1 of the village's plan: a save whose training ended with the king gets the step after it, taken into a full log too, and what
        /// it misses of the king's rewards, over a full stash too; silently, and the step can be finished.
        /// </summary>
        [Test]
        public void SaveAfterTheKing_GetsTheCraft([Values] bool isFull)
        {
            var save = SaveAfterTheKing();
            if (isFull)
            {
                save.ActiveQuests.AddRange(OldQuests.Select(key => new QuestRecord { QuestId = Id(key), Progress = { 0 } }));
                for (int slot = 0; slot < SmallStash; slot++)
                {
                    save.Stash.Add(new ItemSlotRecord { Slot = slot, ItemId = Id("rusty_sword"), Count = 1 });
                }
            }

            using var sim = LoadedSmall(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(TakenKeys(sim), Is.EqualTo((isFull ? OldQuests : new string[0]).Append(Craft).Select(Id)));
            Assert.That(KingsRewards(sim), Is.EqualTo((1, 2, 2)));
            Assert.That(sim.CountOf(sim.Stash, "rusty_sword"), Is.EqualTo(isFull ? SmallStash : 0), "nothing gave way");
            Assert.That(sim.OpenOf(Shipped), Is.EqualTo(new[] { "hub", "field", "cellar", Outpost }), "the old field stays, the fields wait");

            sim.Craft("fang_sword");
            sim.TurnInQuest(Craft);

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(Craft)));
            Assert.That(sim.OpenOf("fields"), Is.EqualTo(new[] { "fields" }));
            Assert.That(sim.FreeHires, Is.EqualTo(1));
        }

        /// <summary>What it kept counts, wherever it lies, and is left there; more than the king gives is no reason to give less of the rest.</summary>
        [Test]
        public void SaveAfterTheKing_HoldsSome_GetsTheRest()
        {
            var save = SaveAfterTheKing();
            save.Characters[0].Inventory.Add(new ItemSlotRecord { Slot = 9, ItemId = Id("kings_fang"), Count = 1, IsLocked = true });
            save.Characters[0].Inventory.Add(new ItemSlotRecord { Slot = 10, ItemId = Id("leather"), Count = 1 });
            save.Stash.Add(new ItemSlotRecord { Slot = 0, ItemId = Id("leather"), Count = 1 });
            save.Stash.Add(new ItemSlotRecord { Slot = 1, ItemId = Id("iron_ore"), Count = 1 });

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.CountOf(sim.FindCharacter("Bran"), "kings_fang"), Is.EqualTo(1));
            Assert.That(KingsRewards(sim), Is.EqualTo((0, 2, 1)));
        }

        /// <summary>A save from before the demo that a build with the training saved again: the old chain goes on beside the step.</summary>
        [Test]
        public void SaveFromBeforeTheDemo_SavedByTheTrainingsBuild_GetsTheCraftToo()
        {
            var save = SaveFromBeforeTheDemo();
            save.CompletedQuests.AddRange(KingsAndBefore());
            save.OpenedLocations = Shipped.Where(key => key is not ("fields" or Forest or Den)).Select(Id).ToList();

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(TakenKeys(sim), Is.EqualTo(new[] { Id("king_slayer"), Id(Craft) }));
            // The blade's recipe has ore enough for both.
            Assert.That(KingsRewards(sim), Is.EqualTo((1, 3, 2)));
            Assert.That(sim.CountOf(sim.Stash, "long_sword_blade"), Is.EqualTo(1));
            Assert.That(report.Warnings, Has.None.Contains("quest").And.None.Contains("stash"), "only of the skills its characters no longer have");
        }

        /// <summary>Given once: the save after it has the step, begun or met, and goes on from there with a full log too.</summary>
        [Test]
        public void SaveAfterTheKing_LoadedTwice_GivesOnce([Values] bool isCrafted)
        {
            var save = SaveAfterTheKing();
            save.ActiveQuests.AddRange(OldQuests.Select(key => new QuestRecord { QuestId = Id(key), Progress = { 0 } }));
            string again;
            using (var first = LoadedSmall(_serializer.Serialize(save), out _))
            {
                if (isCrafted)
                {
                    first.Craft("fang_bow");
                    Assert.That(first.RejectionReasons(), Is.Empty, "precondition");
                }

                again = _serializer.Serialize(_writer.Write(first.World));
            }

            using var sim = LoadedSmall(again, out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(TakenKeys(sim), Is.EqualTo(OldQuests.Append(Craft).Select(Id)));
            Assert.That(sim.ActiveQuests.Last().Progress.x, Is.EqualTo(isCrafted ? 1 : 0));
            Assert.That(KingsRewards(sim), Is.EqualTo(isCrafted ? (0, 0, 0) : (1, 2, 2)));
        }

        /// <summary>
        /// Made before the last step was built, when the craft gave no free hire: the save gets both, and nothing of the king's again. A
        /// character hired before counts, and the hire stays for another.
        /// </summary>
        [Test]
        public void SaveAfterTheCraft_GetsTheCompany([Values] bool hasTwo)
        {
            var save = SaveAfterTheKing();
            save.CompletedQuests.Add(Id(Craft));
            if (hasTwo)
            {
                save.Characters.Add(new CharacterRecord { Id = 90, Name = "Mira", ClassId = Id("warrior"), Level = 1 });
            }

            using var sim = Loaded(_serializer.Serialize(save), out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(TakenKeys(sim), Is.EqualTo(new[] { Id(Company) }));
            Assert.That(sim.ActiveQuests[0].Progress.x, Is.EqualTo(hasTwo ? 2 : 1));
            Assert.That(sim.FreeHires, Is.EqualTo(1));
            Assert.That(KingsRewards(sim), Is.EqualTo((0, 0, 0)));

            string again = _serializer.Serialize(_writer.Write(sim.World));
            using var second = Loaded(again, out _);
            Assert.That((second.FreeHires, second.ActiveQuests.Length), Is.EqualTo((1, 1)), "given once");
        }

        /// <summary>A save that knows the free hires has had its one with the claim, used or not: a step built later brings no second.</summary>
        [Test]
        public void SaveWithFreeHires_BeforeALaterStep_GetsNoMore([Values(0, 1)] int left)
        {
            var save = SaveAfterTheKing();
            save.CompletedQuests.Add(Id(Craft));
            save.FreeHires = left;

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(TakenKeys(sim), Is.EqualTo(new[] { Id(Company) }), "precondition: a step it never had");
            Assert.That(sim.FreeHires, Is.EqualTo(left));
        }

        /// <summary>The visit is behind them once met: saved and loaded in the village, the step is claimed there.</summary>
        [Test]
        public void MetVisit_SavedAndLoaded_ClaimedFromTheVillage()
        {
            var save = SaveAfterTheKing();
            save.CompletedQuests.Add(Id(Craft));
            save.OpenedLocations!.Add(Id("fields"));
            save.Characters.Add(new CharacterRecord { Id = 90, Name = "Mira", ClassId = Id("healer"), Level = 1 });
            save.Groups.Clear();
            string again;
            using (var first = Loaded(_serializer.Serialize(save), out _))
            {
                var group = first.CreateGroup(first.FindCharacter("Bran"), first.FindCharacter("Mira"));
                first.SendGroup(group, "fields");
                first.Tick();
                first.Recall(group);
                Assert.That(first.RejectionReasons(), Is.Empty, "precondition");
                Assert.That(first.ActiveQuests.Single().Progress.xy, Is.EqualTo(new int2(2, 2)), "precondition: met");
                again = _serializer.Serialize(_writer.Write(first.World));
            }

            using var sim = Loaded(again, out var report);
            sim.Tick(2);
            Assert.That(sim.ActiveQuests.Single().Progress.xy, Is.EqualTo(new int2(2, 2)));
            sim.TurnInQuest(Company);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CompletedQuests, Has.Member(new ContentId(Company)));
        }

        /// <summary>Claimed, the last step is behind it: nothing is taken or given again.</summary>
        [Test]
        public void SaveAfterTheCompany_GetsNothing()
        {
            var save = SaveAfterTheKing();
            save.CompletedQuests.AddRange(new[] { Craft, Company }.Select(Id));

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.ActiveQuests, Is.Empty);
            Assert.That((KingsRewards(sim), sim.FreeHires), Is.EqualTo(((0, 0, 0), 0)));
        }

        /// <summary>A later step without a giver, missing in a save made before it was built, is taken; of the rewards before it only an NPC's items and the free hires are made up for.</summary>
        [Test]
        public void SaveBeforeALaterStep_TakesIt_GivesNothing()
        {
            var training = new TrainingContent();
            var content = training.Create();
            training.AddStepWithoutGiver(content, "step", TrainingContent.Last).RewardItems.Add(new QuestRewardDefinition { Item = "heal_potion", Count = 2 });
            training.AddStepWithoutGiver(content, "next", "step");
            SaveGame save;
            using (var original = new SimTestWorld(content, decisions: false, ticks: 1, startLocation: "arena"))
            {
                original.StartGame("Bran", "warrior");
                save = _writer.Write(original.World);
            }

            save.ActiveQuests.Clear();
            save.CompletedQuests.AddRange(new[] { TrainingContent.First, TrainingContent.Second, TrainingContent.Last, "step" }.Select(Id));

            using var sim = Loaded(_serializer.Serialize(save), content, "arena", out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(TakenKeys(sim), Is.EqualTo(new[] { Id("next") }));
            Assert.That(sim.CountOf(sim.Stash, "heal_potion"), Is.Zero);
        }

        /// <summary>Review Focus 2: with the first quest of the old chain done, the second is still given, claimed and pays; no other old one is.</summary>
        [Test]
        public void SaveFromBeforeTheDemo_FinishesItsChain([Values] bool isTaken)
        {
            var save = SaveFromBeforeTheDemo();
            if (!isTaken)
            {
                save.ActiveQuests.Clear();
            }

            using var sim = Loaded(Old(save), out _);
            sim.TakeQuest("rat_hunt");
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { QuestRefusals.Retired }));
            if (!isTaken)
            {
                sim.TakeQuest("king_slayer");
                Assert.That(sim.RejectionReasons(), Is.Empty);
            }

            sim.EntityManager.GetBuffer<ActiveQuest>(sim.QuestLogEntity).ElementAt(0).Progress.x = 1;
            sim.TurnInQuest("king_slayer");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.CountOf(sim.Stash, "long_sword_blade"), Is.EqualTo(2));
            Assert.That(sim.GetSingleton<ActiveCharacterLimit>().Value, Is.EqualTo(6));
        }

        /// <summary>Closed in the outpost, the game goes on there with the hub still closed.</summary>
        [Test]
        public void ClosedHub_SavedAndLoaded_StaysClosed()
        {
            string json;
            using (var original = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena"))
            {
                original.StartGame("Bran", "warrior");
                original.Tick();
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedOnTestContent(json, out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.OpenOf(TestKeys), Is.EqualTo(new[] { "arena" }));
            var group = sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("Bran")).Group;
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
            Assert.That(sim.GetSingleton<ObservedGroup>().Group, Is.EqualTo(group));
        }

        /// <summary>Review Focus 1 of the old forest's plan: a save that did "Meat will do" before it opened anything, or "Timber", has all the same what they open now.</summary>
        [TestCase(new string[0], new string[0])]
        [TestCase(new[] { "meat_will_do" }, new[] { Forest })]
        [TestCase(new[] { "meat_will_do", "timber" }, new[] { Forest, Den })]
        public void SaveWithoutTheForest_OpensWhatItsQuestsOpen(string[] done, string[] open)
        {
            SaveGame save;
            using (var original = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: Outpost))
            {
                original.StartGame("Bran", "warrior");
                original.Tick();
                save = _writer.Write(original.World);
            }

            save.ActiveQuests.Clear();
            save.CompletedQuests.AddRange(Training().Append(Id("bread_for_an_army")));
            save.CompletedQuests.AddRange(done.Select(Id));
            save.OpenedLocations = new[] { "hub", "cellar", Outpost, "fields" }.Select(Id).ToList();

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.OpenOf(Forest, Den), Is.EqualTo(open));
        }

        /// <summary>Closed right after Begin, in the tick before the group enters: it still enters after the load.</summary>
        [Test]
        public void SavedBeforeTheGroupEntered_EntersAfterTheLoad()
        {
            string json;
            using (var original = new SimTestWorld(decisions: false, ticks: 1, startLocation: "arena"))
            {
                original.StartGame("Bran", "warrior");
                json = _serializer.Serialize(_writer.Write(original.World));
            }

            using var sim = LoadedOnTestContent(json, out var report);
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            var group = sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("Bran")).Group;
            Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(sim.GetLocation("arena")));
        }

        /// <summary>A save without a character starts as a new game, whatever list it has.</summary>
        [Test]
        public void NoCharacters_StartsAsANewGame([Values] bool hasList)
        {
            var save = new SaveGame { RandomState = 1, OpenedLocations = hasList ? new List<int> { Id("hub") } : null };

            using var sim = LoadedOnTestContent(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.OpenOf(TestKeys), Is.EqualTo(new[] { "arena" }));
        }

        /// <summary>The shipped one too: its training is not behind it, which with the village closed could never be finished.</summary>
        [Test]
        public void NoCharacters_ShippedContent_BeginsTheTraining([Values] bool hasList)
        {
            var save = new SaveGame { RandomState = 1, OpenedLocations = hasList ? new List<int> { Id("hub") } : null };

            using var sim = Loaded(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.CompletedQuests, Is.Empty);
            Assert.That(sim.OpenOf(Shipped), Is.EqualTo(new[] { Outpost }));

            sim.StartGame("Bran", "warrior");

            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(sim.ActiveQuests.Select(quest => quest.QuestId.Value), Is.EqualTo(new[] { Id("report_to_the_sergeant") }));
        }

        /// <summary>Nobody is stuck: whoever was saved in a closed place finds it open, with a warning.</summary>
        [Test]
        public void SavedInAClosedPlace_ThatPlaceOpens([Values] bool isInHub)
        {
            SaveGame save;
            using (var original = new SimTestWorld(ticks: 1))
            {
                var hero = original.Hire("Bran", "warrior");
                if (!isInHub)
                {
                    original.SendGroup(original.CreateGroup(hero), "field");
                }

                save = _writer.Write(original.World);
            }

            save.OpenedLocations = new List<int> { Id("arena") };
            using var sim = LoadedOnTestContent(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(1));
            Assert.That(sim.OpenOf(TestKeys), Is.EqualTo(isInHub ? new[] { "arena", "hub" } : new[] { "field", "arena" }));
        }

        [Test]
        public void UnknownLocation_SkippedWithWarning()
        {
            SaveGame save;
            using (var original = new SimTestWorld(ticks: 1))
            {
                original.Hire("Bran", "warrior");
                save = _writer.Write(original.World);
            }

            save.OpenedLocations!.Add(Id("no_such_place"));
            using var sim = LoadedOnTestContent(_serializer.Serialize(save), out var report);

            Assert.That(report.Warnings, Has.Count.EqualTo(1));
            Assert.That(sim.OpenOf(TestKeys), Is.EqualTo(TestKeys));
        }

        /// <summary>
        /// What a game before the demo kept, on the shipped content: "Veteran", whose Battle cry and learned Double strike are
        /// raised and on the bar, with a +3 iron sword and a wooden shield, and "Fresh", with Battle cry alone; the king slayer
        /// taken, what the long sword is made of, its blade too, in the stash.
        /// </summary>
        private SaveGame SaveFromBeforeTheDemo()
        {
            var save = new SaveGame { RandomState = 1, NextPersistentId = 100, Gold = 4321, ActiveCharacterLimit = 5 };
            save.Characters.Add(new CharacterRecord
            {
                Id = 1,
                Name = "Veteran",
                ClassId = Id("warrior"),
                Level = 9,
                HealThresholdPercent = 50,
                LearnedSkills = { Id("double_strike"), Id("whirlwind") },
                SkillLevels = { new SkillLevelRecord { Skill = Id("battle_cry"), Level = 3 }, new SkillLevelRecord { Skill = Id("double_strike"), Level = 2 } },
                Equipment = { new EquipmentSlotRecord { Slot = 0, ItemId = Id("iron_sword"), InstanceId = 7 }, new EquipmentSlotRecord { Slot = 1, ItemId = Id("wooden_shield") } },
                Inventory = { new ItemSlotRecord { Slot = 4, ItemId = Id("rusty_sword"), Count = 1, IsLocked = true } },
                SkillBar =
                {
                    new SkillBarSlotRecord { Slot = 0, SkillId = Id("battle_cry"), IsLooped = true },
                    new SkillBarSlotRecord { Slot = 3, SkillId = Id("double_strike") },
                    new SkillBarSlotRecord { Slot = 5, SkillId = Id("whirlwind") },
                },
            });
            save.Characters.Add(new CharacterRecord
            {
                Id = 2,
                Name = "Fresh",
                ClassId = Id("warrior"),
                Level = 1,
                HealThresholdPercent = 50,
                SkillBar = { new SkillBarSlotRecord { Slot = 0, SkillId = Id("battle_cry"), IsLooped = true } },
            });
            save.Instances.Add(new ItemInstanceRecord { Id = 7, ItemId = Id("iron_sword"), EnhancementLevel = 3 });
            save.ActiveQuests.Add(new QuestRecord { QuestId = Id("king_slayer"), Progress = { 0 } });
            save.CompletedQuests.Add(Id("rat_hunt"));
            var recipe = new ShippedContent().Create().Recipes.Single(candidate => candidate.Key == "long_sword");
            foreach (var ingredient in recipe.Ingredients)
            {
                save.Stash.Add(new ItemSlotRecord { Slot = save.Stash.Count, ItemId = Id(ingredient.Item), Count = ingredient.Count });
            }

            Assert.That(recipe.Ingredients.Select(ingredient => ingredient.Item), Does.Contain("long_sword_blade"), "precondition: the blade");
            return save;
        }

        /// <summary>
        /// What a build whose training ended with the king saved after his claim: the village and the old field are open, nothing is taken, and the
        /// fang is gone (it could be sold then).
        /// </summary>
        private SaveGame SaveAfterTheKing()
        {
            SaveGame save;
            using (var original = new SimTestWorld(new ShippedContent().Create(), decisions: false, ticks: 1, startLocation: Outpost))
            {
                original.StartGame("Bran", "warrior");
                original.Tick();
                save = _writer.Write(original.World);
            }

            save.ActiveQuests.Clear();
            save.CompletedQuests.AddRange(KingsAndBefore());
            save.OpenedLocations = Shipped.Where(key => key is not ("fields" or Forest or Den)).Select(Id).ToList();
            // That build knew no free hires.
            save.FreeHires = null;
            return save;
        }

        /// <summary>The training's quests that the sergeant gives.</summary>
        private IEnumerable<int> KingsAndBefore()
        {
            return new ShippedContent().Create().Quests.Where(quest => quest.IsTraining && quest.Giver != null).Select(quest => Id(quest.Key));
        }

        private IEnumerable<int> TakenKeys(SimTestWorld sim)
        {
            return sim.ActiveQuests.Select(quest => quest.QuestId.Value);
        }

        /// <summary>What the stash has of the king's rewards.</summary>
        private (int Fangs, int Ore, int Leather) KingsRewards(SimTestWorld sim)
        {
            return (sim.CountOf(sim.Stash, "kings_fang"), sim.CountOf(sim.Stash, "iron_ore"), sim.CountOf(sim.Stash, "leather"));
        }

        /// <summary>The save as the game before the demo wrote it: without the list of open locations.</summary>
        private string Old(SaveGame save)
        {
            var json = JObject.Parse(_serializer.Serialize(save));
            json.Remove(nameof(SaveGame.OpenedLocations));
            return json.ToString();
        }

        /// <summary>The shipped training's quests.</summary>
        private int[] Training()
        {
            return new ShippedContent().Create().Quests.Where(quest => quest.IsTraining).Select(quest => Id(quest.Key)).ToArray();
        }

        private Dictionary<int, int> LevelsOf(CharacterRecord character)
        {
            return character.SkillLevels.ToDictionary(level => level.Skill, level => level.Level);
        }

        private string Json(object records)
        {
            return JToken.FromObject(records).ToString();
        }

        private SimTestWorld Loaded(string json, out SaveLoadReport report)
        {
            return Loaded(json, new ShippedContent().Create(), Outpost, out report);
        }

        /// <summary>The shipped content with room for the old quests alone in the log and a stash of <see cref="SmallStash"/>.</summary>
        private SimTestWorld LoadedSmall(string json, out SaveLoadReport report)
        {
            return Loaded(json, new ShippedContent().Create(), Outpost, out report, SmallStash, OldQuests.Length);
        }

        private SimTestWorld LoadedOnTestContent(string json, out SaveLoadReport report)
        {
            return Loaded(json, new TestContent().Create(), "arena", out report);
        }

        /// <summary>A new game's world after its first tick, with the save loaded into it.</summary>
        private SimTestWorld Loaded(string json, ContentDefinitions content, string startLocation, out SaveLoadReport report, int? stashCapacity = null, int? maxActiveQuests = null)
        {
            var sim = new SimTestWorld(content, decisions: false, ticks: 1, stashCapacity: stashCapacity, startLocation: startLocation);
            try
            {
                var config = sim.GetSingleton<SimConfig>();
                config.MaxActiveQuests = maxActiveQuests ?? config.MaxActiveQuests;
                sim.SetSingleton(config);
                report = _loader.Load(sim.World, _serializer.Deserialize(json));
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private int Id(string key)
        {
            return new ContentId(key).Value;
        }
    }
}
