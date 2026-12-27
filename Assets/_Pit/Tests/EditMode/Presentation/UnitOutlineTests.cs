using System;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The outline of a drawn unit, on views of the rig's fallback look (4 art pixels per unit) that fall, with gear of generated clips, and of a shipped body.</summary>
    public sealed class UnitOutlineTests
    {
        private const float Start = 10f;

        private readonly Vector2[] _ways = { Vector2.right, Vector2.left, Vector2.up, Vector2.down };

        private PresentationRig _rig = null!;
        private UnitViewFactory _factory = null!;
        private UnitOutline _outline = null!;
        private RenderTexture? _screen;

        [SetUp]
        public void CreateRig()
        {
            _rig = new PresentationRig();
            _factory = _rig.CreateUnitViewFactory();
            _outline = new UnitOutline(_rig.Scene, _rig.Config, _rig.Destroyer);
        }

        [TearDown]
        public void DisposeRig()
        {
            _outline?.Dispose();
            _rig?.Dispose();
            _outline = null!;
            _rig = null!;
            // After the rig, whose camera draws into it.
            if (_screen != null)
            {
                UnityEngine.Object.DestroyImmediate(_screen);
            }

            _screen = null;
        }

        [Test]
        public void Show_ACopyPerDirectionAndShownLayer_OneArtPixelOut()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Armor, UnitLayer.MainHand);

            _outline.Show(view);

            Assert.That(view.Renderers.Count(layer => layer.enabled), Is.EqualTo(3), "precondition: the body and its gear");
            AssertOutlined(view);
        }

        [Test]
        public void Show_OnlyABody_FourCopies()
        {
            var view = CreateView();

            _outline.Show(view);

            Assert.That(Copies(view), Has.Length.EqualTo(4));
            AssertOutlined(view);
        }

        [Test]
        public void Show_WidthFromTheConfig()
        {
            _rig.Config.TargetOutlineWidth = 2f;
            var view = CreateView();

            _outline.Show(view);

            AssertOutlined(view);
        }

        /// <summary>
        /// The line is whole screen pixels, rounded up, whatever the unit's scale: at the default zoom (6) and farther the shipped
        /// width, half an art pixel of the map, is less than a screen pixel, which would drop out in places, and at the closest (3) it
        /// is 1.4. The last is exactly 1 but for the floats' noise.
        /// </summary>
        [TestCase(1080, 3f, 1f, 2)]
        [TestCase(1080, 6f, 1f, 1)]
        [TestCase(1080, 12f, 1f, 1)]
        [TestCase(1080, 3f, 2f, 3)]
        [TestCase(2160, 3f, 1f, 3)]
        [TestCase(1440, 12.15f, 2.16f, 1)]
        public void Show_WholeScreenPixels_NeverThinnerThanTheWidth(int screenHeight, float zoom, float scale, int pixels)
        {
            SetScreen(screenHeight, zoom);
            _rig.Config.TargetOutlineWidth = new ShippedPresentation().LoadConfig().TargetOutlineWidth;
            var view = CreateView(_rig.Assets.Appearance!.MaleBody.Of(WeaponSet.OneHanded)!, Facing.Right);
            view.Layers.localScale = new Vector3(-scale, scale, 1f);

            _outline.Show(view);

            float pixel = 2f * zoom / screenHeight;
            Assert.That(Copies(view).Select(copy => Vector3.Distance(copy.transform.position, view.Body.transform.position) / pixel), Is.All.EqualTo(pixels).Within(0.01f));
            AssertOutlined(view);
        }

        [Test]
        public void ZoomChanged_OnlyTheOffsetsAreWritten()
        {
            SetScreen(1080, 6f);
            var view = CreateView(_rig.Assets.Appearance!.MaleBody.Of(WeaponSet.OneHanded)!, Facing.Right);
            _outline.Show(view);
            int writes = _outline.Writes;

            _outline.Show(view);
            Assert.That(_outline.Writes, Is.EqualTo(writes), "the same zoom");

            // At 12 a map pixel is one screen pixel instead of two, as wide in the world.
            SetScreen(1080, 7f);
            _outline.Show(view);
            Assert.That(_outline.Writes, Is.EqualTo(writes + 1), "the body's offsets");
            AssertOutlined(view);
        }

        /// <summary>The copies of a layer hidden during the zoom have the new width once it is shown again.</summary>
        [Test]
        public void ZoomChangedWhileGearIsHidden_ItsCopiesFollowOnceShown()
        {
            SetScreen(1080, 6f);
            var view = CreateView();
            var helmet = view.Renderers[(int)UnitLayer.Helmet];
            Wear(view, UnitLayer.Helmet);
            _outline.Show(view);

            helmet.enabled = false;
            // 7 units are not a whole number of screen pixels for a 4 pixel sheet, so the offsets change.
            SetScreen(1080, 7f);
            _outline.Show(view);
            helmet.enabled = true;
            _outline.Show(view);

            Assert.That(Copies(view), Has.Length.EqualTo(8), "precondition: both are outlined");
            AssertOutlined(view);
        }

        /// <summary>The mix is whole, so nothing of a layer's own colors is left but its alpha.</summary>
        [Test]
        public void Show_OneFlatColor_WhateverTheTint()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Armor);
            Assert.That(view.Renderers[(int)UnitLayer.Armor].color, Is.Not.EqualTo(view.Body.color), "precondition: two tints");

            _outline.Show(view);

            var copies = Copies(view);
            var material = copies[0].sharedMaterial;
            Assert.That(copies.Select(copy => copy.sharedMaterial), Is.All.SameAs(material));
            Assert.That(material.shader, Is.SameAs(_rig.Config.FlashShader));
            Assert.That(Vector4.Distance(material.GetColor("_FlashColor"), _rig.Config.TargetOutlineColor), Is.LessThan(1e-3f), "the config's color");
            Assert.That(material.GetFloat("_FlashShare"), Is.EqualTo(1f));
        }

        /// <summary>Sorted with the unit as one, so what stands in front of it covers the outline too.</summary>
        [Test]
        public void Show_UnderEveryLayer_InTheViewsSortingGroup()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Cloak);
            Assert.That(view.Renderers[(int)UnitLayer.Cloak].sortingOrder, Is.Zero, "precondition: the cloak is the lowest layer");

            _outline.Show(view);

            var group = view.Body.GetComponentInParent<SortingGroup>();
            foreach (var copy in Copies(view))
            {
                Assert.That(copy.GetComponentInParent<SortingGroup>(), Is.SameAs(group));
                Assert.That(copy.sortingLayerID, Is.EqualTo(view.Body.sortingLayerID));
                Assert.That(copy.sortingOrder, Is.LessThan(view.Renderers.Min(layer => layer.sortingOrder)));
            }
        }

        /// <summary>
        /// What lets the copies be drawn together (MergedDrawTests): a layer's four follow each other, with no other sheet between
        /// them, and a property block keeps them out of the SRP Batcher, in which the view's own layers stay.
        /// </summary>
        [Test]
        public void Show_CopiesOfALayer_TogetherAndMerged()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Armor, UnitLayer.MainHand);

            _outline.Show(view);

            var copies = Copies(view);
            Assert.That(copies.GroupBy(copy => copy.sortingOrder).Select(copiesOfLayer => copiesOfLayer.Count()), Is.EqualTo(new[] { 4, 4, 4 }));
            Assert.That(copies.GroupBy(copy => copy.sortingOrder).Select(copiesOfLayer => copiesOfLayer.Select(copy => copy.sprite).Distinct().Count()), Is.All.EqualTo(1), "one sprite after another");
            Assert.That(copies.Select(copy => copy.HasPropertyBlock()), Is.All.True);
        }

        [Test]
        public void NextFrame_CopiesFollow()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Armor);
            _outline.Show(view);
            var sprite = view.Body.sprite;
            int writes = _outline.Writes;

            _rig.Animator.Animate(view, Start + 0.2f);
            _outline.Show(view);

            Assert.That(view.Body.sprite, Is.Not.SameAs(sprite), "precondition: it fell on");
            Assert.That(_outline.Writes, Is.EqualTo(writes + 2), "two layers' sprites and nothing else");
            AssertOutlined(view);
        }

        [Test]
        public void Mirrored_CopiesToo()
        {
            var view = CreateView(Facing.Left);
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f), "precondition: mirrored");

            _outline.Show(view);

            AssertOutlined(view);
            Assert.That(Copies(view).Select(copy => copy.transform.lossyScale.x), Is.All.EqualTo(-1f).Within(1e-4f));
        }

        /// <summary>A person's sheet has half the pixels of the mannequin's, and the line round both is as wide.</summary>
        [Test]
        public void Show_PersonAsWideAsTheMannequin()
        {
            SetScreen(2160, 1f);
            var person = CreateView(_rig.Assets.Appearance!.MaleBody.Of(WeaponSet.OneHanded)!, Facing.Right);
            var mannequin = CreateView(new ShippedPresentation().LoadConfig().FallbackLook, Facing.Right);
            Assert.That(person.Body.sprite.pixelsPerUnit, Is.EqualTo(mannequin.Body.sprite.pixelsPerUnit / 2f), "precondition");

            _outline.Show(person);
            float around = WidthAround(person);
            _outline.Show(mannequin);

            Assert.That(around, Is.EqualTo(_rig.Config.TargetOutlineWidth / _rig.Config.ArtPixelsPerUnit).Within(0.001f));
            Assert.That(WidthAround(mannequin), Is.EqualTo(around).Within(1e-5f));

            float WidthAround(UnitView view)
            {
                return Copies(view).Max(copy => Vector2.Distance(copy.transform.position, view.Body.transform.position));
            }
        }

        /// <summary>A larger unit has larger art pixels.</summary>
        [Test]
        public void Scaled_OneArtPixelAsDrawn()
        {
            // A map pixel is one screen pixel.
            SetScreen(1024, 8f);
            var view = CreateView();
            view.Layers.localScale = new Vector3(-2f, 2f, 1f);

            _outline.Show(view);

            AssertOutlined(view);
            float drawnPixel = 2f / _rig.Config.ArtPixelsPerUnit;
            Assert.That(Copies(view).Select(copy => Vector3.Distance(copy.transform.position, view.Body.transform.position)), Is.All.EqualTo(drawnPixel).Within(1e-4f));
        }

        [Test]
        public void Recoil_CopiesMoveWithTheLayers()
        {
            var view = CreateView();
            _outline.Show(view);

            _factory.ShowOffset(view, new Vector2(0.5f, 0.25f));
            _outline.Show(view);

            AssertOutlined(view);
        }

        [Test]
        public void GearShownAndHiddenMeanwhile_CopiesFollow()
        {
            var view = CreateView();
            _outline.Show(view);

            Wear(view, UnitLayer.Helmet);
            _outline.Show(view);
            Assert.That(Copies(view), Has.Length.EqualTo(8), "the helmet came");
            AssertOutlined(view);

            Wear(view);
            _outline.Show(view);
            Assert.That(Copies(view), Has.Length.EqualTo(4), "and went");
            AssertOutlined(view);
        }

        [Test]
        public void Fading_CopiesHaveTheLayersAlpha()
        {
            var view = CreateView();
            _outline.Show(view);
            int writes = _outline.Writes;

            view.Body.color = new Color(0.8f, 0.8f, 0.8f, 0.4f);
            _outline.Show(view);

            Assert.That(_outline.Writes, Is.EqualTo(writes + 1), "the alpha alone");
            AssertOutlined(view);
        }

        [Test]
        public void AnotherView_TakesTheCopiesOver()
        {
            var first = CreateView();
            var second = CreateView(Facing.Left);
            _outline.Show(first);
            var copies = Copies(first);

            _outline.Show(second);

            Assert.That(Copies(first), Is.Empty);
            Assert.That(first.Outline, Is.Null);
            Assert.That(Copies(second), Is.EquivalentTo(copies), "the same renderers");
            AssertOutlined(second);
        }

        [Test]
        public void Hide_ViewAsItWas()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Armor);
            int children = view.Layers.childCount;
            var colors = view.Renderers.Select(layer => layer.color).ToArray();
            _outline.Show(view);

            _outline.Hide();

            Assert.That(view.Layers.childCount, Is.EqualTo(children));
            Assert.That(view.Outline, Is.Null);
            Assert.That(view.Renderers.Select(layer => layer.color), Is.EqualTo(colors));
            Assert.That(view.Renderers.Select(layer => layer.sharedMaterial), Is.All.SameAs(view.OwnMaterial));

            _outline.Show(view);
            AssertOutlined(view);
        }

        /// <summary>What every view goes through on its way to the pool takes the outline at once, not at the next frame.</summary>
        [Test]
        public void ViewGivenBack_OutlineGone()
        {
            var view = CreateView();
            int children = view.Layers.childCount;
            _outline.Show(view);

            _factory.ResetReaction(view);

            Assert.That(view.Layers.childCount, Is.EqualTo(children));
            Assert.That(view.Outline, Is.Null);
        }

        [Test]
        public void ViewDestroyed_TheNextOneIsOutlined()
        {
            var first = CreateView();
            var second = CreateView();
            _outline.Show(first);

            _rig.Destroyer.Destroy(first.Root);
            _outline.Show(second);

            AssertOutlined(second);
        }

        [Test]
        public void ViewDestroyed_HideAndDisposeDoNothing()
        {
            var view = CreateView();
            _outline.Show(view);
            _rig.Destroyer.Destroy(view.Root);

            Assert.That(() => _outline.Hide(), Throws.Nothing);
            Assert.That(() => _outline.Dispose(), Throws.Nothing);
        }

        [Test]
        public void Dispose_CopiesAndMaterialGone_ViewStays()
        {
            var view = CreateView();
            int children = view.Layers.childCount;
            _outline.Show(view);
            var material = Copies(view)[0].sharedMaterial;

            _outline.Dispose();

            Assert.That(material == null, Is.True);
            Assert.That(view.Layers.childCount, Is.EqualTo(children));
            Assert.That(view.Outline, Is.Null);
        }

        [Test]
        public void UnchangedFrame_WritesAndAllocatesNothing()
        {
            var view = CreateView();
            Wear(view, UnitLayer.Armor, UnitLayer.MainHand);
            _outline.Show(view);
            int writes = _outline.Writes;

            Assert.That(() => _outline.Show(view), Is.Not.AllocatingGCMemory());

            Assert.That(_outline.Writes, Is.EqualTo(writes));
        }

        /// <summary>A body in the first frame of its fall, without gear.</summary>
        private UnitView CreateView(Facing facing = Facing.Right)
        {
            return CreateView(_rig.Config.FallbackLook, facing);
        }

        private UnitView CreateView(BodyLook look, Facing facing)
        {
            var view = _factory.Create();
            _factory.Apply(view, look, look.Tint);
            _rig.Animator.Lie(view, facing, isFalling: true, Start);
            _rig.Animator.Animate(view, Start);
            return view;
        }

        /// <summary>A screen this many pixels high, the camera at this zoom.</summary>
        private void SetScreen(int height, float zoom)
        {
            var camera = _rig.Scene.Camera;
            camera.orthographicSize = zoom;
            if (camera.pixelHeight == height)
            {
                return;
            }

            _screen = new RenderTexture(height * 16 / 9, height, 0);
            camera.targetTexture = _screen;
            Assert.That(camera.pixelHeight, Is.EqualTo(height), "precondition");
        }

        /// <summary>The view wears gear on these layers only.</summary>
        private void Wear(UnitView view, params UnitLayer[] layers)
        {
            var gear = new WornGear[Enum.GetValues(typeof(UnitLayer)).Length];
            foreach (var layer in layers)
            {
                gear[(int)layer] = new WornGear(CreateGear(), Color.cyan);
            }

            _rig.Layers.Apply(view, gear);
            _rig.Animator.Animate(view, Start);
        }

        /// <summary>As many frames as the rig's fallback look has.</summary>
        private GearClips CreateGear()
        {
            return new GearClips
            {
                Idle = _rig.CreateClip(2),
                Walk = _rig.CreateClip(4),
                Die = _rig.CreateClip(3),
                Swings = { _rig.CreateSwing(SwingMotion.Strike, 4) },
            };
        }

        /// <summary>What is drawn under the view's layers beside them.</summary>
        private SpriteRenderer[] Copies(UnitView view)
        {
            return view.Layers.GetComponentsInChildren<SpriteRenderer>().Where(renderer => renderer.enabled && !view.Renderers.Contains(renderer)).ToArray();
        }

        /// <summary>Each shown layer has one copy each way, the config's map art pixels out in whole screen pixels, rounded up, with its sprite, scale and alpha; nothing else is copied.</summary>
        private void AssertOutlined(UnitView view)
        {
            var copies = Copies(view);
            var shown = view.Renderers.Where(layer => layer.enabled).ToArray();
            float perUnit = _rig.Scene.Camera.pixelHeight / (2f * _rig.Scene.Camera.orthographicSize) * Mathf.Abs(view.Layers.localScale.y);
            Assert.That(view.Outline, Is.SameAs(_outline));
            Assert.That(copies, Has.Length.EqualTo(_ways.Length * shown.Length));
            foreach (var layer in shown)
            {
                // Every generated frame is a sprite of its own.
                var own = copies.Where(copy => copy.sprite == layer.sprite).ToArray();
                float distance = Mathf.Ceil((_rig.Config.TargetOutlineWidth / _rig.Config.ArtPixelsPerUnit * perUnit) - 0.01f) / perUnit;
                foreach (var way in _ways)
                {
                    int there = own.Count(copy => Vector2.Distance(view.Layers.InverseTransformVector(copy.transform.position - layer.transform.position), way * distance) < 1e-4f);
                    Assert.That(there, Is.EqualTo(1), $"{layer.name} {way}");
                }

                Assert.That(own.Select(copy => Vector3.Distance(copy.transform.lossyScale, layer.transform.lossyScale)), Is.All.LessThan(1e-4f));
                Assert.That(own.Select(copy => copy.color.a), Is.All.EqualTo(layer.color.a));
            }
        }
    }
}
