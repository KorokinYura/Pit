using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Combat;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A skill-bar slot used by hand with an aim (Plan 06 M6): a place for a cone (sweep) and an area around a point (blast,
    /// and shoot, which bursts here: the fireball), an enemy for a plain skill (bolt). The hero stands in the middle of the
    /// arena on manual control in the watched group; enemies don't decide. Every rat stands out of the reach of its slash.
    /// </summary>
    public sealed class AimedUseTests : AreaHitFixture
    {
        private const string Sweep = AreaContent.Sweep;
        private const string Blast = AreaContent.Blast;
        private const string Fireball = ShootContent.Shoot;
        /// <summary>A melee blow at one enemy within BoltRange.</summary>
        private const string Bolt = "bolt";
        private const string SlowCry = "battle_cry";
        private const int Slot = 1;
        private const int CrySlot = 2;
        private const int CryTicks = 6;
        private const int Cost = 8;
        private const int HitInterval = 3;
        private const int WindUpTicks = 3;
        private const int Lethal = 1_000_000;
        private const float FireballRange = 4f;
        private const float BoltRange = 3f;

        [Test]
        public void Cone_AtPlace_TurnsThere()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var rats = Rats(sim, At(0f, 1.3f), At(90f, 1.8f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, At(90f, 4f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            AssertArea(sim, hero, Sweep, hero, new float2(0f, 1f));
            Assert.That((Lost(sim, rats[0]), Lost(sim, rats[1])), Is.EqualTo((0, Damage)), "not toward the nearest");
        }

        [Test]
        public void Cone_EmptyGround_Spent()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(180f, 1f)));
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            AssertSpent(sim, hero, Sweep, mana);
            AssertArea(sim, hero, Sweep, hero, new float2(-1f, 0f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "over");
        }

        [Test]
        public void Cone_PlaceOnUser_NoNaN()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var rat = Rats(sim, At(0f, 1.5f))[0];
            sim.Tick();

            Press(sim, hero, new SkillAim { Kind = AimKind.Place, Place = sim.EntityManager.GetComponentData<LocalTransform>(hero).Position.xy });
            sim.Tick();

            AssertUsedNow(sim, hero, Sweep);
            Assert.That(SwingOf(sim, hero).Direction, Is.EqualTo(new float2(1f, 0f)));
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        [Test]
        public void Blast_AtPlace_StrikesThere()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Blast);
            var place = At(0f, 2.5f);
            var rats = Rats(sim, At(180f, 1.5f), place + new float2(0f, 1.2f), place + new float2(0f, -1.4f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();

            AssertUsedNow(sim, hero, Blast);
            AssertLandedAt(sim, hero, Blast, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, 0 }));
        }

        /// <summary>The area is seen on empty ground too.</summary>
        [Test]
        public void Blast_EmptyGround_SpentAndShown()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Blast);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(0f, 2f)));
            sim.Tick();

            AssertSpent(sim, hero, Blast, mana);
            AssertLandedAt(sim, hero, Blast, At(0f, 2f));
        }

        /// <summary>A second hit lands at the same place, on whoever is there then.</summary>
        [Test]
        public void Blast_SecondHit_SamePlace()
        {
            using var sim = AimWorld(TwoHits(Blast));
            var hero = Aimer(sim, Blast);
            var place = At(0f, 2.5f);
            var rats = Rats(sim, place, At(180f, 2.5f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            sim.Teleport(rats[0], At(90f, 3f));
            sim.Teleport(rats[1], place);
            sim.Tick(HitInterval);

            AssertLandedAt(sim, hero, Blast, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage }));
        }

        [Test]
        public void Blast_FirstHitOnNobody_NoSecond()
        {
            using var sim = AimWorld(TwoHits(Blast));
            var hero = Aimer(sim, Blast);

            Press(sim, hero, PlaceAim(sim, At(0f, 2.5f)));
            sim.Tick();

            AssertLandedAt(sim, hero, Blast, At(0f, 2.5f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False);
        }

        [Test]
        public void Fireball_AtPlace_BurstsThere()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            var place = At(0f, 3f);
            var rats = Rats(sim, At(180f, 2f), place + new float2(0f, 1.2f), place + new float2(0f, -1.4f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, Fireball);
            Assert.That(SwingOf(sim, hero).Direction, Is.EqualTo(new float2(1f, 0f)), "it faces the place");
            Assert.That(Areas(sim), Is.Empty, "still in the air");
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, Fireball, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, 0 }));
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>The edge is the shot's: a tile of ShotRange moves it a tile out.</summary>
        [Test]
        public void Fireball_PastRange_BurstsAtEdge([Values] bool hasBonus)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            if (hasBonus)
            {
                sim.AddModifier(hero, StatType.ShotRange, 10);
                sim.Tick();
            }

            Press(sim, hero, PlaceAim(sim, At(180f, 20f)));
            sim.Tick();
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, Fireball, At(180f, hasBonus ? FireballRange + 1f : FireballRange));
        }

        /// <summary>A rat in the open doesn't take the shot instead.</summary>
        [Test]
        public void Fireball_BehindWall_Refused_NothingSpent()
        {
            var content = AimSkills();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Fireball);
            Rats(sim, At(180f, 2f));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(0f, 3f)));
            sim.Tick();

            AssertRefused(sim, hero, "No clear shot.");
            AssertNothingSpent(sim, hero, Fireball, mana);
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        [Test]
        public void Fireball_NoEnemyNear_Thrown()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PlaceAim(sim, At(90f, 2f)));
            sim.Tick();

            AssertSpent(sim, hero, Fireball, mana);
            var shot = OnlyProjectile(sim);
            Assert.That((shot.Target, shot.TargetId), Is.EqualTo((Entity.Null, 0ul)));
            Assert.That(math.distance(shot.TargetPlace, sim.ToWorld(Arena, At(90f, 2f))), Is.LessThan(0.01f));
        }

        /// <summary>The place waits as it was clicked and is cut to the range from where the hero stands once its swing is over.</summary>
        [Test]
        public void Fireball_WaitsForSwing_ClampedFromNewSpot()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Fireball);
            StartSwing(sim, hero);
            Press(sim, hero, PlaceAim(sim, At(0f, 20f)));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Kind, Is.EqualTo(AimKind.Place), "precondition: it waits");

            sim.Teleport(hero, At(180f, 2f));
            TickUntilUsed(sim, hero, Fireball);

            Assert.That(math.distance(OnlyProjectile(sim).TargetPlace, sim.ToWorld(Arena, At(0f, 2f))), Is.LessThan(0.01f));
            Assert.That(OrderOf(sim, hero).UseAim.Kind, Is.EqualTo(AimKind.None), "nothing waits");
        }

        [Test]
        public void Fireball_TwoHits_BothThrown()
        {
            using var sim = AimWorld(TwoHits(Fireball));
            var hero = Aimer(sim, Fireball);

            Press(sim, hero, PlaceAim(sim, At(0f, FireballRange)));
            sim.Tick();
            Assert.That(sim.Projectiles(), Has.Length.EqualTo(1));
            sim.Tick(HitInterval);

            var places = sim.Projectiles().Select(shot => sim.EntityManager.GetComponentData<Projectile>(shot).TargetPlace).ToArray();
            Assert.That(places, Has.Length.EqualTo(2), "the first is still in the air");
            Assert.That(places[0], Is.EqualTo(places[1]));
        }

        /// <summary>Upgrades count for a use at a place too: the wider area and one more hit, both around the same place.</summary>
        [Test]
        public void AtPlace_Upgraded_WiderAndOnceMore([Values(Blast, Fireball)] string skill)
        {
            const string upgrade = "wider";
            var content = AimSkills();
            Skill(content, skill).HitIntervalTicks = HitInterval;
            content.Skills.Add(new SkillDefinition { Key = upgrade, IsPassive = true, UpgradedSkill = skill, ExtraHits = 1, ExtraAreaRadius = 0.5f });
            using var sim = AimWorld(content);
            var hero = Aimer(sim, skill);
            sim.SetKnownLevel(hero, upgrade, 1);
            var place = At(0f, 2.5f);
            // The skill alone reaches centers within 1.3 of the place, the upgraded one within 1.8.
            var rats = Rats(sim, place + new float2(0f, 1.6f), place + new float2(0f, -2f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, skill);
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, skill, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 0 }));

            sim.Tick();
            TickUntilLanded(sim);
            AssertLandedAt(sim, hero, skill, place);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 2 * Damage, 0 }));
        }

        /// <summary>The place is fixed when the swing starts: the hero, moved out of range before the impact, still strikes there.</summary>
        [Test]
        public void MovedDuringWindUp_LandsAtSamePlace([Values(Blast, Fireball)] string skill)
        {
            using var sim = AimWorld(WindUp(skill));
            var hero = Aimer(sim, skill);
            var place = At(0f, 2.5f);

            Press(sim, hero, PlaceAim(sim, place));
            sim.Tick();
            AssertUsedNow(sim, hero, skill);
            Assert.That((Areas(sim).Length, sim.Projectiles().Length), Is.EqualTo((0, 0)), "precondition: still winding up");
            sim.Teleport(hero, At(180f, 3f));
            TickUntilLanded(sim);

            AssertLandedAt(sim, hero, skill, place);
        }

        [Test]
        public void MoveOrderDuringWindUp_NothingLands([Values(Sweep, Blast, Fireball)] string skill)
        {
            using var sim = AimWorld(WindUp(skill));
            var hero = Aimer(sim, skill);

            Press(sim, hero, PlaceAim(sim, At(0f, 2.5f)));
            sim.Tick();
            AssertUsedNow(sim, hero, skill);
            sim.OrderManualMove(hero, At(180f, 2f));
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "called off");
            for (int i = 0; i < 2 * WindUpTicks; i++)
            {
                Assert.That((Areas(sim).Length, sim.Projectiles().Length), Is.EqualTo((0, 0)), $"{i} ticks after the order");
                sim.Tick();
            }
        }

        [Test]
        public void Unit_InReach_TakesIt_OverAttackOrder([Values] bool isPreferred)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(120f, 2f), At(240f, 2.5f));
            sim.Tick();

            sim.Queue(new ManualAttackRequest { Character = hero, Target = rats[1] });
            Press(sim, hero, isPreferred ? PreferredAim(rats[2]) : UnitAim(rats[2]));
            sim.Tick();

            AssertUsedOn(sim, hero, Bolt, rats[2]);
            Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(rats[1]), "the order stays");
        }

        /// <summary>A named enemy is binding: out of reach it gives way neither to the attack order's target nor to the nearest.</summary>
        [Test]
        public void Unit_OutOfReach_Refused([Values] bool isAttackOrdered)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(120f, 2f), At(240f, 4.2f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            if (isAttackOrdered)
            {
                sim.Queue(new ManualAttackRequest { Character = hero, Target = rats[1] });
            }

            Press(sim, hero, UnitAim(rats[2]));
            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "Out of range.");
            Assert.That(OrderOf(sim, hero).Target, Is.EqualTo(isAttackOrdered ? rats[1] : Entity.Null), "the order stays");
        }

        /// <summary>A shot at a named enemy asks for a clear line too, and out of range that is the reason.</summary>
        [TestCase(3f, "No clear shot.")]
        [TestCase(4.1f, "Out of range.")]
        public void Unit_BehindWall_Refused(float distance, string reason)
        {
            var content = AimSkills();
            Skill(content, Fireball).AreaRadius = 0f;
            Skill(content, Fireball).Range = 3f;
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Fireball);
            // To the left in the open, to the right behind the wall.
            var rats = Rats(sim, At(180f, 3f), At(0f, distance));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, UnitAim(rats[1]));
            sim.Tick();

            AssertNamedRefused(sim, hero, Fireball, mana, reason);
            Assert.That(sim.Projectiles(), Is.Empty);
        }

        /// <summary>The use waits for a swing; the named enemy dies, walks off or steps behind a wall meanwhile.</summary>
        [TestCase("dies", "No enemy there.")]
        [TestCase("walks off", "Out of range.")]
        [TestCase("hides", "No clear shot.")]
        public void Unit_LostMeanwhile_Refused(string change, string reason)
        {
            var content = AimSkills();
            Skill(content, Fireball).AreaRadius = 0f;
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Fireball);
            var rats = Rats(sim, At(180f, 2f), At(120f, 1.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);
            StartSwing(sim, hero);
            Press(sim, hero, UnitAim(rats[1]));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Unit, Is.EqualTo(rats[1]), "precondition: it waits");

            Lose(sim, rats[1], change);
            for (int i = 0; i < 2 * CryTicks && OrderOf(sim, hero).HasUse; i++)
            {
                sim.Tick();
            }

            AssertNamedRefused(sim, hero, Fireball, mana, reason);
        }

        /// <summary>An enemy only preferred (a second press of the key), lost in the same ways, gives way to the usual target.</summary>
        [Test]
        public void PreferredUnit_LostMeanwhile_UsualTargetTaken([Values("dies", "walks off", "hides")] string change, [Values] bool isAttackOrdered)
        {
            var content = AimSkills();
            Skill(content, Fireball).AreaRadius = 0f;
            content.Locations.Find(location => location.Key == Arena).BlockedCells.Add(new int2(7, 5));
            using var sim = AimWorld(content);
            var hero = Aimer(sim, Fireball);
            // The attack order's target is farther than the nearest.
            var rats = Rats(sim, At(180f, 2f), At(120f, 1.5f), At(240f, 3f));
            sim.Tick();
            if (isAttackOrdered)
            {
                sim.Queue(new ManualAttackRequest { Character = hero, Target = rats[2] });
            }

            StartSwing(sim, hero);
            Press(sim, hero, PreferredAim(rats[1]));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Unit, Is.EqualTo(rats[1]), "precondition: it waits");

            Lose(sim, rats[1], change);
            TickUntilUsed(sim, hero, Fireball);

            AssertUsedOn(sim, hero, Fireball, rats[isAttackOrdered ? 2 : 0]);
        }

        /// <summary>With nobody else to take either, the player reads the usual words, not those of a named target.</summary>
        [Test]
        public void PreferredUnit_OutOfReach_NobodyElse_UsualWords()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(240f, 4.2f));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, PreferredAim(rats[0]));
            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "No target in range.");
        }

        /// <summary>One of the own group, the user, an enemy of another location and nobody at all are no enemy to strike here.</summary>
        [Test]
        public void Unit_NoEnemyHere_Refused([Values("friend", "user", "far enemy", "nobody")] string named)
        {
            using var sim = AimWorld();
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            Send(sim, hero, friend);
            sim.PutOnBar(hero, Slot, Bolt);
            sim.Teleport(friend, At(180f, 1.5f));
            Rats(sim, At(0f, 2f));
            var farEnemy = sim.SpawnEnemy("rat", "cellar", Center);
            sim.Tick();
            int mana = ManaOf(sim, hero);
            var unit = named switch
            {
                "friend" => friend,
                "user" => hero,
                "far enemy" => farEnemy,
                _ => Entity.Null,
            };

            Press(sim, hero, UnitAim(unit));
            sim.Tick();

            AssertNamedRefused(sim, hero, Bolt, mana, "No enemy there.");
        }

        /// <summary>An aimed skill takes only a place: an enemy named for it changes nothing.</summary>
        [Test]
        public void Unit_OnAimedSkill_UsualTarget([Values(Sweep, Blast, Fireball)] string skill)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, skill);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 1.8f));
            sim.Tick();

            Press(sim, hero, UnitAim(rats[1]));
            sim.Tick();

            AssertUsedOn(sim, hero, skill, rats[0]);
        }

        [Test]
        public void Place_OnPlainSkill_UsualTarget()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 2.5f));
            sim.Tick();

            Press(sim, hero, PlaceAim(sim, At(180f, 2.5f)));
            sim.Tick();

            AssertUsedOn(sim, hero, Bolt, rats[0]);
        }

        [Test]
        public void BladeStorm_AimIgnored([Values] AimKind kind)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, AreaContent.Spin);
            var rats = Rats(sim, At(0f, 1.3f), At(180f, 1.5f));
            sim.Tick();

            Press(sim, hero, new SkillAim { Kind = kind, Unit = rats[1], Place = sim.ToWorld(Arena, At(180f, 4f)) });
            sim.Tick();

            AssertUsedOn(sim, hero, AreaContent.Spin, rats[0]);
            AssertArea(sim, hero, AreaContent.Spin, hero);
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
        }

        /// <summary>An aim doesn't let Blade storm go with nobody around.</summary>
        [Test]
        public void BladeStorm_Place_NobodyAround_Refused()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, AreaContent.Spin);

            Press(sim, hero, PlaceAim(sim, At(0f, 1f)));
            sim.Tick();

            AssertRefused(sim, hero, "No target in range.");
        }

        [TestCase(float.NaN, 0f)]
        [TestCase(0f, float.NaN)]
        [TestCase(float.PositiveInfinity, 0f)]
        [TestCase(0f, float.NegativeInfinity)]
        [TestCase(1e20f, 0f, Description = "finite, but its distance is not")]
        public void NotFinite_Refused(float x, float y)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            Rats(sim, At(0f, 1.5f));
            sim.Tick();
            int mana = ManaOf(sim, hero);

            Press(sim, hero, new SkillAim { Kind = AimKind.Place, Place = new float2(x, y) });
            sim.Tick();

            AssertRefused(sim, hero, "Nothing to aim at.");
            AssertNothingSpent(sim, hero, Sweep, mana);
        }

        /// <summary>Of two uses that differ only by the aim the one first by its place stays, whatever the order of the clicks.</summary>
        [Test]
        public void TwoAims_SameTick_Deterministic([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var aims = new[] { PlaceAim(sim, At(0f, 1f)), PlaceAim(sim, At(180f, 1f)) };

            Press(sim, hero, aims[isReversed ? 1 : 0]);
            Press(sim, hero, aims[isReversed ? 0 : 1]);
            sim.Tick();

            Assert.That(math.distance(SwingOf(sim, hero).Direction, new float2(-1f, 0f)), Is.LessThan(0.001f), "the lower x");
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
        }

        /// <summary>Two named enemies are told apart by their PersistentId, never by their entity.</summary>
        [Test]
        public void TwoUnits_SameTick_LowerIdTaken([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 2.5f), At(180f, 1.5f));
            sim.Tick();

            Press(sim, hero, UnitAim(rats[isReversed ? 1 : 0]));
            Press(sim, hero, UnitAim(rats[isReversed ? 0 : 1]));
            sim.Tick();

            AssertUsedNow(sim, hero, Bolt);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rats[0]));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
        }

        /// <summary>
        /// Of a click and a second press on one enemy the click stays, whatever their order: out of reach it is refused, where the
        /// press would strike another.
        /// </summary>
        [Test]
        public void ClickedAndPreferred_SameTick_ClickedTaken([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(240f, 4.2f));
            sim.Tick();

            Press(sim, hero, isReversed ? PreferredAim(rats[1]) : UnitAim(rats[1]));
            Press(sim, hero, isReversed ? UnitAim(rats[1]) : PreferredAim(rats[1]));
            sim.Tick();

            Assert.That(sim.RejectionReasons(), Is.EquivalentTo(new[] { "Already using a slot.", "Out of range." }));
            Assert.That(SwingOf(sim, hero).SkillId, Is.Not.EqualTo(new ContentId(Bolt)), "nobody else is struck");
        }

        /// <summary>So it is with two enemies, also when the clicked one has the higher id: neither the ids nor the order of the presses count.</summary>
        [Test]
        public void ClickedAndPreferred_OnTwoUnits_ClickedTaken([Values] bool isReversed, [Values] bool isClickedOlder)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 2.5f));
            var (clicked, preferred) = isClickedOlder ? (rats[0], rats[1]) : (rats[1], rats[0]);
            sim.Tick();

            Press(sim, hero, isReversed ? PreferredAim(preferred) : UnitAim(clicked));
            Press(sim, hero, isReversed ? UnitAim(clicked) : PreferredAim(preferred));
            sim.Tick();

            AssertUsedNow(sim, hero, Bolt);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(clicked));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
        }

        /// <summary>The use that names something stays, whatever the order of the clicks.</summary>
        [Test]
        public void AimedAndPlain_SameTick_AimedTaken([Values] bool isReversed)
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Bolt);
            var rats = Rats(sim, At(0f, 1.5f), At(180f, 2.5f));
            sim.Tick();

            Press(sim, hero, isReversed ? UnitAim(rats[1]) : default);
            Press(sim, hero, isReversed ? default : UnitAim(rats[1]));
            sim.Tick();

            AssertUsedNow(sim, hero, Bolt);
            Assert.That(SwingOf(sim, hero).Target, Is.EqualTo(rats[1]));
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { "Already using a slot." }));
        }

        [Test]
        public void ModeChange_DropsAim()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            StartSwing(sim, hero);
            Press(sim, hero, PlaceAim(sim, At(0f, 1f)));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).UseAim.Kind, Is.EqualTo(AimKind.Place), "precondition: it waits");

            sim.SetControlMode(hero, ControlMode.Auto);
            sim.SetControlMode(hero, ControlMode.Manual);

            Assert.That((OrderOf(sim, hero).HasUse, OrderOf(sim, hero).UseAim.Kind), Is.EqualTo((false, AimKind.None)));
            sim.Tick(2 * CryTicks);
            Assert.That(SwingOf(sim, hero).SkillId, Is.EqualTo(new ContentId(SlowCry)), "never used");
        }

        /// <summary>The attack order ends with its target while the use waits: the aim waits on with it.</summary>
        [Test]
        public void OrderEnds_WhileWaiting_KeepsAim()
        {
            using var sim = AimWorld();
            var hero = Aimer(sim, Sweep);
            var rat = Rats(sim, At(0f, 1.5f))[0];
            sim.Tick();
            StartSwing(sim, hero);
            sim.Queue(new ManualAttackRequest { Character = hero, Target = rat });
            Press(sim, hero, PlaceAim(sim, At(90f, 1f)));
            sim.Tick();
            Assert.That(OrderOf(sim, hero).Kind, Is.EqualTo(ManualOrderKind.Attack), "precondition: ordered");

            sim.RequestDamage(rat, Lethal);
            sim.Tick(2);
            Assert.That((OrderOf(sim, hero).Kind, OrderOf(sim, hero).HasUse), Is.EqualTo((ManualOrderKind.None, true)), "precondition: the order is over, the use waits");
            TickUntilUsed(sim, hero, Sweep);

            Assert.That(math.distance(SwingOf(sim, hero).Direction, new float2(0f, 1f)), Is.LessThan(0.001f));
        }

        /// <summary>
        /// The area skills, shoot, which bursts, and bolt, each for Cost mana; and a battle cry that swings for CryTicks.
        /// </summary>
        private ContentDefinitions AimSkills()
        {
            var content = new ShootContent().Add(AreaSkills(), range: FireballRange);
            content.Skills.Add(new SkillDefinition { Key = Bolt, Target = SkillTarget.Enemy, Range = BoltRange, CooldownTicks = 10, DamagePercent = 100 });
            Skill(content, Fireball).AreaRadius = 1f;
            Skill(content, SlowCry).ImpactTicks = CryTicks;
            foreach (string key in new[] { Sweep, Blast, Fireball, Bolt })
            {
                Skill(content, key).ManaCost = Cost;
            }

            return content;
        }

        private ContentDefinitions TwoHits(string key)
        {
            var content = AimSkills();
            var skill = Skill(content, key);
            (skill.HitCount, skill.HitIntervalTicks) = (2, HitInterval);
            return content;
        }

        private ContentDefinitions WindUp(string key)
        {
            var content = AimSkills();
            Skill(content, key).ImpactTicks = WindUpTicks;
            return content;
        }

        /// <summary>A world where characters decide and enemies don't.</summary>
        private SimTestWorld AimWorld(ContentDefinitions? content = null)
        {
            return new SimTestWorld(content ?? AimSkills(), enemyDecisions: false);
        }

        /// <summary>A warrior alone in the middle of the arena, on manual control, with this skill in Slot.</summary>
        private Entity Aimer(SimTestWorld sim, string skill)
        {
            var hero = sim.Hire("hero", "warrior");
            Send(sim, hero);
            sim.PutOnBar(hero, Slot, skill);
            return hero;
        }

        /// <summary>Sends the characters to the arena as the watched group, on manual control, the first one to its middle.</summary>
        private void Send(SimTestWorld sim, params Entity[] characters)
        {
            var group = sim.CreateGroup(characters);
            foreach (var character in characters)
            {
                sim.SetControlMode(character, ControlMode.Manual);
            }

            sim.Observe(group);
            sim.SendGroup(group, Arena);
            sim.Teleport(characters[0], Center);
            sim.Tick();
        }

        private SkillAim PlaceAim(SimTestWorld sim, float2 localPlace)
        {
            return new SkillAim { Kind = AimKind.Place, Place = sim.ToWorld(Arena, localPlace) };
        }

        private SkillAim UnitAim(Entity unit)
        {
            return new SkillAim { Kind = AimKind.Unit, Unit = unit };
        }

        /// <summary>The unit under the cursor at a second press of the key.</summary>
        private SkillAim PreferredAim(Entity unit)
        {
            return new SkillAim { Kind = AimKind.Unit, Unit = unit, IsPreferred = true };
        }

        /// <summary>The rat dies, walks out of the fireball's reach or steps behind the wall on cell (7, 5).</summary>
        private void Lose(SimTestWorld sim, Entity rat, string change)
        {
            switch (change)
            {
                case "dies":
                    sim.RequestDamage(rat, Lethal);
                    sim.Tick();
                    Assert.That(sim.EntityManager.Exists(rat), Is.False, "precondition: dead");
                    break;

                case "walks off":
                    sim.Teleport(rat, At(45f, 5.5f));
                    break;

                default:
                    sim.Teleport(rat, At(0f, 3f));
                    break;
            }
        }

        /// <summary>Queues the use of Slot with this aim.</summary>
        private void Press(SimTestWorld sim, Entity hero, SkillAim aim, int slot = Slot)
        {
            var seen = sim.EntityManager.GetBuffer<SkillBarSlot>(hero)[slot];
            sim.Queue(new UseSkillBarSlotRequest { Character = hero, Slot = slot, SkillId = seen.SkillId, ItemId = seen.ItemId, Aim = aim });
        }

        /// <summary>Starts a battle cry, which swings for CryTicks.</summary>
        private void StartSwing(SimTestWorld sim, Entity hero)
        {
            sim.PutOnBar(hero, CrySlot, SlowCry);
            Press(sim, hero, default, CrySlot);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");
        }

        private void TickUntilUsed(SimTestWorld sim, Entity hero, string skill)
        {
            for (int i = 0; i < 2 * CryTicks && SwingOf(sim, hero).SkillId != new ContentId(skill); i++)
            {
                sim.Tick();
            }

            AssertUsedNow(sim, hero, skill);
        }

        private void TickUntilLanded(SimTestWorld sim)
        {
            for (int i = 0; i < 10 && Areas(sim).Length == 0; i++)
            {
                sim.Tick();
            }

            Assert.That(Areas(sim), Is.Not.Empty, "it burst");
        }

        private Projectile OnlyProjectile(SimTestWorld sim)
        {
            var projectiles = sim.Projectiles();
            Assert.That(projectiles, Has.Length.EqualTo(1));
            return sim.EntityManager.GetComponentData<Projectile>(projectiles[0]);
        }

        private int ManaOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Mana>(hero).Current;
        }

        private ManualOrder OrderOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<ManualOrder>(hero);
        }

        /// <summary>The hero's last swing; it keeps its values once it has landed.</summary>
        private Swing SwingOf(SimTestWorld sim, Entity hero)
        {
            return sim.EntityManager.GetComponentData<Swing>(hero);
        }

        private void AssertUsedNow(SimTestWorld sim, Entity hero, string skill)
        {
            var swing = SwingOf(sim, hero);
            Assert.That((swing.SkillId, swing.StartTick), Is.EqualTo((new ContentId(skill), sim.CurrentTick)), $"{skill} used in this tick; refusals: {string.Join(" ", sim.RejectionReasons())}");
        }

        /// <summary>Used in this tick on this enemy, as a use without an aim is.</summary>
        private void AssertUsedOn(SimTestWorld sim, Entity hero, string skill, Entity target)
        {
            AssertUsedNow(sim, hero, skill);
            Assert.That((SwingOf(sim, hero).Target, SwingOf(sim, hero).Aim.Kind), Is.EqualTo((target, AimKind.None)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        private void AssertSpent(SimTestWorld sim, Entity hero, string skill, int manaBefore)
        {
            Assert.That((IsCoolingDown(sim, hero, skill), ManaOf(sim, hero)), Is.EqualTo((true, manaBefore - Cost)));
            Assert.That(sim.RejectionReasons(), Is.Empty);
        }

        private void AssertNothingSpent(SimTestWorld sim, Entity hero, string skill, int manaBefore)
        {
            Assert.That((IsCoolingDown(sim, hero, skill), ManaOf(sim, hero)), Is.EqualTo((false, manaBefore)));
        }

        /// <summary>The use on the named unit is refused with this reason and spends nothing, and nobody else is struck.</summary>
        private void AssertNamedRefused(SimTestWorld sim, Entity hero, string skill, int manaBefore, string reason)
        {
            AssertRefused(sim, hero, reason);
            AssertNothingSpent(sim, hero, skill, manaBefore);
            Assert.That(SwingOf(sim, hero).SkillId, Is.Not.EqualTo(new ContentId(skill)));
        }

        private void AssertRefused(SimTestWorld sim, Entity hero, string reason)
        {
            Assert.That(sim.RejectionReasons(), Is.EqualTo(new[] { reason }));
            Assert.That(OrderOf(sim, hero).HasUse, Is.False, "nothing waits");
        }

        /// <summary>One round area landed in this tick with its middle at this place of the arena.</summary>
        private void AssertLandedAt(SimTestWorld sim, Entity source, string skill, float2 place)
        {
            var areas = Areas(sim);
            Assert.That(areas, Has.Length.EqualTo(1));
            Assert.That((areas[0].Source, areas[0].SkillId), Is.EqualTo((source, new ContentId(skill))));
            Assert.That(math.distance(areas[0].Position, sim.ToWorld(Arena, place)), Is.LessThan(0.01f), $"its middle: {areas[0].Position}");
            Assert.That((areas[0].Direction, areas[0].IsShot), Is.EqualTo((float2.zero, skill == Fireball)));
        }
    }
}
