using System;
using System.Collections;
using NUnit.Framework;
using Pit.Commands;
using Pit.Presentation;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Sim.Roster;
using Unity.Entities;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// What the fade between two places keeps of the last one, drawn by the real pipeline: the picture is the field as it was, though
    /// the watch is in the village already, and nothing of the village is drawn until it is dark.
    /// </summary>
    public sealed class SwitchPictureTests
    {
        private const float WaitSeconds = 10f;
        // Between two pictures of one place a few frames apart, of 255 per channel: grass sways and a unit takes a step.
        private const double SamePlace = 6;
        private const double ExactlySame = 1.5;

        private readonly GameScenes _game = new GameScenes();
        private Entity _group;
        private FadeTimes _timesBefore;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_group == Entity.Null)
            {
                yield break;
            }

            _game.SetDecisions(true);
            _game.Container.Resolve<PresentationConfig>().VillageFade = _timesBefore;
            _game.Container.Resolve<ISimCommandSender>().ObserveGroup(_group);
            _group = Entity.Null;
            yield return _game.NextTick();
            yield return _game.FadeEnd();
        }

        [UnityTest]
        public IEnumerator TakenPicture_IsWhatTheCameraDraws()
        {
            yield return StartInField();
            var camera = _game.Container.Resolve<PresentationScene>().Camera;
            using var curtain = new FieldCurtain(_game.Container.Resolve<PresentationScene>(), new ViewDestroyer(), new CameraRenderer());
            var drawn = _game.Capture(camera);

            curtain.TakePicture();

            Assert.That(curtain.Picture != null, Is.True, "the pipeline draws the camera on request");
            var picture = Read(curtain.Picture!);
            var covered = _game.Capture(camera);
            try
            {
                Assert.That(Brightness(drawn), Is.GreaterThan(10), "precondition: the field is not black");
                Assert.That(Difference(picture, drawn), Is.LessThan(ExactlySame));
                Assert.That(Brightness(covered), Is.LessThan(1), "under the picture the camera draws nothing");
            }
            finally
            {
                Object.Destroy(drawn);
                Object.Destroy(picture);
                Object.Destroy(covered);
            }
        }

        [UnityTest]
        public IEnumerator Switch_KeepsTheLastPlacesPicture()
        {
            yield return StartInField();
            var container = _game.Container;
            var camera = container.Resolve<PresentationScene>().Camera;
            var fade = container.Resolve<SwitchFade>();
            var curtain = container.Resolve<FieldCurtain>();
            // Long enough that the frame after the switch is still on the way out.
            container.Resolve<PresentationConfig>().VillageFade = new FadeTimes { OutSeconds = 1f, InSeconds = 0.1f };
            var field = _game.Capture(camera);
            Texture2D? picture = null;
            Texture2D? village = null;
            try
            {
                container.Resolve<ISimCommandSender>().ObserveGroup(Entity.Null);
                float deadline = Time.realtimeSinceStartup + WaitSeconds;
                while (!fade.IsRunning && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.That(container.Resolve<WatchedLocation>().IsHub, Is.True, "the village is watched");
                Assert.That(fade.HoldsMap, Is.True, "and not drawn yet");
                Assert.That(curtain.Picture != null, Is.True);
                picture = Read(curtain.Picture!);
                yield return _game.FadeEnd();
                yield return null;
                village = _game.Capture(camera);

                double toField = Difference(picture, field);
                Assert.That(toField, Is.LessThan(SamePlace), "the field, from the same place");
                Assert.That(Difference(picture, village), Is.GreaterThan(toField * 2), "not the village");
            }
            finally
            {
                Object.Destroy(field);
                Object.Destroy(picture);
                Object.Destroy(village);
            }
        }

        /// <summary>The hero stands in the field with the camera at rest on it: after a walking one the camera moves between two pictures.</summary>
        private IEnumerator StartInField()
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            yield return _game.StartFresh();
            var container = _game.Container;
            var config = container.Resolve<PresentationConfig>();
            _group = container.Resolve<WatchedLocation>().Group;
            _timesBefore = config.VillageFade;
            _game.SetDecisions(false);
            var entityManager = _game.World.EntityManager;
            var hero = entityManager.GetBuffer<GroupMemberEntry>(_group, true)[0].Character;
            _game.Stand(hero, entityManager.GetComponentData<LocalTransform>(hero).Position.xy);
            var screen = new MapScreen(container.Resolve<PresentationScene>(), config, container.Resolve<IsoProjection>(), container.Resolve<CameraRig>());
            yield return screen.Settle(() => null);
        }

        /// <summary>The picture as the screen would show it: the texture is linear, the screen is sRGB.</summary>
        private Texture2D Read(RenderTexture texture)
        {
            var target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var previous = RenderTexture.active;
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var image = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            return image;
        }

        /// <summary>The average distance of a channel, of 255.</summary>
        private double Difference(Texture2D a, Texture2D b)
        {
            Assert.That((a.width, a.height), Is.EqualTo((b.width, b.height)));
            var left = a.GetPixelData<byte>(0);
            var right = b.GetPixelData<byte>(0);
            long sum = 0;
            for (int i = 0; i < left.Length; i++)
            {
                sum += Math.Abs(left[i] - right[i]);
            }

            return (double)sum / left.Length;
        }

        private double Brightness(Texture2D image)
        {
            long sum = 0;
            var pixels = image.GetPixelData<byte>(0);
            for (int i = 0; i < pixels.Length; i++)
            {
                sum += pixels[i];
            }

            return (double)sum / pixels.Length;
        }
    }
}
