using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Roster
{
    /// <summary>Each character's look: rolled at the hire from its own seed, changed by SetAppearanceRequest.</summary>
    public sealed class AppearanceTests
    {
        private const int HireCount = 24;

        [Test]
        public void Hire_RollsAppearance_Seeded_SameSeedSameLook()
        {
            using var first = new SimTestWorld(seed: 7);
            using var second = new SimTestWorld(seed: 7);
            using var other = new SimTestWorld(seed: 8);

            var firstLooks = HireMany(first);
            var secondLooks = HireMany(second);
            var otherLooks = HireMany(other);

            Assert.That(secondLooks, Is.EqualTo(firstLooks), "the same seed and the same hires give the same looks");
            Assert.That(otherLooks, Is.Not.EqualTo(firstLooks), "another seed gives other looks");
            var content = first.GetSingleton<ContentDatabase>().Blob;
            ref var options = ref content.Value.Appearance;
            foreach (var look in firstLooks)
            {
                Assert.That(options.IsValid(look), Is.True, "every rolled look is made of the content's options");
            }
        }

        [Test]
        public void Hire_LeavesSimRandomUntouched()
        {
            using var hired = new SimTestWorld(ticks: 1);
            using var untouched = new SimTestWorld(ticks: 1);

            hired.Hire("a", "warrior");
            untouched.Tick();

            Assert.That(hired.FindCharacter("a"), Is.Not.EqualTo(Entity.Null));
            Assert.That(hired.GetSingleton<SimRandom>().Value.state, Is.EqualTo(untouched.GetSingleton<SimRandom>().Value.state));
        }

        [Test]
        public void Hire_Female_NoBeard()
        {
            using var sim = new SimTestWorld();

            var looks = HireMany(sim);

            Assert.That(looks.FindAll(look => look.Body == BodyType.Female), Is.Not.Empty, "precondition: the seed rolls women");
            Assert.That(looks.FindAll(look => look.Body == BodyType.Male && !look.Beard.IsNone), Is.Not.Empty, "precondition: the seed rolls bearded men");
            foreach (var look in looks)
            {
                if (look.Body == BodyType.Female)
                {
                    Assert.That(look.Beard.IsNone, Is.True);
                }
            }
        }

        [Test]
        public void SetAppearance_ValidLook_Applied()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var look = Look(BodyType.Male, "hair_tail", "beard_short", "skin_dark");

            sim.Queue(new SetAppearanceRequest { Character = hero, Value = look });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Appearance>(hero), Is.EqualTo(look));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(0));
            Assert.That(sim.CountEntitiesWith<SetAppearanceRequest>(), Is.EqualTo(0), "the request is consumed");
        }

        [TestCase("no_such_hair", null, "skin_light")]
        [TestCase("hair_short", "no_such_beard", "skin_light")]
        [TestCase("hair_short", null, "no_such_skin")]
        [TestCase("beard_full", null, "skin_light")]
        [TestCase(null, null, "skin_light")]
        [TestCase("hair_short", null, null)]
        public void SetAppearance_UnknownOption_Rejected(string? hair, string? beard, string? skin)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = sim.EntityManager.GetComponentData<Appearance>(hero);

            sim.Queue(new SetAppearanceRequest { Character = hero, Value = Look(BodyType.Male, hair, beard, skin) });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Appearance>(hero), Is.EqualTo(before));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void SetAppearance_UnknownBody_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = sim.EntityManager.GetComponentData<Appearance>(hero);

            sim.Queue(new SetAppearanceRequest { Character = hero, Value = Look((BodyType)2, "hair_short", null, "skin_light") });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Appearance>(hero), Is.EqualTo(before));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        /// <summary>The one rule for a known body, shared by SetAppearance (IsValid) and the save loader.</summary>
        [TestCase(BodyType.Male, true)]
        [TestCase(BodyType.Female, true)]
        [TestCase((BodyType)2, false)]
        [TestCase((BodyType)255, false)]
        public void IsKnownBody_OnlyMaleAndFemale(BodyType body, bool known)
        {
            using var sim = new SimTestWorld();
            var content = sim.GetSingleton<ContentDatabase>().Blob;

            Assert.That(content.Value.Appearance.IsKnownBody(body), Is.EqualTo(known));
        }

        [Test]
        public void SetAppearance_FemaleWithBeard_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var before = sim.EntityManager.GetComponentData<Appearance>(hero);

            sim.Queue(new SetAppearanceRequest { Character = hero, Value = Look(BodyType.Female, "hair_long", "beard_full", "skin_fair") });
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Appearance>(hero), Is.EqualTo(before));
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void SetAppearance_NotACharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            var group = sim.CreateGroup(sim.Hire("a", "warrior"));

            sim.Queue(new SetAppearanceRequest { Character = group, Value = Look(BodyType.Male, "hair_short", null, "skin_light") });
            sim.Tick();

            Assert.That(sim.EntityManager.HasComponent<Appearance>(group), Is.False);
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        /// <summary>
        /// Two looks for one character in one tick: the one first in content order (body, hair, beard, skin ids) is applied
        /// whatever the click order, the other rejected (guidelines 4.2).
        /// </summary>
        [Test]
        public void SetAppearance_TwoRequestsSameTick_SecondRejected([Values(false, true)] bool reversed)
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var other = sim.Hire("b", "warrior");
            var male = Look(BodyType.Male, "hair_cropped", "beard_mustache", "skin_tan");
            var female = Look(BodyType.Female, "hair_long", null, "skin_fair");
            var otherLook = Look(BodyType.Female, "hair_tail", null, "skin_dark");

            // The click order must not matter: the same look wins whichever request was queued first.
            var first = new SetAppearanceRequest { Character = hero, Value = reversed ? male : female };
            var second = new SetAppearanceRequest { Character = hero, Value = reversed ? female : male };
            sim.Queue(first);
            sim.Queue(new SetAppearanceRequest { Character = other, Value = otherLook });
            sim.Queue(second);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Appearance>(hero), Is.EqualTo(male), "the male body (0) comes first");
            Assert.That(sim.EntityManager.GetComponentData<Appearance>(other), Is.EqualTo(otherLook), "another character's request is applied");
            Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
        }

        [Test]
        public void Equals_EveryFieldCounts()
        {
            var look = Look(BodyType.Male, "hair_short", "beard_full", "skin_light");

            Assert.That(look.Equals(Look(BodyType.Male, "hair_short", "beard_full", "skin_light")), Is.True);
            Assert.That(look.GetHashCode(), Is.EqualTo(Look(BodyType.Male, "hair_short", "beard_full", "skin_light").GetHashCode()));
            Assert.That(look.Equals(Look(BodyType.Female, "hair_short", "beard_full", "skin_light")), Is.False, "body");
            Assert.That(look.Equals(Look(BodyType.Male, "hair_long", "beard_full", "skin_light")), Is.False, "hair");
            Assert.That(look.Equals(Look(BodyType.Male, "hair_short", null, "skin_light")), Is.False, "beard");
            Assert.That(look.Equals(Look(BodyType.Male, "hair_short", "beard_full", "skin_dark")), Is.False, "skin");
        }

        private List<Appearance> HireMany(SimTestWorld sim)
        {
            var looks = new List<Appearance>();
            for (int i = 0; i < HireCount; i++)
            {
                var character = sim.Hire($"hero {i}", "warrior");
                looks.Add(sim.EntityManager.GetComponentData<Appearance>(character));
            }

            return looks;
        }

        private Appearance Look(BodyType body, string? hair, string? beard, string? skin)
        {
            return new Appearance
            {
                Body = body,
                Hair = hair != null ? new ContentId(hair) : default,
                Beard = beard != null ? new ContentId(beard) : default,
                Skin = skin != null ? new ContentId(skin) : default,
            };
        }
    }
}
