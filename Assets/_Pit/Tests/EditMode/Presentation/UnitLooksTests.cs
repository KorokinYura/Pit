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
                config.FallbackLook = new BodyLook { Idle = rig.CreateClip(2), Walk = rig.CreateClip(4), Attack = rig.CreateClip(2), AttackHitFrame = 3 };
                LogAssert.Expect(LogType.Error, new Regex("FallbackLook.*Attack.*Die"));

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
            var look = new BodyLook { Idle = idle, Walk = rig.CreateClip(4), Attack = rig.CreateClip(2), Die = rig.CreateClip(3) };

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
                appearance.MaleBody = new BodyLook { Idle = rig.CreateClip(2), Walk = rig.CreateClip(4), Attack = rig.CreateClip(4), AttackHitFrame = 2, Die = rig.CreateClip(3) };
                appearance.FemaleBody = new BodyLook { Idle = rig.CreateClip(2), Walk = rig.CreateClip(4), Attack = rig.CreateClip(4), AttackHitFrame = 2 };
                catalog.Assets.Add(warrior!);
                catalog.Assets.Add(appearance);
                var looks = new UnitLooks(new ContentAssetIndex(catalog), rig.Config);
                LogAssert.Expect(LogType.Warning, new Regex("FemaleBody.*Die"));

                var female = looks.ForCharacter(new ContentId("warrior"), new Appearance { Body = BodyType.Female });
                var again = looks.ForCharacter(new ContentId("warrior"), new Appearance { Body = BodyType.Female });
                var male = looks.ForCharacter(new ContentId("warrior"), new Appearance { Body = BodyType.Male });
                var classic = looks.ForCharacter(new ContentId("warrior"), null);

                Assert.That(again, Is.SameAs(female), "checked once");
                Assert.That(female.Idle, Is.SameAs(appearance.FemaleBody.Idle));
                Assert.That(female.Die, Is.SameAs(rig.Config.FallbackLook.Die), "the fallback's die");
                Assert.That(male, Is.SameAs(appearance.MaleBody), "complete: the body itself");
                Assert.That(classic, Is.SameAs(warrior!.Look), "no appearance: the class look");
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(appearance);
            }
        }

        /// <summary>An unknown skin tone leaves the body's tint alone, logged once per id.</summary>
        [Test]
        public void TintOf_UnknownSkinTone_LookTint_WarnsOnce()
        {
            using var rig = new PresentationRig();
            var looks = new UnitLooks(rig.Assets, rig.Config);
            var look = new Appearance { Body = BodyType.Male, Skin = new ContentId("no_such_skin") };
            var body = looks.ForCharacter(new ContentId("warrior"), look);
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
    }
}
