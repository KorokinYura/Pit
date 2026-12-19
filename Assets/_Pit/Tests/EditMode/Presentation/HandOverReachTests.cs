using NUnit.Framework;
using Pit.Presentation.Roster;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// HandOverReach answers as ItemCommandSystem decides: every answer is checked, then the move is sent and the
    /// simulation must take it exactly when the answer was Allowed.
    /// </summary>
    public sealed class HandOverReachTests
    {
        private SimTestWorld _sim = null!;
        private HandOverReach _reach = null!;

        [SetUp]
        public void SetUp()
        {
            _sim = new SimTestWorld(decisions: false);
            try
            {
                _reach = new HandOverReach(_sim.World, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            }
            catch
            {
                // NUnit skips the tear-down of a set-up that throws.
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _sim?.Dispose();
        }

        [Test]
        public void BothAliveInOneLocation_NearAllowed_FarTooFar()
        {
            var giver = _sim.Hire("a", "warrior");
            var taker = _sim.Hire("b", "warrior");
            _sim.SendGroup(_sim.CreateGroup(giver, taker), "arena");
            Place(giver, 2f);
            Place(taker, 4f);
            _sim.Put(_sim.InventoryOf(giver), 0, "rat_tail", 1);
            _sim.Equip(giver, "rusty_sword", 0);

            AssertAgrees(_sim.InventoryOf(giver), taker, HandOver.Allowed);
            AssertAgrees(_sim.EquipmentOf(giver), taker, HandOver.Allowed);

            _sim.Put(_sim.InventoryOf(giver), 0, "rat_tail", 1);
            Place(taker, 6f);
            AssertAgrees(_sim.InventoryOf(giver), taker, HandOver.TooFar);
        }

        [Test]
        public void GiverInAnotherLocation_NotHere()
        {
            var giver = _sim.Hire("a", "warrior");
            var taker = _sim.Hire("b", "warrior");
            _sim.SendGroup(_sim.CreateGroup(giver), "field");
            _sim.SendGroup(_sim.CreateGroup(taker), "arena");
            Place(giver, 2f);
            Place(taker, 2f);
            _sim.Put(_sim.InventoryOf(giver), 0, "rat_tail", 1);

            AssertAgrees(_sim.InventoryOf(giver), taker, HandOver.NotHere);
        }

        [Test]
        public void DeadGiverInLocation_NotHere()
        {
            var dead = _sim.CreateDeadMember();
            var taker = _sim.FindCharacter("b");
            _sim.Put(_sim.InventoryOf(dead), 0, "rat_tail", 1);

            AssertAgrees(_sim.InventoryOf(dead), taker, HandOver.NotHere);
        }

        [Test]
        public void HubGiver_NotHere()
        {
            var taker = _sim.HireInArena();
            var giver = _sim.Hire("b", "warrior");
            _sim.Put(_sim.InventoryOf(giver), 0, "rat_tail", 1);

            AssertAgrees(_sim.InventoryOf(giver), taker, HandOver.NotHere);
        }

        [Test]
        public void StashGiver_NotHere()
        {
            var taker = _sim.HireInArena();
            _sim.Give(_sim.Stash, "rat_tail", 1);

            AssertAgrees(_sim.InventoryOf(_sim.Stash), taker, HandOver.NotHere);
        }

        /// <summary>The hub's rule: from anyone alive wherever it is, never from a fallen character.</summary>
        [Test]
        public void HubTaker_LivingGiverAllowed_FallenGiverNotHere()
        {
            var dead = _sim.CreateDeadMember();
            var living = _sim.FindCharacter("b");
            var taker = _sim.Hire("c", "warrior");
            _sim.Put(_sim.InventoryOf(living), 0, "rat_tail", 1);
            _sim.Put(_sim.InventoryOf(dead), 0, "rat_tail", 1);

            AssertAgrees(_sim.InventoryOf(living), taker, HandOver.Allowed);
            AssertAgrees(_sim.InventoryOf(dead), taker, HandOver.NotHere);
        }

        /// <summary>Nothing goes to a fallen character, in the hub too.</summary>
        [Test]
        public void HubTaker_Fallen_NotHere()
        {
            var taker = _sim.Hire("a", "warrior");
            var giver = _sim.Hire("b", "warrior");
            _sim.Put(_sim.InventoryOf(giver), 0, "rat_tail", 1);
            _sim.EntityManager.SetComponentEnabled<Fallen>(taker, true);

            AssertAgrees(_sim.InventoryOf(giver), taker, HandOver.NotHere);
        }

        /// <summary>
        /// The one answer that is not the simulation's: its ItemContainers.IsInHub takes a missing group for the hub. No
        /// system leaves a member of a group that is gone (DisbandGroupSystem, MoveMemberSystem), so no move is sent here.
        /// </summary>
        [Test]
        public void TakerOfDestroyedGroup_NotHere()
        {
            var giver = _sim.Hire("a", "warrior");
            var taker = _sim.Hire("b", "warrior");
            var group = _sim.CreateGroup(taker);
            Assert.That(_reach.Check(giver, ContainerKind.Inventory, taker), Is.EqualTo(HandOver.Allowed), "precondition: its group in the hub");

            _sim.EntityManager.DestroyEntity(group);

            Assert.That(_reach.Check(giver, ContainerKind.Inventory, taker), Is.EqualTo(HandOver.NotHere));
        }

        /// <summary>A subscene re-bake leaves no SimConfig for a moment: nothing is handed over.</summary>
        [Test]
        public void NoSimConfig_NotHere()
        {
            var giver = _sim.Hire("a", "warrior");
            var taker = _sim.Hire("b", "warrior");
            _sim.SendGroup(_sim.CreateGroup(giver, taker), "arena");
            Place(giver, 2f);
            Place(taker, 4f);
            Assert.That(_reach.Check(giver, ContainerKind.Inventory, taker), Is.EqualTo(HandOver.Allowed), "with the config");

            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<SimConfig>());
            _sim.EntityManager.RemoveComponent<SimConfig>(query.GetSingletonEntity());

            Assert.That(_reach.Check(giver, ContainerKind.Inventory, taker), Is.EqualTo(HandOver.NotHere));
        }

        /// <summary>Asserts the answer, then sends the move of slot 0 into the taker's bag and checks the simulation agrees.</summary>
        private void AssertAgrees(ItemContainerRef from, Entity taker, HandOver expected)
        {
            Assert.That(_reach.Check(from.Owner, from.Kind, taker), Is.EqualTo(expected), "the reach's answer");

            _sim.MoveItem(from, 0, _sim.InventoryOf(taker), -1);

            Assert.That(_sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(expected == HandOver.Allowed ? 0 : 1), "the simulation agrees");
        }

        /// <summary>A body of radius 0.5 on one row at a whole local x, so edge distances are exact.</summary>
        private void Place(Entity unit, float x)
        {
            _sim.EntityManager.SetComponentData(unit, new BodyRadius { Value = 0.5f });
            _sim.Teleport(unit, new float2(x, 5f));
        }
    }
}
