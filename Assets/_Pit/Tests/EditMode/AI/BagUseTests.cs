using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Effects;
using Pit.Sim.Roster;
using Pit.Sim.Skills;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A consumable used by hand from the bag (UseBagItemRequest): by the rules of a slot's (HandUseTests), with no slot. The hero
    /// arrives in the arena on manual control, in the watched group, with an empty skill bar; enemies don't decide.
    /// </summary>
    public sealed class BagUseTests
    {
        private const int Slot = 1;
        private const int SwingTicks = 6;
        private const string Potion = "rage_potion";
        private const string Drink = "drink_rage";
        private const string OtherPotion = "heal_potion";

        /// <summary>Why the hero doesn't use the potion it holds.</summary>
        public enum Refused
        {
            OnAutobattle = 0,
            InTheHub = 10,
            Unwatched = 20,
            Dead = 30,
            Stunned = 40,
            CoolingDown = 50,
        }

        [Test]
        public void NotOnTheBar_Used_OneSpent([Values] bool isLocked)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Put(sim.InventoryOf(hero), 2, Potion, 3);
            if (isLocked)
            {
                sim.SetItemLock(sim.InventoryOf(hero), 2, true);
            }

            Use(sim, hero, Potion);
            sim.Tick();

            AssertUsedNow(sim, hero, Drink);
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(2));
            Assert.That(sim.RejectionReasons(), Is.Empty);
            Assert.That(OrderOf(sim, hero).HasUse, Is.False, "used once");
            Assert.That(sim.CountEntitiesWith<UseBagItemRequest>(), Is.Zero, "handled");
        }

        [TestCase(Refused.OnAutobattle, "Character is not under manual control.")]
        [TestCase(Refused.InTheHub, "Character is not in a location.")]
        [TestCase(Refused.Unwatched, "Character's group is not observed.")]
        [TestCase(Refused.Dead, "Character is dead.")]
        [TestCase(Refused.Stunned, "Stunned.")]
        [TestCase(Refused.CoolingDown, "Not ready yet.")]
        public void CantUseNow_Refused_NothingSpent(Refused why, string reason)
        {
            using var sim = BagWorld();
            var hero = why == Refused.InTheHub ? sim.Hire("hero", "warrior") : Hero(sim);
            sim.Give(hero, Potion, 1);
            Hinder(sim, hero, why);

            Use(sim, hero, Potion);
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(1));
        }

        /// <summary>None left is said before the cooldown, which waiting would cure.</summary>
        [Test]
        public void NoneHeld_Refused([Values] bool isCooling)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            if (isCooling)
            {
                SetCooling(sim, hero, 100);
            }

            Use(sim, hero, Potion);
            sim.Tick();

            AssertRefused(sim, hero, "None left.");
        }

        /// <summary>Held or not: gear, an item the content doesn't know, no item at all.</summary>
        [TestCase("iron_sword")]
        [TestCase("weapon_scroll")]
        [TestCase("no_such_item")]
        [TestCase("")]
        public void NoConsumable_Refused(string item)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            var id = item.Length > 0 ? new ContentId(item) : default;
            if (item.Length > 0)
            {
                sim.Put(sim.InventoryOf(hero), 0, item, 1);
            }

            sim.Queue(new UseBagItemRequest { Character = hero, ItemId = id });
            sim.Tick();

            AssertRefused(sim, hero, "Only a consumable can be used from the bag.");
        }

        [Test]
        public void NoSuchCharacter_Refused([Values] bool isDestroyed)
        {
            using var sim = BagWorld();
            Hero(sim);
            var nobody = Entity.Null;
            if (isDestroyed)
            {
                nobody = sim.EntityManager.CreateEntity();
                sim.EntityManager.DestroyEntity(nobody);
            }

            Use(sim, nobody, Potion);
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Character is not in a location." }));
        }

        [Test]
        public void TwiceSameTick_OnceUsed_NoMessage()
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Give(hero, Potion, 3);

            Use(sim, hero, Potion);
            Use(sim, hero, Potion);
            sim.Tick();

            AssertUsedNow(sim, hero, Drink);
            Assert.That(sim.RejectionReasons(), Is.Empty);
            sim.Tick(40);
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(2), "one potion, also once the cooldown is over");
        }

        /// <summary>The item has one cooldown, wherever it is used from.</summary>
        [Test]
        public void TickAfterAUse_Refused([Values] bool isFirstFromSlot)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Give(hero, Potion, 3);
            PutOnBar(sim, hero, Potion);
            if (isFirstFromSlot)
            {
                UseSlot(sim, hero, Potion);
            }
            else
            {
                Use(sim, hero, Potion);
            }

            sim.Tick();
            AssertUsedNow(sim, hero, Drink);

            Use(sim, hero, Potion);
            sim.Tick();

            AssertRefused(sim, hero, "Not ready yet.");
            sim.Tick(40);
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(2));
        }

        /// <summary>A second click while the first one's use waits replaces it: one is drunk.</summary>
        [Test]
        public void Swinging_Waits_AlsoClickedAgain_OneDrunkAfter()
        {
            var content = new TestContent().Create();
            content.Skills.Find(skill => skill.Key == "battle_cry").ImpactTicks = SwingTicks;
            using var sim = BagWorld(content);
            var hero = Hero(sim);
            sim.Give(hero, Potion, 3);
            uint landed = StartSwing(sim, hero);

            Use(sim, hero, Potion);
            sim.Tick();
            Use(sim, hero, Potion);
            sim.Tick();
            Assert.That((OrderOf(sim, hero).HasUse, sim.CountOf(hero, Potion)), Is.EqualTo((true, 3)), "it waits");
            while (sim.CurrentTick < landed)
            {
                sim.Tick();
            }

            AssertUsedNow(sim, hero, Drink);
            sim.Tick(40);
            Assert.That(sim.CountOf(hero, Potion), Is.EqualTo(2));
        }

        [Test]
        public void BesideAMoveOrder_UsedAtOnce_AndWalksOn()
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Give(hero, Potion, 1);
            sim.OrderManualMove(hero, new float2(1.5f, 4.5f));

            Use(sim, hero, Potion);
            sim.Tick();

            AssertUsedNow(sim, hero, Drink);
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Move));
            sim.Tick(40);
            Assert.That(sim.LocalPosition(hero).y, Is.GreaterThan(4.2f));
        }

        /// <summary>The slots come first, whatever the order of the clicks, so the bag's is the one refused.</summary>
        [Test]
        public void SlotAndBag_SameTick_SlotUsed([Values] bool isBagFirst)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Give(hero, Potion, 1);
            sim.Give(hero, OtherPotion, 1);
            PutOnBar(sim, hero, Potion);
            if (isBagFirst)
            {
                Use(sim, hero, OtherPotion);
            }

            UseSlot(sim, hero, Potion);
            if (!isBagFirst)
            {
                Use(sim, hero, OtherPotion);
            }

            sim.Tick();

            AssertUsedNow(sim, hero, Drink);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
            sim.Tick(5);
            Assert.That((sim.CountOf(hero, Potion), sim.CountOf(hero, OtherPotion)), Is.EqualTo((0, 1)));
        }

        /// <summary>A slot's use that is refused takes nothing from the bag's.</summary>
        [Test]
        public void SlotRefused_SameTick_BagUsed()
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Give(hero, Potion, 1);
            PutOnBar(sim, hero, OtherPotion);

            UseSlot(sim, hero, OtherPotion);
            Use(sim, hero, Potion);
            sim.Tick();

            AssertUsedNow(sim, hero, Drink);
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "None left." }));
        }

        [Test]
        public void TwoItems_SameTick_TheSameOneUsed_WhateverTheClicksOrder()
        {
            Assert.That(UsedOfTwo(Potion, OtherPotion), Is.EqualTo(UsedOfTwo(OtherPotion, Potion)));
        }

        /// <summary>The named body, by one scroll; with nobody named it raises nobody.</summary>
        [Test]
        public void Scroll_RaisesTheNamedBody([Values] bool isNamed)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            var friend = sim.FindCharacter("friend");
            sim.Give(hero, ReviveContent.Scroll, 2);
            sim.Teleport(friend, new float2(2.5f, 1.5f));
            sim.RequestDamage(friend, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(friend), Is.True, "precondition");

            Use(sim, hero, ReviveContent.Scroll, isNamed ? new SkillAim { Kind = AimKind.Unit, Unit = friend } : default);
            sim.Tick();

            if (isNamed)
            {
                AssertUsedNow(sim, hero, ReviveContent.ReadScroll);
                Assert.That((SwingOf(sim, hero).Target, sim.CountOf(hero, ReviveContent.Scroll)), Is.EqualTo((friend, 1)));
            }
            else
            {
                AssertRefused(sim, hero, "Nobody to raise here.");
                Assert.That(sim.CountOf(hero, ReviveContent.Scroll), Is.EqualTo(2));
            }
        }

        private ContentId UsedOfTwo(string first, string second)
        {
            using var sim = BagWorld();
            var hero = Hero(sim);
            sim.Give(hero, first, 1);
            sim.Give(hero, second, 1);

            Use(sim, hero, first);
            Use(sim, hero, second);
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
            Assert.That(SwingOf(sim, hero).StartTick, Is.EqualTo(sim.CurrentTick), "one is used");
            return SwingOf(sim, hero).SkillId;
        }

        /// <summary>The stun's and the scroll's content is in it too.</summary>
        private SimTestWorld BagWorld(ContentDefinitions? content = null)
        {
            return new SimTestWorld(new StunContent().Add(new ReviveContent().Add(content ?? new TestContent().Create())), enemyDecisions: false);
        }

        /// <summary>The hero and a friend, so that the group lives on when one of them dies.</summary>
        private Entity Hero(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            var members = new[] { hero, sim.Hire("friend", "warrior") };
            var group = sim.CreateGroup(members);
            foreach (var member in members)
            {
                sim.SetAutoAttack(member, false);
                sim.SetControlMode(member, ControlMode.Manual);
                var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(member);
                for (int slot = 0; slot < bar.Length; slot++)
                {
                    bar[slot] = default;
                }
            }

            sim.Observe(group);
            sim.SendGroup(group, "arena");
            return hero;
        }

        private void Hinder(SimTestWorld sim, Entity hero, Refused why)
        {
            switch (why)
            {
                case Refused.OnAutobattle:
                    sim.SetControlMode(hero, ControlMode.Auto);
                    break;
                case Refused.Unwatched:
                    sim.Observe(Entity.Null);
                    break;
                case Refused.Dead:
                    sim.RequestDamage(hero, 100000);
                    sim.Tick();
                    break;
                case Refused.Stunned:
                    sim.LandEffect(hero, StunContent.Stunned);
                    break;
                case Refused.CoolingDown:
                    SetCooling(sim, hero, 100);
                    break;
            }
        }

        private void SetCooling(SimTestWorld sim, Entity hero, uint ticks)
        {
            new SkillCooldownEditor(sim.EntityManager.GetBuffer<SkillCooldown>(hero)).SetReadyTick(new ContentId(Drink), sim.CurrentTick + ticks);
        }

        private void Use(SimTestWorld sim, Entity character, string item, SkillAim aim = default)
        {
            sim.Queue(new UseBagItemRequest { Character = character, ItemId = new ContentId(item), Aim = aim });
        }

        private void PutOnBar(SimTestWorld sim, Entity hero, string item)
        {
            sim.EntityManager.GetBuffer<SkillBarSlot>(hero).ElementAt(Slot) = new SkillBarSlot { ItemId = new ContentId(item) };
        }

        private void UseSlot(SimTestWorld sim, Entity hero, string item)
        {
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = Slot, ItemId = new ContentId(item) });
        }

        /// <summary>A battle cry that takes <see cref="SwingTicks"/>; returns the first tick the hero can act in after it.</summary>
        private uint StartSwing(SimTestWorld sim, Entity hero)
        {
            var cry = new ContentId("battle_cry");
            sim.EntityManager.GetBuffer<SkillBarSlot>(hero).ElementAt(0) = new SkillBarSlot { SkillId = cry };
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = 0, SkillId = cry });
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");
            return SwingOf(sim, hero).ImpactTick + 1;
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(hero);
        }

        private Swing SwingOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Swing>(hero);
        }

        private void AssertUsedNow(SimTestWorld sim, Entity hero, string skill)
        {
            var swing = SwingOf(sim, hero);
            Assert.That((swing.SkillId, swing.StartTick), Is.EqualTo((new ContentId(skill), sim.CurrentTick)), $"refusals: {string.Join(" ", sim.RejectionReasons())}");
        }

        private void AssertRefused(SimTestWorld sim, Entity hero, string reason)
        {
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That(OrderOf(sim, hero).HasUse, Is.False);
        }
    }
}
