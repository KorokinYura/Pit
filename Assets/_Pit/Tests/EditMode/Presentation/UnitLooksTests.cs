using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.Presentation
{
    public sealed class UnitLooksTests
    {
        [Test]
        public void IncompleteFallback_LogsAnErrorNamingItsClips()
        {
            using var rig = new PresentationRig();
            var config = ScriptableObject.CreateInstance<PresentationConfig>();
            try
            {
                config.FallbackLook = new BodyLook { Idle = rig.CreateClip(2), Walk = rig.CreateClip(4), Swings = { rig.CreateSwing(SwingMotion.Strike, 2, 3) } };
                LogAssert.Expect(LogType.Error, new Regex("FallbackLook.*Die.*Strike"));

                _ = new UnitLooks(rig.Assets, config);

                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void PickBounds_FromFirstIdleFrame()
        {
            using var rig = new PresentationRig();
            var idle = rig.CreateClip(2);
            // One unit square: off-center pivot on the first frame only.
            idle.Frames[0] = rig.CreateSprite(Color.white, new Vector2(0.25f, 0.1f));
            var look = new BodyLook { Idle = idle, Walk = rig.CreateClip(4), Die = rig.CreateClip(3), Swings = { rig.CreateSwing(SwingMotion.Strike, 2, 1) } };

            var bounds = rig.Looks.PickBoundsOf(look);

            Assert.That(bounds.x, Is.EqualTo(-0.25f).Within(1e-5f));
            Assert.That(bounds.y, Is.EqualTo(-0.1f).Within(1e-5f));
            Assert.That(bounds.width, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(bounds.height, Is.EqualTo(1f).Within(1e-5f));

            var king = rig.Looks.ForEnemy(new ContentId("rat_king"));
            var sprite = king.Idle.Frames[0].bounds;
            var kingBounds = rig.Looks.PickBoundsOf(king);
            Assert.That(kingBounds.min, Is.EqualTo((Vector2)sprite.min), "the shipped rat king's first idle frame");
            Assert.That(kingBounds.size, Is.EqualTo((Vector2)sprite.size));
        }

        /// <summary>A look that says its frame is measured by it, however its sprites are cut.</summary>
        [Test]
        public void PickBounds_TheLooksFrame()
        {
            using var rig = new PresentationRig();
            var look = rig.CreateLookLike(rig.Config.FallbackLook);
            look.Frame = new Rect(-0.3f, 0f, 0.6f, 0.9f);

            Assert.That(rig.Looks.PickBoundsOf(look), Is.EqualTo(look.Frame));
        }

        [Test]
        public void FallbackLook_HasPickBounds()
        {
            using var rig = new PresentationRig();

            var bounds = rig.Looks.PickBoundsOf(rig.Looks.Fallback);

            // The rig's generated frames: one unit square with the pivot at the bottom middle.
            Assert.That(bounds.x, Is.EqualTo(-0.5f).Within(1e-5f));
            Assert.That(bounds.y, Is.EqualTo(0f).Within(1e-5f));
            Assert.That(bounds.width, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(bounds.height, Is.EqualTo(1f).Within(1e-5f));
        }

        /// <summary>
        /// A character is drawn with its appearance's body (the class look only without an appearance): an incomplete
        /// clip of a body comes from the fallback, logged once.
        /// </summary>
        [Test]
        public void ForCharacter_AppearanceBody_IncompleteClipFromFallback()
        {
            using var rig = new PresentationRig();
            Assert.That(rig.Assets.TryGetClass(new ContentId("warrior"), out var warrior), Is.True);
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            var appearance = ScriptableObject.CreateInstance<AppearanceAsset>();
            try
            {
                appearance.name = "appearance";
                var man = rig.CreateLookLike(rig.Config.FallbackLook);
                var woman = rig.CreateLookLike(rig.Config.FallbackLook);
                woman.Die = new SpriteClip();
                appearance.MaleBody.Sets.Add(new BodySet { Set = WeaponSet.OneHanded, Look = man });
                appearance.FemaleBody.Sets.Add(new BodySet { Set = WeaponSet.OneHanded, Look = woman });
                catalog.Assets.Add(warrior!);
                catalog.Assets.Add(appearance);
                var looks = new UnitLooks(new ContentAssetIndex(catalog), rig.Config);
                LogAssert.Expect(LogType.Warning, new Regex("FemaleBody.*Die"));

                var female = looks.ForCharacter(new ContentId("warrior"), new Appearance { Body = BodyType.Female }, WeaponSet.OneHanded).Look;
                var again = looks.ForCharacter(new ContentId("warrior"), new Appearance { Body = BodyType.Female }, WeaponSet.OneHanded).Look;
                var male = looks.ForCharacter(new ContentId("warrior"), new Appearance { Body = BodyType.Male }, WeaponSet.OneHanded).Look;
                var classic = looks.ForCharacter(new ContentId("warrior"), null, WeaponSet.OneHanded).Look;

                Assert.That(again, Is.SameAs(female), "checked once");
                Assert.That(female.Idle, Is.SameAs(woman.Idle));
                Assert.That(female.Die, Is.SameAs(rig.Config.FallbackLook.Die), "the fallback's die");
                Assert.That(male, Is.SameAs(man), "complete: the body itself");
                Assert.That(classic, Is.SameAs(warrior!.Look), "no appearance: the class look");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(appearance);
            }
        }

        /// <summary>
        /// The set a character holds is the one it is drawn in. A body without it, and a look that has no sets (a class's, the
        /// fallback), stand in OneHanded, and so says what is returned, for the gear to be of the same set.
        /// </summary>
        [Test]
        public void ForCharacter_TheHeldSet_ElseOneHanded_LoggedOnce()
        {
            using var rig = new PresentationRig();
            Assert.That(rig.Assets.TryGetClass(new ContentId("warrior"), out var warrior), Is.True);
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            var appearance = ScriptableObject.CreateInstance<AppearanceAsset>();
            try
            {
                appearance.name = "appearance";
                var oneHanded = rig.CreateLookLike(rig.Config.FallbackLook);
                var bow = rig.CreateLookLike(rig.Config.FallbackLook);
                appearance.MaleBody.Sets.Add(new BodySet { Set = WeaponSet.OneHanded, Look = oneHanded });
                appearance.MaleBody.Sets.Add(new BodySet { Set = WeaponSet.Bow, Look = bow });
                catalog.Assets.Add(warrior!);
                catalog.Assets.Add(appearance);
                var looks = new UnitLooks(new ContentAssetIndex(catalog), rig.Config);
                LogAssert.Expect(LogType.Warning, new Regex("MaleBody.*Spear.*OneHanded"));

                AssertDrawn(new Appearance { Body = BodyType.Male }, WeaponSet.Bow, bow, WeaponSet.Bow);
                AssertDrawn(new Appearance { Body = BodyType.Male }, WeaponSet.Spear, oneHanded, WeaponSet.OneHanded);
                AssertDrawn(new Appearance { Body = BodyType.Male }, WeaponSet.Spear, oneHanded, WeaponSet.OneHanded);
                AssertDrawn(null, WeaponSet.Bow, warrior!.Look, WeaponSet.OneHanded);
                LogAssert.NoUnexpectedReceived();

                void AssertDrawn(Appearance? worn, WeaponSet held, BodyLook look, WeaponSet set)
                {
                    var body = looks.ForCharacter(new ContentId("warrior"), worn, held);
                    Assert.That(body.Look, Is.SameAs(look), $"{held}");
                    Assert.That(body.Set, Is.EqualTo(set), $"{held}");
                }
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(appearance);
            }
        }

        /// <summary>
        /// A motion's clip with a missing frame, whose hit frames don't rise or lie outside it, or that is there twice, is left out, so
        /// the class strikes; the rest of the look stays its own. One that is missing is no mistake.
        /// </summary>
        [Test]
        public void BrokenMotion_LeftOut_Logged()
        {
            using var rig = new PresentationRig();
            var holed = CreateClass(rig, "holed", (SwingMotion.Sweep, new[] { 1 }), (SwingMotion.Cast, new[] { 3 }));
            holed.Look.SwingOf(SwingMotion.Sweep)!.Clip.Frames[1] = null!;
            var beyond = CreateClass(rig, "beyond", (SwingMotion.Cast, new[] { 5 }));
            var falling = CreateClass(rig, "falling", (SwingMotion.Double, new[] { 3, 2 }));
            var without = CreateClass(rig, "without", (SwingMotion.Shout, new int[0]));
            var twice = CreateClass(rig, "twice", (SwingMotion.Spin, new[] { 1 }), (SwingMotion.Spin, new[] { 2 }));
            var whole = CreateClass(rig, "whole", (SwingMotion.Double, new[] { 1, 3 }), (SwingMotion.Cast, new[] { 3 }));
            var striking = CreateClass(rig, "striking");
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            catalog.Assets.AddRange(new[] { holed, beyond, falling, without, twice, whole, striking });
            try
            {
                var looks = new UnitLooks(new ContentAssetIndex(catalog), rig.Config);
                LogAssert.Expect(LogType.Warning, new Regex("holed.*Sweep"));
                LogAssert.Expect(LogType.Warning, new Regex("beyond.*Cast"));
                LogAssert.Expect(LogType.Warning, new Regex("falling.*Double"));
                LogAssert.Expect(LogType.Warning, new Regex("without.*Shout"));
                LogAssert.Expect(LogType.Warning, new Regex("twice.*Spin"));

                Assert.That(MotionsOf("holed"), Is.EqualTo(new[] { SwingMotion.Strike, SwingMotion.Cast }));
                Assert.That(MotionsOf("holed"), Has.Length.EqualTo(2), "checked once");
                Assert.That(looks.ForClass(new ContentId("holed")).SwingOf(SwingMotion.Strike), Is.SameAs(holed.Look.SwingOf(SwingMotion.Strike)), "it strikes with its own clip");
                Assert.That(MotionsOf("beyond"), Is.EqualTo(new[] { SwingMotion.Strike }));
                Assert.That(MotionsOf("falling"), Is.EqualTo(new[] { SwingMotion.Strike }));
                Assert.That(MotionsOf("without"), Is.EqualTo(new[] { SwingMotion.Strike }));
                Assert.That(MotionsOf("twice"), Is.EqualTo(new[] { SwingMotion.Strike, SwingMotion.Spin }), "the first of the two stays");
                Assert.That(looks.ForClass(new ContentId("whole")), Is.SameAs(whole.Look), "complete");
                Assert.That(looks.ForClass(new ContentId("striking")), Is.SameAs(striking.Look), "no other motion is asked for");
                LogAssert.NoUnexpectedReceived();

                SwingMotion[] MotionsOf(string key)
                {
                    return looks.ForClass(new ContentId(key)).Swings.ConvertAll(swing => swing.Motion).ToArray();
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

        /// <summary>The fallback look's broken motions are left out as any look's are; the rest of it stands in for the others.</summary>
        [Test]
        public void FallbackBrokenMotion_LeftOut_Logged()
        {
            using var rig = new PresentationRig();
            var config = ScriptableObject.CreateInstance<PresentationConfig>();
            try
            {
                var broken = rig.CreateCastingLook();
                broken.SwingOf(SwingMotion.Cast)!.Clip.Frames[1] = null!;
                config.FallbackLook = broken;
                LogAssert.Expect(LogType.Warning, new Regex("FallbackLook.*Cast"));

                var looks = new UnitLooks(rig.Assets, config);

                Assert.That(looks.Fallback.Swings, Is.EqualTo(new[] { broken.SwingOf(SwingMotion.Strike) }), "it strikes with its own clip");
                Assert.That(looks.Fallback.Idle, Is.SameAs(broken.Idle));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        /// <summary>An unknown skin tone leaves the body's tint alone, logged once per id.</summary>
        [Test]
        public void TintOf_UnknownSkinTone_LookTint_WarnsOnce()
        {
            using var rig = new PresentationRig();
            var looks = new UnitLooks(rig.Assets, rig.Config);
            var look = new Appearance { Body = BodyType.Male, Skin = new ContentId("no_such_skin") };
            var body = looks.ForCharacter(new ContentId("warrior"), look, WeaponSet.OneHanded).Look;
            LogAssert.Expect(LogType.Warning, new Regex("No skin tone with content id"));

            var first = looks.TintOf(body, look);
            var second = looks.TintOf(body, look);

            Assert.That(first, Is.EqualTo(body.Tint));
            Assert.That(second, Is.EqualTo(body.Tint));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void CompleteFallback_LogsNothing()
        {
            using var rig = new PresentationRig();

            _ = new UnitLooks(rig.Assets, rig.Config);

            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>A class that strikes and has these motions, each of five frames.</summary>
        private ClassAsset CreateClass(PresentationRig rig, string key, params (SwingMotion Motion, int[] HitFrames)[] motions)
        {
            var created = ScriptableObject.CreateInstance<ClassAsset>();
            created.name = key;
            created.Look = rig.CreateLookLike(rig.Config.FallbackLook);
            foreach (var (motion, hitFrames) in motions)
            {
                created.Look.Swings.Add(rig.CreateSwing(motion, 5, hitFrames));
            }

            return created;
        }
    }
}
