using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Progression;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.BottomBar;
using Pit.UI.Common;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    public sealed class BottomBarReaderTests
    {
        [Test]
        public void NothingSelected_EmptySnapshot()
        {
            using var stage = new BottomBarStage();
            Read(stage);
            Assert.That(stage.Snapshot.IsEmpty, Is.False, "precondition: the hero was read");

            stage.Sim.Recall(stage.Sim.EntityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            Read(stage);

            Assert.That(stage.Selection.Selected, Is.EqualTo(Entity.Null), "precondition");
            Assert.That(stage.Snapshot.IsEmpty, Is.True);
            Assert.That(stage.Snapshot.Slots, Is.Empty);
        }

        [Test]
        public void Selected_SlotsMatchSkillBar()
        {
            using var stage = new BottomBarStage();
            stage.SetSlot(stage.Hero, 2, skillKey: "battle_cry", isLooped: true);
            stage.SetSlot(stage.Hero, 25, itemKey: "rage_potion");
            stage.Sim.RequestDamage(stage.Hero, 7);
            stage.Sim.Tick();

            Read(stage);

            var snapshot = stage.Snapshot;
            var entityManager = stage.Sim.EntityManager;
            Assert.That(snapshot.Character, Is.EqualTo(stage.Hero));
            Assert.That(snapshot.Id, Is.EqualTo(entityManager.GetComponentData<PersistentId>(stage.Hero).Value));
            Assert.That(snapshot.Name.ToString(), Is.EqualTo("hero0"));
            Assert.That(snapshot.MaxHealth, Is.EqualTo(entityManager.StatsInPoints(stage.Hero).MaxHp));
            Assert.That(snapshot.Health, Is.EqualTo(entityManager.HealthOf(stage.Hero)));
            Assert.That(snapshot.Health, Is.LessThan(snapshot.MaxHealth), "precondition: hurt");
            Assert.That(snapshot.Mode, Is.EqualTo(ControlMode.Auto));
            Assert.That(snapshot.Slots, Has.Count.EqualTo(BottomBarStage.SlotCount));
            for (int i = 0; i < snapshot.Slots.Count; i++)
            {
                var slot = snapshot.Slots[i];
                Assert.That(slot.SkillId, Is.EqualTo(i == 2 ? new ContentId("battle_cry") : default), $"slot {i}");
                Assert.That(slot.ItemId, Is.EqualTo(i == 25 ? new ContentId("rage_potion") : default), $"slot {i}");
                Assert.That(slot.IsLooped, Is.EqualTo(i == 2), $"slot {i}");
            }
        }

        [Test]
        public void SkillRole_FromTargetAndPassive()
        {
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            try
            {
                catalog.Assets.Add(Skill("strike", SkillTarget.Enemy));
                catalog.Assets.Add(Skill("brace", SkillTarget.Self));
                catalog.Assets.Add(Skill("rally", SkillTarget.Group));
                catalog.Assets.Add(Skill("mend", SkillTarget.Ally));
                catalog.Assets.Add(Skill("tough", SkillTarget.Enemy, isPassive: true));
                using var stage = new BottomBarStage(assets: new ContentAssetIndex(catalog));
                stage.SetSlot(stage.Hero, 0, skillKey: "strike");
                stage.SetSlot(stage.Hero, 1, skillKey: "brace");
                stage.SetSlot(stage.Hero, 2, skillKey: "rally");
                stage.SetSlot(stage.Hero, 3, skillKey: "mend");
                stage.SetSlot(stage.Hero, 4, skillKey: "tough");
                stage.SetSlot(stage.Hero, 5, itemKey: "rage_potion");

                Read(stage);

                var expected = new[] { SkillRole.Attack, SkillRole.Buff, SkillRole.Buff, SkillRole.Support, SkillRole.Passive, SkillRole.None, SkillRole.None };
                for (int i = 0; i < expected.Length; i++)
                {
                    Assert.That(stage.Snapshot.Slots[i].Role, Is.EqualTo(expected[i]), $"slot {i}");
                }
            }
            finally
            {
                foreach (var asset in catalog.Assets)
                {
                    Object.DestroyImmediate(asset);
                }

                Object.DestroyImmediate(catalog);
            }
        }

        [Test]
        public void Consumable_CountFromInventory_ZeroDims()
        {
            using var stage = new BottomBarStage();
            stage.Sim.SetControlMode(stage.Hero, ControlMode.Manual);
            stage.Sim.Give(stage.Hero, "rage_potion", 3);
            stage.SetSlot(stage.Hero, 0, itemKey: "rage_potion");
            stage.SetSlot(stage.Hero, 1, itemKey: "heal_potion");
            stage.SetSlot(stage.Hero, 2, skillKey: "battle_cry");

            Read(stage);

            var slots = stage.Snapshot.Slots;
            Assert.That(slots[0].Count, Is.EqualTo(3));
            Assert.That(slots[0].CanBeUsed, Is.True);
            Assert.That(slots[1].Count, Is.EqualTo(0));
            Assert.That(slots[1].CanBeUsed, Is.False, "none left");
            Assert.That(slots[2].CanBeUsed, Is.True, "a skill needs no count");
        }

        /// <summary>
        /// A skill whose requirements the hero doesn't meet is dimmed, as the simulation would refuse it (SkillRequirements),
        /// and lit again once a sword is put on; its gear goes into the snapshot for the tooltip. Whirlwind tied to swords and axes.
        /// </summary>
        [Test]
        public void Slot_RequirementsNotMet_Dimmed()
        {
            var content = new TestContent().CreateWithBoundWhirlwind();
            using var stage = new BottomBarStage(content: content);
            stage.SetSlot(stage.Hero, 0, skillKey: "whirlwind");
            stage.SetSlot(stage.Hero, 1, skillKey: "battle_cry");

            Read(stage);
            Assert.That(stage.Snapshot.Slots[0].CanBeUsed, Is.False, "no weapon");
            Assert.That(stage.Snapshot.Slots[1].CanBeUsed, Is.True, "it needs nothing");
            Assert.That(stage.Snapshot.User.Gear.Held, Is.EqualTo(WeaponType.None));

            stage.Sim.Equip(stage.Hero, "wooden_shield", default(EquipmentLayout).SlotOf(EquipmentSlotKind.OffHand));
            Read(stage);
            Assert.That(stage.Snapshot.Slots[0].CanBeUsed, Is.False, "a shield alone");

            stage.Sim.Equip(stage.Hero, "rusty_sword", default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            Read(stage);
            Assert.That(stage.Snapshot.Slots[0].CanBeUsed, Is.True, "a sword in hand");
            Assert.That(stage.Snapshot.User.Gear.Held, Is.EqualTo(WeaponType.OneHandedSword | WeaponType.Shield));
        }

        /// <summary>
        /// A skill that costs more mana than the hero has, at the level it is known at, is dimmed, and the slot says that mana
        /// is all it lacks; exactly the cost is enough, as in the simulation. A consumable costs none; with a requirement
        /// unmet the mana is not all that is missing.
        /// </summary>
        [Test]
        public void Slot_NoMana_Dimmed()
        {
            var content = new LevelledContent().Create();
            new TestContent().BindWhirlwind(content);
            content.Skills.Find(skill => skill.Key == "whirlwind").ManaCost = 8;
            var cry = content.Skills.Find(skill => skill.Key == "battle_cry");
            (cry.ManaCost, cry.Raises[0].ManaCost, cry.Raises[1].ManaCost) = (12, 13, 14);
            using var stage = new BottomBarStage(content: content);
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            stage.SetSlot(stage.Hero, 2, skillKey: "whirlwind");
            stage.Sim.Give(stage.Hero, "rage_potion", 1);

            stage.Sim.SetMana(stage.Hero, 12);
            Read(stage);
            Assert.That(Looks(stage), Is.EqualTo(new[] { SkillAvailability.Usable, SkillAvailability.Usable, SkillAvailability.Blocked }), "exactly the cost; whirlwind lacks a weapon");

            stage.Sim.SetKnownLevel(stage.Hero, "battle_cry", 2);
            Read(stage);
            Assert.That(Looks(stage), Is.EqualTo(new[] { SkillAvailability.LacksMana, SkillAvailability.Usable, SkillAvailability.Blocked }), "level 2 costs one more");

            stage.Sim.SetMana(stage.Hero, 0);
            Read(stage);
            Assert.That(Looks(stage), Is.EqualTo(new[] { SkillAvailability.LacksMana, SkillAvailability.Usable, SkillAvailability.Blocked }), "no mana: whirlwind lacks more than mana");
        }

        /// <summary>Off, on and asleep as the character's ActiveToggle says; in the hub a switched-on one is on.</summary>
        [Test]
        public void Slot_ToggleStates()
        {
            using var stage = new ToggleBar().Create();
            stage.SetSlot(stage.Hero, 2, skillKey: "battle_cry");
            Read(stage);
            Assert.That(Toggles(stage), Is.EqualTo(new[] { ToggleState.Off, ToggleState.Off, ToggleState.None, ToggleState.None }), "a skill that is no toggle and an empty slot have none");

            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Guard, true);
            Read(stage);
            Assert.That(Toggles(stage), Is.EqualTo(new[] { ToggleState.Off, ToggleState.On, ToggleState.None, ToggleState.None }));

            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            Read(stage);
            Assert.That(Toggles(stage), Is.EqualTo(new[] { ToggleState.Asleep, ToggleState.Off, ToggleState.None, ToggleState.None }), "without mana it goes on asleep, and the other of the group off");

            stage.Sim.Recall(stage.Sim.EntityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            stage.Select();
            Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");
            Read(stage);
            Assert.That(Toggles(stage), Is.EqualTo(new[] { ToggleState.On, ToggleState.Off, ToggleState.None, ToggleState.None }), "nothing sleeps in the hub");
        }

        /// <summary>
        /// One that slept when its character died reads as on while it lies dead: no mana would wake it there. As read in the
        /// frame it fell, before the selection lets it go.
        /// </summary>
        [Test]
        public void Slot_ToggleAsleepAtDeath_On()
        {
            using var stage = new ToggleBar().Create();
            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Select();
            stage.Sim.RequestDamage(stage.Hero, 100000);
            stage.Sim.Tick();
            Assert.That(stage.Sim.EntityManager.IsComponentEnabled<Fallen>(stage.Hero), Is.True, "precondition: dead");
            Assert.That(stage.Sim.EntityManager.GetBuffer<ActiveToggle>(stage.Hero, true)[0].IsAsleep, Is.True, "precondition: it sleeps on");

            stage.Reader.Read();

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero), "precondition");
            Assert.That(Toggles(stage), Is.EqualTo(new[] { ToggleState.On, ToggleState.Off, ToggleState.None, ToggleState.None }));
        }

        /// <summary>A toggle has no cost: without mana it can still be switched; without its weapon it is dimmed.</summary>
        [Test]
        public void Slot_Toggle_NoMana_NotDimmed()
        {
            using var stage = new ToggleBar().Create();
            stage.Sim.SetKnownLevel(stage.Hero, ToggleContent.BladeFocus, 1);
            stage.SetSlot(stage.Hero, 2, skillKey: ToggleContent.BladeFocus);
            stage.Sim.SetMana(stage.Hero, 0);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);

            Read(stage);

            Assert.That(stage.Snapshot.Slots[0].Toggle, Is.EqualTo(ToggleState.Asleep), "precondition");
            Assert.That(Looks(stage), Is.EqualTo(new[] { SkillAvailability.Usable, SkillAvailability.Usable, SkillAvailability.Blocked }), "blade focus needs a one-handed sword");
        }

        [Test]
        public void Cooldown_ShareShrinksToZero()
        {
            using var stage = new BottomBarStage();
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            int length = CooldownTicks(stage, "battle_cry");
            uint now = stage.Sim.CurrentTick;
            SetReady(stage, "battle_cry", now + (uint)length);
            SetReady(stage, "drink_rage", now + (uint)CooldownTicks(stage, "drink_rage"));

            Read(stage);
            Assert.That(stage.Snapshot.Slots[0].CooldownLeft, Is.EqualTo(1f), "just used");
            Assert.That(stage.Snapshot.Slots[1].CooldownLeft, Is.EqualTo(1f), "an item cools down with its skill");
            Assert.That(stage.Snapshot.Slots[2].CooldownLeft, Is.EqualTo(0f), "an empty slot");

            stage.Sim.SetSingleton(new SimClock { Tick = now + (uint)(length / 2) });
            Read(stage);
            Assert.That(stage.Snapshot.Slots[0].CooldownLeft, Is.EqualTo(1f - (float)(length / 2) / length).Within(1e-4f));

            stage.Sim.SetSingleton(new SimClock { Tick = now + (uint)length });
            Read(stage);
            Assert.That(stage.Snapshot.Slots[0].CooldownLeft, Is.EqualTo(0f), "ready");
            Assert.That(stage.Snapshot.Slots[0].SecondsLeft, Is.Zero, "ready");
        }

        /// <summary>The share left is of the cooldown at the level the skill is known at (LevelledContent: battle_cry 150 ticks on level 1, 100 on level 3).</summary>
        [Test]
        public void Cooldown_ShareOfKnownLevelsCooldown()
        {
            using var stage = new BottomBarStage(content: new LevelledContent().Create());
            stage.Sim.SetKnownLevel(stage.Hero, "battle_cry", 3);
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            SetReady(stage, "battle_cry", stage.Sim.CurrentTick + 50);

            Read(stage);

            Assert.That(stage.Snapshot.Slots[0].CooldownLeft, Is.EqualTo(0.5f).Within(1e-4f), "50 of level 3's 100 ticks");
        }

        /// <summary>A skill's slot carries the level it is known at, for its tooltip; a consumable's use counts at level 1.</summary>
        [Test]
        public void Slot_SkillLevel_KnownLevelOrOneForAnItem()
        {
            using var stage = new BottomBarStage(content: new LevelledContent().Create());
            stage.Sim.SetKnownLevel(stage.Hero, "battle_cry", 2);
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");

            Read(stage);

            Assert.That(stage.Snapshot.Slots[0].SkillLevel, Is.EqualTo(2));
            Assert.That(stage.Snapshot.Slots[1].SkillLevel, Is.EqualTo(1));
        }

        /// <summary>10 ticks a second.</summary>
        [TestCase(1, 1)]
        [TestCase(10, 1)]
        [TestCase(11, 2)]
        [TestCase(20, 2)]
        public void Cooldown_SecondsLeft_RoundedUp(int ticks, int seconds)
        {
            using var stage = new BottomBarStage();
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            SetReady(stage, "battle_cry", stage.Sim.CurrentTick + (uint)ticks);
            SetReady(stage, "drink_rage", stage.Sim.CurrentTick + (uint)ticks);

            Read(stage);

            Assert.That(stage.Snapshot.Slots[0].SecondsLeft, Is.EqualTo(seconds));
            Assert.That(stage.Snapshot.Slots[1].SecondsLeft, Is.EqualTo(seconds), "an item cools down with its skill");
        }

        /// <summary>Yura: autobattle dims nothing but what can't be used anyway.</summary>
        [Test]
        public void CanBeUsed_SameInEveryMode([Values] ControlMode mode)
        {
            using var stage = new BottomBarStage();
            stage.Sim.SetControlMode(stage.Hero, mode);
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            SetReady(stage, "battle_cry", stage.Sim.CurrentTick + 50);

            Read(stage);

            Assert.That(stage.Snapshot.Mode, Is.EqualTo(mode), "precondition");
            Assert.That(stage.Snapshot.Slots[0].CanBeUsed, Is.True, "cooling down is drawn, not dimmed");
            Assert.That(stage.Snapshot.Slots[0].CooldownLeft, Is.GreaterThan(0f));
            Assert.That(stage.Snapshot.Slots[1].CanBeUsed, Is.False, "none left");
        }

        [Test]
        public void BottomBar_LoneHeroDies_Empty()
        {
            using var stage = new BottomBarStage();
            Read(stage);
            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero), "precondition");

            stage.Sim.RequestDamage(stage.Hero, 100000);
            stage.Sim.Tick();
            Read(stage);

            Assert.That(stage.Snapshot.IsEmpty, Is.True);
        }

        [Test]
        public void BottomBar_SelectedDies_ShowsNextSelected()
        {
            using var stage = new BottomBarStage(heroes: 2);
            Read(stage);
            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Heroes[0]), "precondition");

            stage.Sim.RequestDamage(stage.Heroes[0], 100000);
            stage.Sim.Tick();
            Read(stage);

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Heroes[1]));
        }

        [Test]
        public void HubCharacter_ShowsFullHealth()
        {
            using var stage = new BottomBarStage();
            var entityManager = stage.Sim.EntityManager;
            stage.Sim.Recall(entityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            stage.Select();
            Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");
            Assert.That(entityManager.HasComponent<Health>(stage.Hero), Is.False, "precondition: no unit");

            Read(stage);

            int maxHealth = entityManager.StatsInPoints(stage.Hero).MaxHp;
            Assert.That(maxHealth, Is.GreaterThan(0), "precondition");
            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero));
            Assert.That((stage.Snapshot.Health, stage.Snapshot.MaxHealth), Is.EqualTo((maxHealth, maxHealth)));
            Assert.That(stage.Snapshot.Slots, Has.Count.EqualTo(BottomBarStage.SlotCount));
        }

        /// <summary>Selected as it lies: its bar and its experience, with no health and no mana.</summary>
        [Test]
        public void DeadOneSelected_ShowsIt()
        {
            using var stage = new BottomBarStage(heroes: 2);
            var dead = stage.Heroes[1];
            stage.SetXp(dead, 45);
            stage.SetSlot(dead, 0, skillKey: "battle_cry");
            stage.Sim.RequestDamage(dead, 100000);
            stage.Sim.Tick();
            Read(stage);
            Assert.That(stage.Selection.TrySelect(dead), Is.True, "precondition");

            Read(stage);

            var snapshot = stage.Snapshot;
            Assert.That((snapshot.Character, snapshot.Name.ToString(), snapshot.Xp), Is.EqualTo((dead, "hero1", 45L)));
            Assert.That((snapshot.Health, snapshot.MaxHealth), Is.EqualTo((0, stage.Sim.EntityManager.StatsInPoints(dead).MaxHp)));
            Assert.That((snapshot.Mana, snapshot.MaxMana), Is.EqualTo((0, 100)));
            Assert.That(snapshot.Slots[0].SkillId, Is.EqualTo(new ContentId("battle_cry")));
        }

        /// <summary>A loaded group's.</summary>
        [Test]
        public void FallenHubCharacter_ShowsNoHealth()
        {
            using var stage = new BottomBarStage();
            var entityManager = stage.Sim.EntityManager;
            stage.Sim.Recall(entityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            entityManager.SetComponentEnabled<Fallen>(stage.Hero, true);
            stage.Select();
            Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");

            Read(stage);

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero), "precondition");
            Assert.That((stage.Snapshot.Health, stage.Snapshot.MaxHealth), Is.EqualTo((0, entityManager.StatsInPoints(stage.Hero).MaxHp)));
        }

        [Test]
        public void Read_Mana_FromUnit()
        {
            using var stage = new BottomBarStage();
            Read(stage);
            uint version = stage.Reader.Snapshot.Version;
            stage.Sim.EntityManager.SetComponentData(stage.Hero, new Mana { Current = 40, Fraction = 50 });

            Read(stage);

            Assert.That((stage.Snapshot.Mana, stage.Snapshot.MaxMana), Is.EqualTo((40, 100)));
            Assert.That(stage.Reader.Snapshot.Version, Is.EqualTo(version + 1), "nothing else changed");
        }

        [Test]
        public void Read_Hub_FullMana()
        {
            using var stage = new BottomBarStage();
            var entityManager = stage.Sim.EntityManager;
            stage.Sim.Recall(entityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            stage.Select();
            Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");
            Assert.That(entityManager.HasComponent<Mana>(stage.Hero), Is.False, "precondition: no unit");

            Read(stage);

            Assert.That((stage.Snapshot.Mana, stage.Snapshot.MaxMana), Is.EqualTo((100, 100)));
        }

        /// <summary>A loaded group's.</summary>
        [Test]
        public void Read_Fallen_NoMana()
        {
            using var stage = new BottomBarStage();
            stage.Sim.Recall(stage.Sim.EntityManager.GetComponentData<GroupMember>(stage.Hero).Group);
            stage.Sim.EntityManager.SetComponentEnabled<Fallen>(stage.Hero, true);
            stage.Select();
            Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");

            Read(stage);

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero), "precondition");
            Assert.That((stage.Snapshot.Mana, stage.Snapshot.MaxMana), Is.EqualTo((0, 100)));
        }

        /// <summary>Out in a location, and in the hub.</summary>
        [Test]
        public void Experience_OfTheSelected([Values] bool isInHub)
        {
            using var stage = new BottomBarStage();
            stage.SetXp(stage.Hero, 45);
            if (isInHub)
            {
                stage.Sim.Recall(stage.Sim.EntityManager.GetComponentData<GroupMember>(stage.Hero).Group);
                stage.Select();
                Assert.That(stage.Selection.TrySelect(stage.Hero), Is.True, "precondition");
            }

            Read(stage);

            long needed = stage.Sim.GetSingleton<LevelingRules>().CalculateXpToNextLevel(1);
            Assert.That((stage.Snapshot.Level, stage.Snapshot.Xp, stage.Snapshot.XpToNext), Is.EqualTo((1, 45L, needed)));
        }

        [Test]
        public void SameState_SameVersion_ChangedState_NewVersion()
        {
            using var stage = new BottomBarStage();
            Read(stage);
            uint version = stage.Reader.Snapshot.Version;

            Read(stage);
            Assert.That(stage.Reader.Snapshot.Version, Is.EqualTo(version));

            stage.SetSlot(stage.Hero, 29, skillKey: "battle_cry");
            Read(stage);
            Assert.That(stage.Reader.Snapshot.Version, Is.EqualTo(version + 1));
        }

        /// <summary>The world changes only in ticks, so a frame without one, with the same character selected, walks nothing.</summary>
        [Test]
        public void BottomBarReader_NoNewTick_SkipsWalk()
        {
            using var stage = new BottomBarStage();
            Read(stage);
            var shown = stage.Snapshot;
            uint version = stage.Reader.Snapshot.Version;

            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            ReadOnRealTicks(stage);

            Assert.That(stage.Snapshot.Slots[0].SkillId.IsNone, Is.True, "not shown until the next tick");
            Assert.That(stage.Snapshot, Is.SameAs(shown));
            Assert.That(stage.Reader.Snapshot.Version, Is.EqualTo(version));
        }

        [Test]
        public void BottomBarReader_NewTick_Reads()
        {
            using var stage = new BottomBarStage();
            Read(stage);

            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.Sim.Tick();
            ReadOnRealTicks(stage);

            Assert.That(stage.Snapshot.Slots[0].SkillId, Is.EqualTo(new ContentId("battle_cry")));
        }

        /// <summary>A save made at the tick number shown last: the load must not wait for the next tick, nor for a change in the roster.</summary>
        [Test]
        public void BottomBarReader_AfterLoad_SameTickNumber_Reads()
        {
            using var stage = new BottomBarStage();
            Read(stage);

            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry");
            stage.Load.Finish(true);
            ReadOnRealTicks(stage);

            Assert.That(stage.Snapshot.Slots[0].SkillId, Is.EqualTo(new ContentId("battle_cry")), "the loaded state on the next frame");
        }

        /// <summary>The selection is the player's, not the simulation's: a click shows on the next frame, in a paused game too.</summary>
        [Test]
        public void BottomBarReader_SelectionChanged_NoNewTick_Reads()
        {
            using var stage = new BottomBarStage(heroes: 2);
            Read(stage);
            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Heroes[0]), "precondition");

            Assert.That(stage.Selection.TrySelect(stage.Heroes[1]), Is.True, "precondition");
            ReadOnRealTicks(stage);

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Heroes[1]));
            Assert.That(stage.Snapshot.Slots, Has.Count.EqualTo(BottomBarStage.SlotCount));
        }

        /// <summary>What was owed while the baked content was missing is read when it is back.</summary>
        [Test]
        public void BottomBarReader_ContentBack_NoNewTick_Reads()
        {
            using var stage = new BottomBarStage(heroes: 2);
            Read(stage);
            using var contents = stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            var content = contents.GetSingletonEntity();
            stage.Sim.EntityManager.SetEnabled(content, false);
            Assert.That(stage.Selection.TrySelect(stage.Heroes[1]), Is.True, "precondition");
            ReadOnRealTicks(stage);
            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Heroes[0]), "precondition: kept");

            stage.Sim.EntityManager.SetEnabled(content, true);
            ReadOnRealTicks(stage);

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Heroes[1]));
        }

        [Test]
        public void ContentMissing_KeepsTheLastSnapshot()
        {
            using var stage = new BottomBarStage();
            Read(stage);
            using var content = stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            stage.Sim.EntityManager.SetEnabled(content.GetSingletonEntity(), false);

            Read(stage);

            Assert.That(stage.Snapshot.Character, Is.EqualTo(stage.Hero));
        }

        [Test]
        public void BottomBarReader_NoAllocationSteadyState()
        {
            using var stage = new BottomBarStage();
            stage.Sim.SetControlMode(stage.Hero, ControlMode.Manual);
            stage.Sim.Give(stage.Hero, "rage_potion", 3);
            stage.SetSlot(stage.Hero, 0, skillKey: "battle_cry", isLooped: true);
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            uint now = stage.Sim.CurrentTick;
            SetReady(stage, "battle_cry", now + 100);
            stage.Select();
            using var clocks = stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            var clock = clocks.GetSingletonEntity();
            ReadFrames(stage, clock, now);
            uint version = stage.Reader.Snapshot.Version;

            Assert.That(() => ReadFrames(stage, clock, now), Is.Not.AllocatingGCMemory());

            Assert.That(stage.Reader.Snapshot.Version, Is.GreaterThan(version + 50), "the cooldown kept changing");
        }

        /// <summary>
        /// With levels, toggles and an upgrade (Plan 06 M3, M4 and M6, ToggleContent): a raised looped skill's known level, its
        /// level's cooldown, a switched-on stance and what a working upgrade adds and names are read each frame, without allocation once
        /// warm.
        /// </summary>
        [Test]
        public void BottomBarReader_Levelled_NoAllocationSteadyState()
        {
            var content = new ToggleContent().Create();
            // Under a shipped upgrade's key, so that it also gives a new name.
            const string wideWhirl = "bursting_shot";
            content.Skills.Add(new SkillDefinition { Key = wideWhirl, IsPassive = true, UpgradedSkill = "whirlwind", ExtraAreaRadius = 1f });
            using var stage = new ToggleBar().Create(content);
            stage.Sim.SetControlMode(stage.Hero, ControlMode.Manual);
            stage.Sim.SetKnownLevel(stage.Hero, wideWhirl, 1);
            stage.Sim.SetKnownLevel(stage.Hero, "battle_cry", 3);
            stage.Sim.SwitchToggle(stage.Hero, ToggleContent.Berserker, true);
            stage.Sim.Give(stage.Hero, "rage_potion", 3);
            stage.SetSlot(stage.Hero, 1, itemKey: "rage_potion");
            stage.SetSlot(stage.Hero, 2, skillKey: "battle_cry", isLooped: true);
            uint now = stage.Sim.CurrentTick;
            SetReady(stage, "battle_cry", now + 100);
            stage.Select();
            using var clocks = stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimClock>());
            var clock = clocks.GetSingletonEntity();
            ReadFrames(stage, clock, now);
            Assert.That(stage.Snapshot.Slots[2].SkillLevel, Is.EqualTo(3), "precondition: the known level");
            Assert.That(stage.Snapshot.Slots[0].Toggle, Is.EqualTo(ToggleState.On), "precondition: the stance works");
            Assert.That(stage.Snapshot.User.BonusOf(new ContentId("whirlwind")).IsNone, Is.False, "precondition: the upgrade works");
            Assert.That(stage.Snapshot.User.NameOf(new ContentId("whirlwind"), stage.Assets), Is.EqualTo("Bursting power shot"), "precondition: and names its skill");
            uint version = stage.Reader.Snapshot.Version;

            Assert.That(() => ReadFrames(stage, clock, now), Is.Not.AllocatingGCMemory());

            Assert.That(stage.Reader.Snapshot.Version, Is.GreaterThan(version + 50), "the cooldown kept changing");
        }

        /// <summary>Of the first four slots.</summary>
        private ToggleState[] Toggles(BottomBarStage stage)
        {
            return stage.Snapshot.Slots.Take(4).Select(slot => slot.Toggle).ToArray();
        }

        /// <summary>Of the first three slots.</summary>
        private SkillAvailability[] Looks(BottomBarStage stage)
        {
            return stage.Snapshot.Slots.Take(3).Select(slot => slot.Availability).ToArray();
        }

        /// <summary>100 frames, a tick and some experience each.</summary>
        private void ReadFrames(BottomBarStage stage, Entity clock, uint tick)
        {
            for (uint i = 0; i < 100; i++)
            {
                stage.Sim.EntityManager.SetComponentData(clock, new SimClock { Tick = tick + i });
                stage.SetXp(stage.Hero, i);
                stage.ReadRosterOnNewTick();
                stage.Reader.Read();
            }
        }

        private void Read(BottomBarStage stage)
        {
            stage.Select();
            stage.Reader.Read();
        }

        /// <summary>A frame as in the game: a new tick only if the simulation ticked since the last frame.</summary>
        private void ReadOnRealTicks(BottomBarStage stage)
        {
            stage.SelectOnRealTicks();
            stage.Reader.Read();
        }

        private void SetReady(BottomBarStage stage, string skillKey, uint tick)
        {
            new SkillCooldownEditor(stage.Sim.EntityManager.GetBuffer<SkillCooldown>(stage.Hero)).SetReadyTick(new ContentId(skillKey), tick);
        }

        private int CooldownTicks(BottomBarStage stage, string skillKey)
        {
            ref var content = ref stage.Sim.GetSingleton<ContentDatabase>().Blob.Value;
            var stats = stage.Sim.EntityManager.StatsInPoints(stage.Hero);
            int baseTicks = content.Skills[content.FindSkill(new ContentId(skillKey))].AtLevel(1).CooldownTicks;
            return stage.Sim.GetSingleton<CombatRules>().CalculateCooldownTicks(baseTicks, false, stats.AttackSpeed);
        }

        private SkillAsset Skill(string key, SkillTarget target, bool isPassive = false)
        {
            var skill = ScriptableObject.CreateInstance<SkillAsset>();
            skill.name = key;
            skill.Target = target;
            skill.IsPassive = isPassive;
            return skill;
        }
    }
}
