using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Hits;
using Pit.Sim.Combat;
using Pit.Sim.Locations;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using TMPro;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Pit.Tests.Presentation
{
    public sealed class HitNumbersTests
    {
        /// <summary>A drawn alpha is a byte: one step of it.</summary>
        private const float AlphaStep = 1f / 255f;

        private HitNumbersStage _stage = null!;
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private HitNumbers _numbers = null!;
        private Entity _hero;

        [SetUp]
        public void CreateWorld()
        {
            _stage = new HitNumbersStage();
            _sim = _stage.Sim;
            _rig = _stage.Rig;
            _frame = _stage.Frame;
            _numbers = _stage.Numbers;
            _hero = _stage.Hero;
        }

        [TearDown]
        public void DisposeWorld()
        {
            _stage?.Dispose();
            _stage = null!;
        }

        [Test]
        public void NewTick_ShowsNumberPerHitOfWatchedLocation()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(2));
            Assert.That(Texts(), Is.EquivalentTo(new[] { "3", "4" }));
        }

        /// <summary>To the nearest whole point; a heal that rounds to none shows nothing.</summary>
        [Test]
        public void Hundredths_ShownAsWholePoints()
        {
            var entities = _sim.EntityManager;
            entities.SetComponentData(_hero, new Health { Current = 5000 });
            entities.AddComponentData(entities.CreateEntity(), new HealRequest { Target = _hero, Amount = 750 });
            entities.AddComponentData(entities.CreateEntity(), new HealRequest { Target = _hero, Amount = 40 });
            entities.AddComponentData(entities.CreateEntity(), new DamageRequest { Target = _hero, Amount = 1635 });
            _sim.Tick();

            Draw();

            Assert.That(Texts(), Is.EquivalentTo(new[] { "16", "+8" }));
        }

        /// <summary>An area strikes a whole ring of rats in one tick: each has a number of its own.</summary>
        [Test]
        public void AreaHit_ANumberOnEachTarget()
        {
            const int count = 8;
            const float distance = 1.3f;
            _stage.Dispose();
            _stage = null!;
            _stage = new HitNumbersStage(new AreaContent().Add(new TestContent().Create()));
            var middle = new float2(6.5f, 6.5f);
            _stage.Sim.Teleport(_stage.Hero, middle);
            var rats = new Entity[count];
            for (int i = 0; i < count; i++)
            {
                math.sincos(i * 2f * math.PI / count, out float y, out float x);
                rats[i] = _stage.Sim.SpawnEnemy("rat", "field", middle + distance * new float2(x, y));
            }

            _stage.Sim.Tick();
            _stage.Draw();
            _stage.Sim.OrderSkill(_stage.Hero, AreaContent.Spin, rats[0]);
            _stage.Sim.Tick();
            _stage.Draw(0.01f);

            Assert.That(_stage.Texts(), Is.EqualTo(Enumerable.Repeat("12", count)), "12 attack against no defense, on each");
            Assert.That(_stage.ActiveNumbers().Select(number => (Vector2)number.transform.localPosition).Distinct().Count(), Is.EqualTo(count), "each over its own rat");
        }

        [Test]
        public void HitInOtherLocation_NoNumber()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "cellar");
            _sim.RequestDamage(other, 5);
            _sim.Tick();
            Assert.That(CountHitEvents(), Is.EqualTo(1), "precondition: the hit happened");

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(ActiveNumbers(), Is.Empty);
        }

        [Test]
        public void HitOnEnemy_EnemyHitColor()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.Tick();

            Draw();

            var number = NumberWithText("3");
            Assert.That(number.color, Is.EqualTo(_rig.Config.EnemyHitColor));
            Assert.That(number.font, Is.EqualTo(_rig.Config.FieldFont));
            Assert.That(number.renderer.sortingLayerName, Is.EqualTo(_rig.Config.OverlayLayer));
            Assert.That(number.transform.localScale.x, Is.EqualTo(_rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x).Within(SizeStep()));
        }

        [Test]
        public void CritOnEnemy_BiggerAndEnemyCritColor()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.RequestDamage(rat, 7, isCritical: true);
            _sim.Tick();

            Draw();

            var normal = NumberWithText("3");
            var crit = NumberWithText("7");
            Assert.That(crit.color, Is.EqualTo(_rig.Config.EnemyCritColor));
            AssertCritSize(crit, normal);
        }

        /// <summary>Both are on the overlay layer, where an equal order would leave it to the renderer.</summary>
        [Test]
        public void Number_DrawnOverTheHealthBars()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();

            var bars = _rig.Scene.ViewRoot.GetComponentsInChildren<SortingGroup>().Where(group => group.sortingLayerName == _rig.Config.OverlayLayer).ToList();
            Assert.That(bars, Is.Not.Empty, "precondition: the hero has a health bar");
            Assert.That(bars, Has.All.Matches<SortingGroup>(bar => bar.sortingOrder < NumberWithText("4").renderer.sortingOrder));
        }

        [Test]
        public void HitOnCharacter_CharacterHitColor()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 9, isCritical: true);
            _sim.Tick();

            Draw();

            var normal = NumberWithText("4");
            var crit = NumberWithText("9");
            Assert.That(normal.color, Is.EqualTo(_rig.Config.CharacterHitColor));
            Assert.That(crit.color, Is.EqualTo(_rig.Config.CharacterHitColor), "a crit on a character stays red");
            AssertCritSize(crit, normal);
        }

        /// <summary>The word stands before the lowered number, in a color of its own on either side, at the size of any other hit's.</summary>
        [Test]
        public void BlockedHit_TheWordInItsOwnColor([Values] bool isOnCharacter)
        {
            var target = isOnCharacter ? _hero : _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(target, 3);
            _sim.RequestDamage(target, 7, isBlocked: true);
            _sim.Tick();

            Draw();

            var blocked = NumberWithText("Block 7");
            Assert.That(blocked.color, Is.EqualTo(_rig.Config.BlockColor));
            Assert.That(blocked.transform.localScale.x, Is.EqualTo(NumberWithText("3").transform.localScale.x));
        }

        /// <summary>At the camera's nearest and farthest zoom and where a font pixel is rounded most, up and down.</summary>
        [Test]
        public void BlockedHit_ClearOfTheHealthBar([Values(3f, 6f, 7f, 8f, 12f)] float zoom, [Values] bool isCritical)
        {
            _rig.Scene.Camera.orthographicSize = zoom;
            _sim.RequestDamage(_hero, 7, isCritical: isCritical, isBlocked: true);
            _sim.Tick();

            Draw();

            Assert.That(_frame.Units.TryGetView(_hero, out var view) && view.IsHealthBarShown, Is.True, "precondition: wounded");
            float barTop = view!.HealthBar.GetComponentsInChildren<SpriteRenderer>().Max(part => part.bounds.max.y);
            Assert.That(DrawnHeights(NumberWithText("Block 7")).Bottom, Is.GreaterThan(barTop));
        }

        /// <summary>Whole font pixels, so as crisp as a glyph at every zoom: six of a plain space, three with what the game ships.</summary>
        [Test]
        public void BlockedHit_FontPixelsBetweenTheWordAndTheNumber_AsInTheConfig([Values] bool isCritical, [Values] bool isPlainSpace)
        {
            if (isPlainSpace)
            {
                _rig.Config.NumberWordSpacing = 0f;
            }

            // TextMeshPro draws one around every glyph.
            const int margins = 2;
            _sim.RequestDamage(_hero, 7, isCritical: isCritical, isBlocked: true);
            _sim.Tick();

            Draw();

            var number = NumberWithText("Block 7");
            var characters = number.textInfo.characterInfo;
            float gap = characters["Block ".Length].vertex_BL.position.x - characters["Bloc".Length].vertex_TR.position.x;
            Assert.That(gap * number.font.faceInfo.pointSize + margins, Is.EqualTo(isPlainSpace ? 6f : 3f).Within(1e-3f));
        }

        [Test]
        public void BlockedCrit_TheSameAtACritsSize()
        {
            _sim.RequestDamage(_hero, 3, isBlocked: true);
            _sim.RequestDamage(_hero, 7, isCritical: true, isBlocked: true);
            _sim.Tick();

            Draw();

            var crit = NumberWithText("Block 7");
            Assert.That(crit.color, Is.EqualTo(_rig.Config.BlockColor));
            AssertCritSize(crit, NumberWithText("Block 3"));
            // While it rises too: the size is asked for again in every frame.
            Draw(0.01f);
            AssertCritSize(crit, NumberWithText("Block 3"));
        }

        /// <summary>The word alone, for nothing was taken, in a blocked hit's color and place at a plain hit's size.</summary>
        [Test]
        public void ParriedHit_TheWordAlone([Values] bool isOnCharacter)
        {
            var target = isOnCharacter ? _hero : _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(target, 7, isBlocked: true);
            _sim.RequestDamage(target, 0, isParried: true);
            _sim.Tick();

            Draw();

            var (parried, blocked) = (NumberWithText("Parry"), NumberWithText("Block 7"));
            Assert.That(parried.color, Is.EqualTo(_rig.Config.BlockColor));
            Assert.That(parried.transform.localPosition, Is.EqualTo(blocked.transform.localPosition));
            Assert.That(parried.transform.localScale, Is.EqualTo(blocked.transform.localScale));
        }

        [Test]
        public void Heal_HealColor()
        {
            _sim.EntityManager.SetHealth(_hero, 50);
            _sim.RequestHeal(_hero, 10);
            _sim.Tick();

            Draw();

            var number = NumberWithText("+10");
            Assert.That(number.color, Is.EqualTo(_rig.Config.HealColor));
            Assert.That(number.transform.localScale.x, Is.EqualTo(_rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x).Within(SizeStep()));
        }

        [Test]
        public void ManaRestore_BlueNumber()
        {
            _sim.SetMana(_hero, 10);
            _sim.RequestMana(_hero, 40);
            _sim.Tick();

            Draw();

            var number = NumberWithText("+40");
            Assert.That(number.color, Is.EqualTo(_rig.Config.ManaColor));
            Assert.That(number.transform.localScale.x, Is.EqualTo(_rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x).Within(SizeStep()));
        }

        /// <summary>Health and mana that come back in one tick (each regeneration step) start at heights of their own and rise together.</summary>
        [Test]
        public void HealAndManaInOneTick_NumbersNeverOverlap()
        {
            _sim.EntityManager.SetHealth(_hero, 50);
            _sim.SetMana(_hero, 10);
            _sim.RequestHeal(_hero, 30);
            _sim.RequestMana(_hero, 40);
            _sim.Tick();

            Draw();

            var heal = NumberWithText("+30");
            var mana = NumberWithText("+40");
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out var feet), Is.True);
            Assert.That(mana.transform.localPosition.y - feet.y, Is.EqualTo(_rig.Config.ManaNumberStartHeight * _rig.Scene.Grid.cellSize.x).Within(SettleStep()));
            for (int step = 0; step < 5; step++)
            {
                Assert.That(DrawnHeights(mana).Bottom, Is.GreaterThan(DrawnHeights(heal).Top), $"step {step}");
                DrawShare(0.15f);
            }
        }

        [Test]
        public void ManaRestoredInOtherLocation_NoNumber()
        {
            var other = _sim.Hire("other", "warrior");
            _sim.SendGroup(_sim.CreateGroup(other), "cellar");
            _sim.SetMana(other, 10);
            _sim.RequestMana(other, 40);
            _sim.Tick();
            Assert.That(_sim.CountEntitiesWith<ManaEvent>(), Is.EqualTo(1), "precondition: it came back");

            Draw();

            Assert.That(_numbers.ActiveCount, Is.Zero);
        }

        /// <summary>One material for every kind, so they share an SRP batch (still a draw per number); what it draws is checked in PlayMode (HitNumberOutlineTests).</summary>
        [Test]
        public void EveryKind_DrawnWithTheConfigsOutline()
        {
            _sim.EntityManager.SetHealth(_hero, 50);
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 9, isCritical: true);
            _sim.RequestHeal(_hero, 10);
            _sim.Tick();

            Draw();

            Assert.That(Texts(), Is.EquivalentTo(new[] { "4", "9", "+10" }));
            var material = NumberWithText("4").renderer.sharedMaterial;
            AssertOutline(material);
            Assert.That(material.mainTexture, Is.SameAs(_rig.Config.FieldFont.atlasTexture));
            Assert.That(NumberWithText("9").renderer.sharedMaterial, Is.SameAs(material));
            Assert.That(NumberWithText("+10").renderer.sharedMaterial, Is.SameAs(material));
        }

        [Test]
        public void OutlineChangedInTheConfig_NumbersOnScreenFollow()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();

            _rig.Config.NumberOutlineColor = new Color(0.3f, 0f, 0.1f, 0.9f);
            _rig.Config.NumberOutlineWidth = 0.9f;
            Draw(0.01f);

            AssertOutline(NumberWithText("4").renderer.sharedMaterial);
        }

        [Test]
        public void Dispose_DestroysTheOutlineMaterial_NotTheFonts()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            var material = NumberWithText("4").renderer.sharedMaterial;
            var fontMaterial = _rig.Config.FieldFont.material;
            Assert.That(material, Is.Not.SameAs(fontMaterial), "precondition: a material of its own");

            _numbers.Dispose();

            Assert.That(material == null, Is.True);
            Assert.That(fontMaterial != null, Is.True);
        }

        /// <summary>
        /// TextMeshPro draws one font pixel of margin around a glyph: room for the widest outline, and no more, so it ends
        /// before the next glyph's body.
        /// </summary>
        [Test]
        public void GlyphMargin_IsOneFontPixel()
        {
            _sim.RequestDamage(_hero, 10);
            _sim.Tick();

            Draw();

            var number = NumberWithText("10");
            for (int i = 0; i < number.textInfo.characterCount; i++)
            {
                var character = number.textInfo.characterInfo[i];
                var glyph = character.textElement.glyph.glyphRect;
                float unit = 1f / number.font.faceInfo.pointSize;
                var size = character.vertex_TR.position - character.vertex_BL.position;
                Assert.That(size.x, Is.EqualTo((glyph.width + 2) * unit).Within(1e-4f));
                Assert.That(size.y, Is.EqualTo((glyph.height + 2) * unit).Within(1e-4f));
            }
        }

        /// <summary>
        /// The outline's shader looks one font pixel past a glyph's margin of one: ink there would be drawn as a piece of
        /// another glyph. A read past the atlas' edge follows its wrap mode, as the shader's does.
        /// </summary>
        [Test]
        public void Atlas_TwoEmptyTexelsAroundEveryGlyphOfANumber()
        {
            const int reach = 2;
            var font = _rig.Config.FieldFont;
            var atlas = font.atlasTexture;
            foreach (char letter in "0123456789+BlockParry")
            {
                var rect = font.characterLookupTable[letter].glyph.glyphRect;
                for (int y = rect.y - reach; y < rect.y + rect.height + reach; y++)
                {
                    for (int x = rect.x - reach; x < rect.x + rect.width + reach; x++)
                    {
                        bool isInside = x >= rect.x && x < rect.x + rect.width && y >= rect.y && y < rect.y + rect.height;
                        Assert.That(isInside || atlas.GetPixel(x, y).a == 0f, Is.True, $"ink at ({x}, {y}), beside '{letter}'");
                    }
                }
            }
        }

        [Test]
        public void Prewarmed_AsManyNumbersAtOnce_MakeNoObject()
        {
            int count = _rig.Config.HitNumberPrewarm;
            Draw();
            int before = _rig.Scene.ViewRoot.childCount;

            _numbers.Prewarm();

            int objects = _rig.Scene.ViewRoot.childCount;
            Assert.That(objects, Is.EqualTo(before + count), "made at the start");
            Assert.That((_numbers.ActiveCount, ActiveNumbers().Count), Is.EqualTo((0, 0)), "none is shown before the first hit");
            for (int i = 0; i < count; i++)
            {
                _sim.RequestDamage(_hero, 1 + i);
            }

            _sim.Tick();
            Draw();

            Assert.That(Texts(), Is.EquivalentTo(Enumerable.Range(1, count).Select(amount => amount.ToString())));
            Assert.That(_rig.Scene.ViewRoot.childCount, Is.EqualTo(objects), "taken from the pool");
        }

        /// <summary>The first layout of a text readies the code and the mesh: it is done with every sign a number can show.</summary>
        [Test]
        public void Prewarmed_TextsLaidOutHidden_WithEveryGlyph()
        {
            // The kinds take turns.
            _rig.Config.HitNumberPrewarm = System.Enum.GetValues(typeof(NumberKind)).Length;
            _numbers.Prewarm();

            var texts = _rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>(true);
            Assert.That(texts, Has.Length.EqualTo(_rig.Config.HitNumberPrewarm), "precondition");
            foreach (var text in texts)
            {
                Assert.That(text.gameObject.activeSelf, Is.False);
                Assert.That(text.text, Is.Not.Empty);
                Assert.That(text.textInfo.characterCount, Is.EqualTo(text.text.Length), "laid out");
                Assert.That(text.mesh.vertexCount, Is.GreaterThanOrEqualTo(4 * text.text.Length), "its mesh is built");
            }

            Assert.That(string.Concat(texts.Select(text => text.text)).Distinct(), Is.SupersetOf("0123456789+BlockParry".Distinct()));
        }

        /// <summary>
        /// Whatever kind each of the prewarmed was made as, the word with a number of three digits fits in its arrays. Those are
        /// asked, not the garbage: in the editor TextMeshPro makes a string of every text it is given, in a player none.
        /// </summary>
        [Test]
        public void Prewarmed_BlockedHits_GrowNoText()
        {
            int count = _rig.Config.HitNumberPrewarm;
            _sim.EntityManager.SetComponentData(_hero, new Health { Current = 100_000 * StatRules.Point });
            _numbers.Prewarm();
            var texts = _rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>(true);
            var arrays = texts.Select(ArraysOf).ToList();
            for (int i = 0; i < count; i++)
            {
                _sim.RequestDamage(_hero, 123, isBlocked: true);
            }

            _sim.Tick();
            Draw();

            Assert.That(Texts(), Is.EqualTo(Enumerable.Repeat("Block 123", count)), "precondition: all of them shown");
            Assert.That(texts.Select(ArraysOf), Is.EqualTo(arrays));

            (int, int) ArraysOf(TextMeshPro text) => (text.textInfo.meshInfo[0].vertices.Length, text.textInfo.characterInfo.Length);
        }

        /// <summary>What a prewarmed number was laid out with is gone when it shows its first hit.</summary>
        [Test]
        public void Prewarmed_NumberLooksAsANewOne()
        {
            _numbers.Prewarm();
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();

            var number = NumberWithText("4");
            Assert.That(number.color, Is.EqualTo(_rig.Config.CharacterHitColor));
            Assert.That(DrawnAlpha(number), Is.EqualTo(1f).Within(AlphaStep));
            Assert.That(number.textInfo.characterCount, Is.EqualTo(1));
            Assert.That(number.mesh.vertices.Skip(4), Has.All.EqualTo(Vector3.zero), "nothing left of the longer text");
            Assert.That(number.transform.localScale.x, Is.EqualTo(_rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x).Within(SizeStep()));
        }

        /// <summary>The font is static: a layout fills no atlas, so the prewarm changes no asset on the disk.</summary>
        [Test]
        public void Prewarm_LeavesTheFontAssetUnchanged()
        {
            var font = _rig.Config.FieldFont;
            Assert.That(font.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static));
            Assert.That(EditorUtility.IsDirty(font), Is.False, "precondition");

            _numbers.Prewarm();

            Assert.That(EditorUtility.IsDirty(font) || EditorUtility.IsDirty(font.atlasTexture), Is.False);
        }

        [Test]
        public void SameTickTwice_NoDuplicate()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));
            Assert.That(ActiveNumbers().Count, Is.EqualTo(1));
        }

        [Test]
        public void SeveralTicksInOneFrame_OnlyNewestTickNumbers()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            _sim.RequestDamage(rat, 3);
            _sim.Tick();
            _sim.RequestDamage(rat, 7);
            _sim.Tick();

            Draw();

            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));
            Assert.That(Texts(), Is.EqualTo(new[] { "7" }));
        }

        [Test]
        public void Number_RisesAndIsReleasedAfterNumberSeconds()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            var number = NumberWithText("4");
            var start = number.transform.localPosition;
            float seconds = _rig.Config.NumberSeconds;
            float rise = _rig.Config.NumberRise * _rig.Scene.Grid.cellSize.x;

            Draw(seconds * 0.5f);
            Assert.That(number.transform.localPosition.y - start.y, Is.EqualTo(rise * 0.5f).Within(1.01f / PixelsPerUnit()), "to a whole pixel");
            Assert.That(number.transform.localPosition.x, Is.EqualTo(start.x).Within(1e-5f));
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1));

            Draw(seconds);
            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(number.gameObject.activeSelf, Is.False, "back in the pool");
        }

        [Test]
        public void EveryKind_HoldsFullAlphaThenFadesToTheEnd()
        {
            _sim.EntityManager.SetHealth(_hero, 50);
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 9, isCritical: true);
            _sim.RequestHeal(_hero, 10);
            _sim.Tick();
            float hold = _rig.Config.NumberHoldShare;

            Draw();
            var numbers = ActiveNumbers();
            Assert.That(Texts(), Is.EquivalentTo(new[] { "4", "9", "+10" }));
            AssertAlphas(numbers, 1f, "at the start");

            DrawShare(hold * 0.5f);
            AssertAlphas(numbers, 1f, "in the middle of the hold");

            DrawShare(hold * 0.5f);
            AssertAlphas(numbers, 1f, "at the end of the hold");

            DrawShare((1f - hold) * 0.5f);
            AssertAlphas(numbers, 0.5f, "halfway through the rest");

            DrawShare((1f - hold) * 0.25f);
            AssertAlphas(numbers, 0.25f, "three quarters through the rest");

            DrawShare((1f - hold) * 0.26f);
            Assert.That(_numbers.ActiveCount, Is.Zero, "released at the end");
        }

        [Test]
        public void Fade_ScalesTheColorsAlpha()
        {
            _rig.Config.CharacterHitColor = new Color(1f, 0f, 0f, 0.8f);
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            float hold = _rig.Config.NumberHoldShare;

            Draw();
            var number = NumberWithText("4");
            DrawShare(hold * 0.5f);
            Assert.That(DrawnAlpha(number), Is.EqualTo(0.8f).Within(AlphaStep), "holds the color's alpha");

            DrawShare(hold * 0.5f + (1f - hold) * 0.5f);
            Assert.That(DrawnAlpha(number), Is.EqualTo(0.4f).Within(AlphaStep));
        }

        [TestCase(0f, 0.75f, 0.5f, 0.01f)]
        [TestCase(1f, 1f, 1f, 1f)]
        public void HoldShareAtItsEnds_FadesFromTheStartOrNever(float share, float atQuarter, float atHalf, float nearTheEnd)
        {
            _rig.Config.NumberHoldShare = share;
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();

            Draw();
            var number = NumberWithText("4");
            Assert.That(DrawnAlpha(number), Is.EqualTo(1f).Within(AlphaStep));
            DrawShare(0.25f);
            Assert.That(DrawnAlpha(number), Is.EqualTo(atQuarter).Within(AlphaStep));
            DrawShare(0.25f);
            Assert.That(DrawnAlpha(number), Is.EqualTo(atHalf).Within(AlphaStep));
            DrawShare(0.49f);
            Assert.That(DrawnAlpha(number), Is.EqualTo(nearTheEnd).Within(AlphaStep));

            DrawShare(0.02f);
            Assert.That(_numbers.ActiveCount, Is.Zero, "released at the end");
        }

        /// <summary>The same text in the same color, so nothing but the new number itself asks for a fresh mesh.</summary>
        [Test]
        public void ReusedNumber_StartsUndimmed()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            var faded = NumberWithText("4");
            DrawShare(0.9f);
            Assert.That(DrawnAlpha(faded), Is.LessThan(0.5f), "precondition: it faded");
            DrawShare(0.2f);
            Assert.That(_numbers.ActiveCount, Is.Zero, "precondition: back in the pool");

            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();

            var reused = NumberWithText("4");
            Assert.That(reused, Is.SameAs(faded), "precondition: the same view");
            Assert.That(DrawnAlpha(reused), Is.EqualTo(1f).Within(AlphaStep));
        }

        [Test]
        public void LocationSwitch_ReleasesNumbers()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "cellar");
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1), "precondition: a number in the field");

            _sim.Observe(otherGroup);
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(ActiveNumbers(), Is.Empty);
        }

        [Test]
        public void HubView_NoNumbers()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();
            Assert.That(_numbers.ActiveCount, Is.EqualTo(1), "precondition: a number in the field");

            _sim.Observe(Entity.Null);
            _sim.RequestDamage(_hero, 5);
            _sim.Tick();
            Assert.That(CountHitEvents(), Is.EqualTo(1), "precondition: the hit happened");
            Draw(0.01f);

            Assert.That(_numbers.ActiveCount, Is.EqualTo(0));
            Assert.That(ActiveNumbers(), Is.Empty);
        }

        [Test]
        public void Number_StartsAtTargetsDrawnPosition()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            var ratPosition = _sim.LocalPosition(rat);
            Draw();
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            Assert.That(_sim.EntityManager.Exists(rat) && !_sim.EntityManager.IsComponentEnabled<Dead>(rat), Is.False, "precondition: the rat died");

            Draw(0.05f);

            var above = new Vector3(0f, _rig.Config.NumberStartHeight * _rig.Scene.Grid.cellSize.x, 0f);
            Assert.That(above.y, Is.GreaterThan(0f), "precondition: numbers start above the feet");
            Assert.That(_frame.Units.TryGetViewPosition(_hero, out var heroView), Is.True);
            Assert.That(Vector3.Distance(NumberWithText("4").transform.localPosition, heroView + above), Is.LessThan(SettleStep()), "above the hero's drawn position");
            var ratView = _frame.Projection.ToView(ratPosition);
            Assert.That(Vector3.Distance(NumberWithText("1000").transform.localPosition, ratView + above), Is.LessThan(SettleStep()), "above where the rat fell");
        }

        /// <summary>The number, the star and the corpse agree: the killed enemy's number is over its corpse, not over the event's place.</summary>
        [Test]
        public void KilledTarget_NumberOverItsCorpse()
        {
            var rat = _sim.TickUntilEnemyIn("field");
            Draw();
            _sim.RequestDamage(rat, 1000);
            _sim.Tick();
            using (var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<HitEvent>()))
            {
                var hit = query.GetSingleton<HitEvent>();
                hit.Position += new float2(3f, 0f);
                query.SetSingleton(hit);
            }

            Draw(0.05f);

            Assert.That(_frame.Units.TryGetView(rat, out _), Is.False, "precondition: it fell");
            Assert.That(_frame.Units.TryGetDrawn(rat, out var corpse), Is.True, "precondition: its corpse is drawn");
            var above = new Vector3(0f, _rig.Config.NumberStartHeight * _rig.Scene.Grid.cellSize.x, 0f);
            Assert.That(Vector3.Distance(NumberWithText("1000").transform.localPosition, corpse!.Position + above), Is.LessThan(SettleStep()));
        }

        /// <summary>A font pixel of uneven width is what looks broken in a pixel font, so it is whole screen pixels at every zoom.</summary>
        [TestCase(3f)]
        [TestCase(6f)]
        [TestCase(7f)]
        [TestCase(12f)]
        // Here 0.9 and 1.35 screen pixels per font pixel both round to one.
        [TestCase(16f)]
        public void EveryZoom_FontPixelIsWholeScreenPixels_CritStillBigger(float zoom)
        {
            _rig.Scene.Camera.orthographicSize = zoom;
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 9, isCritical: true);
            _sim.Tick();

            Draw();

            float normal = ScreenPixelsPerFontPixel(NumberWithText("4"));
            float crit = ScreenPixelsPerFontPixel(NumberWithText("9"));
            Assert.That(normal, Is.GreaterThan(0.99f).And.EqualTo(Mathf.Round(normal)).Within(1e-3f));
            Assert.That(crit, Is.EqualTo(Mathf.Round(crit)).Within(1e-3f));
            Assert.That(crit, Is.GreaterThan(normal + 0.5f));
        }

        [Test]
        public void ZoomWhileShown_FontPixelStaysWhole()
        {
            _sim.RequestDamage(_hero, 4);
            _sim.Tick();
            Draw();

            _rig.Scene.Camera.orthographicSize = 7f;
            Draw(0.01f);

            float pixels = ScreenPixelsPerFontPixel(NumberWithText("4"));
            Assert.That(pixels, Is.EqualTo(Mathf.Round(pixels)).Within(1e-3f));
        }

        /// <summary>
        /// A glyph's edge on the middle of a screen pixel is drawn to either side of it by rounding noise; an odd digit
        /// count is centered by half a font pixel, so both kinds are checked.
        /// </summary>
        [Test]
        public void GlyphEdges_KeepOffPixelCenters()
        {
            _rig.Scene.Camera.transform.position = new Vector3(0.123f, 0.456f, -10f);
            _sim.RequestDamage(_hero, 4);
            _sim.RequestDamage(_hero, 14);
            _sim.RequestDamage(_hero, 5, isBlocked: true);
            _sim.RequestDamage(_hero, 15, isCritical: true, isBlocked: true);
            _sim.Tick();

            Draw();
            for (int frame = 0; frame < 10; frame++)
            {
                AssertOffPixelCenters(NumberWithText("4"));
                AssertOffPixelCenters(NumberWithText("14"));
                AssertOffPixelCenters(NumberWithText("Block 5"));
                AssertOffPixelCenters(NumberWithText("Block 15"));
                Draw(0.05f);
            }
        }

        private void AssertOffPixelCenters(TextMeshPro number)
        {
            for (int i = 0; i < number.textInfo.characterCount; i++)
            {
                var corner = number.transform.TransformPoint(number.textInfo.characterInfo[i].vertex_BL.position);
                var screen = _rig.Scene.Camera.WorldToScreenPoint(corner);
                Assert.That(Mathf.Abs(Mathf.Repeat(screen.x, 1f) - 0.5f), Is.GreaterThan(0.2f), $"x of {number.text}");
                Assert.That(Mathf.Abs(Mathf.Repeat(screen.y, 1f) - 0.5f), Is.GreaterThan(0.2f), $"y of {number.text}");
            }
        }

        private void AssertOutline(Material material)
        {
            Assert.That(material.shader, Is.SameAs(_rig.Config.NumberShader));
            // A material converts its colors to linear and back.
            Assert.That(Vector4.Distance(material.GetColor("_OutlineColor"), _rig.Config.NumberOutlineColor), Is.LessThan(1e-4f));
            Assert.That(material.GetFloat("_OutlineWidth"), Is.EqualTo(_rig.Config.NumberOutlineWidth));
        }

        private void AssertCritSize(TextMeshPro crit, TextMeshPro normal)
        {
            float size = _rig.Config.CritNumberScale * _rig.Config.NumberSize * _rig.Scene.Grid.cellSize.x;
            Assert.That(crit.transform.localScale.x, Is.GreaterThan(normal.transform.localScale.x));
            Assert.That(crit.transform.localScale.x, Is.EqualTo(size).Within(SizeStep()));
            Assert.That(crit.transform.localScale.y, Is.EqualTo(crit.transform.localScale.x));
        }

        /// <summary>
        /// The lowest and the highest point of the number's drawn characters, outline included. Not its renderer's bounds:
        /// they reach down to the number's origin, below anything drawn.
        /// </summary>
        private (float Bottom, float Top) DrawnHeights(TextMeshPro number)
        {
            var drawn = number.textInfo.characterInfo.Take(number.textInfo.characterCount).Where(character => character.isVisible).ToArray();
            float bottom = drawn.Min(character => character.bottomLeft.y);
            float top = drawn.Max(character => character.topLeft.y);
            return (number.transform.TransformPoint(0f, bottom, 0f).y, number.transform.TransformPoint(0f, top, 0f).y);
        }

        private float PixelsPerUnit()
        {
            var camera = _rig.Scene.Camera;
            return camera.pixelHeight / (2f * camera.orthographicSize);
        }

        /// <summary>How far a number's size may be from the config's: half a screen pixel per font pixel.</summary>
        private float SizeStep()
        {
            return 0.501f * _rig.Config.FieldFont.faceInfo.pointSize / PixelsPerUnit();
        }

        /// <summary>How far from its place a number may be drawn: half a screen pixel along each axis.</summary>
        private float SettleStep()
        {
            return 0.501f * Mathf.Sqrt(2f) / PixelsPerUnit();
        }

        private float ScreenPixelsPerFontPixel(TextMeshPro number)
        {
            return number.transform.lossyScale.x * PixelsPerUnit() / number.font.faceInfo.pointSize;
        }

        private void AssertAlphas(List<TextMeshPro> numbers, float alpha, string when)
        {
            foreach (var number in numbers)
            {
                Assert.That(DrawnAlpha(number), Is.EqualTo(alpha).Within(AlphaStep), $"{number.text} {when}");
            }
        }

        /// <summary>A frame <paramref name="share"/> of a number's life after the last one.</summary>
        private void DrawShare(float share)
        {
            Draw(_rig.Config.NumberSeconds * share);
        }

        private void Draw(float seconds = 1f)
        {
            _stage.Draw(seconds);
        }

        private int CountHitEvents()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<HitEvent>());
            return query.CalculateEntityCount();
        }

        private List<TextMeshPro> ActiveNumbers()
        {
            return _stage.ActiveNumbers();
        }

        private List<string> Texts()
        {
            return _stage.Texts();
        }

        /// <summary>
        /// The alpha of the number's drawn mesh: of the four vertices of every visible character; fails unless the mesh is
        /// built and all of them are the same.
        /// </summary>
        private float DrawnAlpha(TextMeshPro number)
        {
            var colors = number.mesh.colors32;
            var info = number.textInfo;
            int? alpha = null;
            for (int i = 0; i < info.characterCount; i++)
            {
                var character = info.characterInfo[i];
                if (!character.isVisible)
                {
                    continue;
                }

                Assert.That(colors.Length, Is.GreaterThanOrEqualTo(character.vertexIndex + 4), "the number's mesh is built");
                for (int vertex = character.vertexIndex; vertex < character.vertexIndex + 4; vertex++)
                {
                    alpha ??= colors[vertex].a;
                    Assert.That(colors[vertex].a, Is.EqualTo(alpha), "every drawn vertex has the same alpha");
                }
            }

            Assert.That(alpha, Is.Not.Null, "the number has a drawn character");
            return alpha!.Value / 255f;
        }

        private TextMeshPro NumberWithText(string text)
        {
            foreach (var number in ActiveNumbers())
            {
                if (number.text == text)
                {
                    return number;
                }
            }

            throw new AssertionException($"No active number \"{text}\"; shown: {string.Join(", ", Texts())}.");
        }
    }
}
