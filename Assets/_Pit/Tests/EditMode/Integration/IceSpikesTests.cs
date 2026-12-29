using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Integration
{
    /// <summary>
    /// Ice spikes on the shipped content: a buff of 30 seconds whose three spikes leave the mage by themselves, 3 ticks apart, each
    /// back 30 ticks after it left, up to 5 tiles. In the arena the mage stands at the entry (1.5, 1.5), bodies are 0.3 in
    /// radius, the rats have 100 000 health, and nobody decides anything (but for a use by hand): whom an enemy is after is written by the test.
    /// </summary>
    public sealed class IceSpikesTests
    {
        private const string Arena = "arena";
        private const int RatHealth = 100_000;
        /// <summary>3 tiles from the mage, center to center.</summary>
        private readonly float2 _near = new float2(4.5f, 1.5f);

        [Test]
        public void Cast_SpikesFlyAtWhoFightsTheMage()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var rat = SpawnFighting(sim, mage, _near);
            int mana = sim.EntityManager.GetComponentData<Mana>(mage).Current;

            sim.OrderSkill(mage, MageContent.IceSpikes, mage);
            Assert.That(LaunchesOver(sim, 30), Is.Empty, "it is cast for three seconds");

            Assert.That(mana - sim.EntityManager.GetComponentData<Mana>(mage).Current, Is.GreaterThan(0));
            Assert.That(LaunchesOver(sim, 20).Select(launch => (launch.Source, launch.Target)), Is.EqualTo(new[] { (mage, rat), (mage, rat), (mage, rat) }));
        }

        /// <summary>Three leave one after another, and each again once it is back: 3 a cycle of 30 ticks, for the 300 the buff lasts.</summary>
        [Test]
        public void Spikes_LeaveInTurn_BackLater_UntilTheBuffEnds()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            SpawnFighting(sim, mage, _near);
            sim.LandEffect(mage, MageContent.IceSpikesEffect);

            var launches = LaunchesOver(sim, 330).Select(launch => (int)(launch.Tick - sim.CurrentTick) + 330).ToArray();

            Assert.That(launches.Take(7).Select(tick => tick - launches[0]), Is.EqualTo(new[] { 0, 3, 6, 30, 33, 36, 60 }));
            Assert.That(launches, Has.Length.EqualTo(30));
        }

        /// <summary>Each spike takes half the magic attack the mage has as it leaves, at the higher levels of the buff more.</summary>
        [TestCase(1, 50)]
        [TestCase(2, 57)]
        [TestCase(3, 65)]
        public void Damage_ByTheBuffsLevel(int level, int percent)
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            NeverCrits(sim, mage);
            var rat = SpawnFighting(sim, mage, _near);
            sim.SetKnownLevel(mage, MageContent.IceSpikes, level);
            sim.OrderSkill(mage, MageContent.IceSpikes, mage);

            var hits = HitsOver(sim, 45);

            int magicAttack = sim.EntityManager.GetComponentData<FinalStats>(mage).Value.MagicAttack;
            int magicDefense = sim.EntityManager.GetComponentData<FinalStats>(rat).Value.MagicDefense;
            float attack = sim.GetSingleton<CombatRules>().CalculateDamage(0, 0, 1, magicAttack, 100, magicDefense);
            Assert.That(hits.Select(hit => (hit.Target, hit.Source, hit.SkillId)), Is.EqualTo(Enumerable.Repeat((rat, mage, Id(MageContent.IceSpike)), 3)));
            Assert.That(hits.Select(hit => hit.Amount * 100f / attack), Is.All.EqualTo(percent).Within(1f));
        }

        /// <summary>Calm wolves beside the path stay calm; a wolf after another member of the group is an enemy, one after a stranger none.</summary>
        [Test]
        public void CalmWolves_NotWoken_WhoFightsTheGroup_Hit()
        {
            using var sim = NewSim();
            var mage = HireMage(sim);
            var mate = sim.Hire("mate", "warrior");
            sim.SendGroup(sim.CreateGroup(mage, mate), Arena);
            var stranger = sim.Hire("stranger", "warrior");
            sim.SendGroup(sim.CreateGroup(stranger), Arena);
            var wolves = new[] { sim.SpawnEnemy("wolf", Arena, new float2(1.5f, 3f)), sim.SpawnEnemy("wolf", Arena, new float2(3f, 3f)), sim.SpawnEnemy("wolf", Arena, new float2(4.5f, 3f)) };
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            sim.OrderMove(mage, new float2(5.5f, 1.5f));
            Assert.That(LaunchesOver(sim, 40), Is.Empty);

            Follow(sim, wolves[0], stranger);
            Assert.That(LaunchesOver(sim, 40), Is.Empty);

            Follow(sim, wolves[1], mate);
            Assert.That(LaunchesOver(sim, 10).Select(launch => launch.Target).Distinct(), Is.EqualTo(new[] { wolves[1] }));
        }

        /// <summary>Whom the mage's last swing was at, and who fights since, comes before whoever is nearer.</summary>
        [Test]
        public void LastSwingsTarget_First()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var near = SpawnFighting(sim, mage, new float2(3f, 1.5f));
            var chosen = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 5.5f));
            sim.OrderSkill(mage, MageContent.Spark, chosen);
            sim.Tick(32);
            Follow(sim, chosen, mage);
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            Assert.That(LaunchesOver(sim, 20).Select(launch => launch.Target), Is.EqualTo(new[] { chosen, chosen, chosen }));

            // Out of the spikes' reach, it is passed over; back in it, it comes first again.
            sim.Teleport(chosen, new float2(1.5f, 12f));
            Assert.That(LaunchesOver(sim, 30).Select(launch => launch.Target).Distinct(), Is.EqualTo(new[] { near }));
            sim.Teleport(chosen, new float2(1.5f, 5.5f));
            Assert.That(LaunchesOver(sim, 30).Select(launch => launch.Target).Distinct(), Is.EqualTo(new[] { chosen }));

            sim.RequestDamage(chosen, 1_000_000);
            sim.Tick();
            Assert.That(LaunchesOver(sim, 30).Select(launch => launch.Target).Distinct(), Is.EqualTo(new[] { near }));
        }

        /// <summary>An enemy the mage struck that is calm again is left alone, as any other calm one.</summary>
        [Test]
        public void LastSwingsTarget_CalmAgain_LeftAlone()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var struck = sim.SpawnEnemy("rat", Arena, _near);
            sim.OrderSkill(mage, MageContent.Spark, struck);
            sim.Tick(32);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(mage).Target, Is.EqualTo(struck), "precondition");
            Follow(sim, struck, Entity.Null);
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            Assert.That(LaunchesOver(sim, 40), Is.Empty);

            var fighter = SpawnFighting(sim, mage, new float2(1.5f, 6f));
            Assert.That(LaunchesOver(sim, 10).Select(launch => launch.Target), Is.EqualTo(new[] { fighter, fighter, fighter }));
        }

        /// <summary>A dummy fights nobody, so the spikes wait through any number of blows on it.</summary>
        [Test]
        public void LastSwingAtADummy_NothingLaunched()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var dummy = sim.SpawnEnemy("training_dummy", Arena, _near);
            sim.OrderSkill(mage, MageContent.Spark, dummy);
            sim.Tick(12);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(mage).Target, Is.EqualTo(dummy), "precondition");

            sim.LandEffect(mage, MageContent.IceSpikesEffect);

            Assert.That(LaunchesOver(sim, 40), Is.Empty);
        }

        /// <summary>The buff cast on the mage itself is its last swing, so whom it struck before is no longer the first.</summary>
        [Test]
        public void CastAfterASpark_NearestFighter()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var near = SpawnFighting(sim, mage, new float2(3f, 1.5f));
            var struck = SpawnFighting(sim, mage, new float2(1.5f, 5.5f));
            sim.OrderSkill(mage, MageContent.Spark, struck);
            sim.Tick(32);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(mage).Target, Is.EqualTo(struck), "precondition");

            sim.OrderSkill(mage, MageContent.IceSpikes, mage);

            Assert.That(LaunchesOver(sim, 50).Select(launch => launch.Target), Is.EqualTo(new[] { near, near, near }));
        }

        /// <summary>A use aimed at a place names nobody: the calm rat it burst beside is left alone.</summary>
        [Test]
        public void LastSwingAtAPlace_NearestFighter()
        {
            using var sim = NewSim(decisions: true);
            var mage = SendMage(sim);
            sim.Observe(sim.EntityManager.GetComponentData<GroupMember>(mage).Group);
            sim.SetControlMode(mage, ControlMode.Manual);
            var calm = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 4f));
            var fighter = SpawnFighting(sim, mage, new float2(5.5f, 1.5f));
            sim.PutOnBar(mage, 0, MageContent.Fireball);
            sim.Queue(new UseSkillBarSlotRequest { Character = mage, Slot = 0, SkillId = Id(MageContent.Fireball), Aim = new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, new float2(1.5f, 5f)) } });
            sim.Tick(55);
            Assert.That(sim.EntityManager.GetComponentData<Swing>(mage).SkillId, Is.EqualTo(Id(MageContent.Fireball)), "precondition");
            sim.LandEffect(mage, MageContent.IceSpikesEffect);

            Assert.That(LaunchesOver(sim, 20).Select(launch => launch.Target), Is.EqualTo(new[] { fighter, fighter, fighter }));
            Assert.That(sim.EntityManager.Exists(calm), Is.True);
        }

        /// <summary>Behind a wall nobody is a target, and the nearest one in sight is; the spikes wait for one and lose nothing.</summary>
        [Test]
        public void NoClearLine_Waits_ThenAllThree()
        {
            var content = Content();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 4).Select(y => new int2(3, y)));
            using var sim = NewSim(content);
            var mage = SendMage(sim);
            SpawnFighting(sim, mage, new float2(5.2f, 1.5f));
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            Assert.That(LaunchesOver(sim, 40), Is.Empty);

            var seen = SpawnFighting(sim, mage, new float2(1.5f, 6f));
            Assert.That(LaunchesOver(sim, 10).Select(launch => launch.Target), Is.EqualTo(new[] { seen, seen, seen }));
        }

        public enum Busy
        {
            Walks,
            Casts,
            IsStunned,
        }

        [Test]
        public void MageBusy_SpikesGoOn([Values] Busy busy)
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var rat = SpawnFighting(sim, mage, _near);
            switch (busy)
            {
                case Busy.Walks:
                    sim.OrderMove(mage, new float2(1.5f, 4f));
                    break;
                case Busy.Casts:
                    sim.OrderSkill(mage, MageContent.Fireball, rat);
                    break;
                default:
                    sim.LandEffect(mage, "stunned");
                    break;
            }

            sim.LandEffect(mage, MageContent.IceSpikesEffect);

            Assert.That(LaunchesOver(sim, 8), Has.Count.EqualTo(3));
            Assert.That((sim.EntityManager.IsComponentEnabled<MoveIntent>(mage), sim.EntityManager.IsComponentEnabled<Swing>(mage), sim.EntityManager.IsComponentEnabled<Stunned>(mage)), Is.EqualTo((busy == Busy.Walks, busy == Busy.Casts, busy == Busy.IsStunned)), "precondition: busy to the end");
        }

        /// <summary>It ends with the mage's death or its leaving; the spike in the air still hits, a dead mage's for nobody.</summary>
        [Test]
        public void MageDiesOrIsRecalled_NoMoreSpikes([Values] bool isDead)
        {
            using var sim = NewSim();
            var mage = HireMage(sim);
            var mate = sim.Hire("mate", "warrior");
            var group = sim.CreateGroup(mage, mate);
            sim.SendGroup(group, Arena);
            var rat = SpawnFighting(sim, mage, new float2(6f, 1.5f));
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            Assert.That(LaunchesOver(sim, 1), Has.Count.EqualTo(1), "precondition: one in the air");

            if (isDead)
            {
                sim.RequestDamage(mage, 1_000_000);
            }
            else
            {
                sim.Recall(group);
            }

            Assert.That(LaunchesOver(sim, 40), Is.Empty);
            Assert.That(sim.EntityManager.HasBuffer<AwayShot>(mage), Is.False);
            if (isDead)
            {
                Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(PointReads.Hundredths(RatHealth)));
                Assert.That(sim.EntityManager.GetComponentData<LastDamagedBy>(rat).Source, Is.EqualTo(Entity.Null));
            }
        }

        /// <summary>What a spike takes is settled as it leaves: the staff put away in its flight changes only the next one.</summary>
        [Test]
        public void StaffPutAway_InFlight_OldDamage()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            NeverCrits(sim, mage);
            SpawnFighting(sim, mage, new float2(6.5f, 1.5f));
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            Assert.That(LaunchesOver(sim, 1), Has.Count.EqualTo(1), "precondition: one in the air");

            sim.MoveItem(sim.EquipmentOf(mage), default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand), sim.InventoryOf(mage), 0);
            var hits = HitsOver(sim, 15);

            Assert.That(hits, Has.Count.EqualTo(3));
            Assert.That(hits[0].Amount, Is.GreaterThan(hits[1].Amount));
            Assert.That(hits[1].Amount, Is.EqualTo(hits[2].Amount));
        }

        /// <summary>The buff ends while its last spike flies: that one lands, and none follows.</summary>
        [Test]
        public void BuffEnds_SpikeInTheAir_Lands()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(6f, 1.5f));
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            while (sim.EntityManager.GetBuffer<ActiveEffect>(mage)[0].RemainingTicks > 2)
            {
                sim.Tick();
            }

            Follow(sim, rat, mage);
            var launches = new List<Launched>();
            var hits = new List<HitEvent>();
            for (int i = 0; i < 40; i++)
            {
                launches.AddRange(LaunchesOver(sim, 1));
                hits.AddRange(SpikeHits(sim));
            }

            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(mage).IsEmpty, Is.True, "precondition");
            Assert.That((launches.Count, hits.Count), Is.EqualTo((1, 1)));
            Assert.That(sim.EntityManager.GetBuffer<AwayShot>(mage).IsEmpty, Is.True);
        }

        /// <summary>Cast anew while its spikes are away, it brings none back early.</summary>
        [Test]
        public void Refreshed_NoExtraSpikes()
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            SpawnFighting(sim, mage, _near);
            sim.LandEffect(mage, MageContent.IceSpikesEffect);
            Assert.That(LaunchesOver(sim, 8), Has.Count.EqualTo(3), "precondition");

            sim.LandEffect(mage, MageContent.IceSpikesEffect);

            Assert.That(LaunchesOver(sim, 20), Is.Empty);
            Assert.That(LaunchesOver(sim, 12), Has.Count.EqualTo(3));
        }

        /// <summary>
        /// A spike and the mage's own shot may leave in one tick at one enemy: whichever was made first, they land in one order, so
        /// their rolls stay the same.
        /// </summary>
        [Test]
        public void SpikeAndSpark_LeaveTogether_LandInOneOrder([Values] bool isSpikeFirst)
        {
            using var sim = NewSim();
            var mage = SendMage(sim);
            var rat = sim.SpawnEnemy("rat", Arena, _near);
            sim.Tick();
            var skills = new[] { MageContent.IceSpike, MageContent.Spark }.OrderBy(key => Id(key).Value).ToArray();
            var made = new[] { MageContent.IceSpike, MageContent.Spark };
            var entities = sim.EntityManager;
            foreach (string key in isSpikeFirst ? made : made.Reverse())
            {
                var shot = new Projectile
                {
                    Target = rat,
                    TargetId = entities.GetComponentData<PersistentId>(rat).Value,
                    Source = mage,
                    SourceId = entities.GetComponentData<PersistentId>(mage).Value,
                    SkillId = Id(key),
                    Level = 1,
                    SourceStats = entities.GetComponentData<FinalStats>(mage).Value,
                    AttackShare = StatRules.WholeAttack,
                    LaunchTick = sim.CurrentTick,
                };
                new HandMadeShots(entities).Launch(shot, entities.GetComponentData<LocalTransform>(rat).Position, entities.GetSharedComponent<LocationId>(mage));
            }

            sim.Tick();

            Assert.That(sim.Events<HitEvent>().Where(hit => hit.Target == rat).Select(hit => hit.SkillId), Is.EqualTo(skills.Select(Id)));
        }

        private struct Launched
        {
            public uint Tick;
            public Entity Source;
            public Entity Target;
        }

        private ContentDefinitions Content()
        {
            return new ShippedContent().CreateOnTestMaps(RatHealth);
        }

        private SimTestWorld NewSim(ContentDefinitions? content = null, bool decisions = false)
        {
            return new SimTestWorld(content ?? Content(), decisions: decisions, enemyDecisions: false);
        }

        /// <summary>A mage that knows the skill, after the starter class a new game asks for first.</summary>
        private Entity HireMage(SimTestWorld sim)
        {
            var mage = sim.HireAfterStarter("mage", MageContent.Mage);
            sim.SetKnownLevel(mage, MageContent.IceSpikes, 1);
            return mage;
        }

        private Entity SendMage(SimTestWorld sim)
        {
            var mage = HireMage(sim);
            sim.SendGroup(sim.CreateGroup(mage), Arena);
            return mage;
        }

        /// <summary>A rat that is after the unit and stands still.</summary>
        private Entity SpawnFighting(SimTestWorld sim, Entity target, float2 place)
        {
            var rat = sim.SpawnEnemy("rat", Arena, place);
            Follow(sim, rat, target);
            return rat;
        }

        private void Follow(SimTestWorld sim, Entity enemy, Entity target)
        {
            sim.EntityManager.SetComponentData(enemy, new EnemyTarget { Value = target });
        }

        private void NeverCrits(SimTestWorld sim, Entity unit)
        {
            sim.AddModifier(unit, StatType.MagicCritChance, -1000);
            sim.Tick();
        }

        /// <summary>The spikes that leave in this many ticks, in their order.</summary>
        private List<Launched> LaunchesOver(SimTestWorld sim, int ticks)
        {
            var launches = new List<Launched>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                launches.AddRange(sim.Projectiles().Select(entity => sim.EntityManager.GetComponentData<Projectile>(entity))
                    .Where(flying => flying.SkillId == Id(MageContent.IceSpike) && flying.LaunchTick == sim.CurrentTick)
                    .Select(flying => new Launched { Tick = flying.LaunchTick, Source = flying.Source, Target = flying.Target }));
            }

            return launches;
        }

        private List<HitEvent> HitsOver(SimTestWorld sim, int ticks)
        {
            var hits = new List<HitEvent>();
            for (int i = 0; i < ticks; i++)
            {
                sim.Tick();
                hits.AddRange(SpikeHits(sim));
            }

            return hits;
        }

        private IEnumerable<HitEvent> SpikeHits(SimTestWorld sim)
        {
            return sim.Events<HitEvent>().Where(hit => hit.SkillId == Id(MageContent.IceSpike));
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }
    }
}
