using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Units;
using Pit.Sim.Content;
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
        public void PickBounds_FromFirstIdleFrontFrame()
        {
            using var rig = new PresentationRig();
            var idle = rig.CreateClip(2);
            // One unit square: off-center pivot on the first frame only.
            idle.Front[0] = rig.CreateSprite(Color.white, new Vector2(0.25f, 0.1f));
            var look = new BodyLook { Idle = idle, Walk = rig.CreateClip(4), Attack = rig.CreateClip(2), Die = rig.CreateClip(3) };

            var bounds = rig.Looks.PickBoundsOf(look);

            Assert.That(bounds.x, Is.EqualTo(-0.25f).Within(1e-5f));
            Assert.That(bounds.y, Is.EqualTo(-0.1f).Within(1e-5f));
            Assert.That(bounds.width, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(bounds.height, Is.EqualTo(1f).Within(1e-5f));

            var king = rig.Looks.ForEnemy(new ContentId("rat_king"));
            var sprite = king.Idle.Front[0].bounds;
            var kingBounds = rig.Looks.PickBoundsOf(king);
            Assert.That(kingBounds.min, Is.EqualTo((Vector2)sprite.min), "the shipped rat king's first idle front frame");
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

        [Test]
        public void CompleteFallback_LogsNothing()
        {
            using var rig = new PresentationRig();

            _ = new UnitLooks(rig.Assets, rig.Config);

            LogAssert.NoUnexpectedReceived();
        }
    }
}
