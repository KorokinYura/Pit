using System.Collections.Generic;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>The shipped looks: complete for every class and enemy, and the placeholder sheets cut as the plan says.</summary>
    public sealed class LooksTests
    {
        private const string PresentationConfigPath = "Assets/_Pit/Presentation/PresentationConfig.asset";
        private const string PlaceholderFolder = "Assets/_Pit/Art/Placeholders/Units/";
        private const float PlaceholderPixelsPerUnit = 64f;

        [Test]
        public void EveryShippedClassAndEnemy_HasCompleteLook()
        {
            var looks = ShippedLooks();

            Assert.That(looks, Is.Not.Empty);
            foreach (var (name, look, _) in looks)
            {
                AssertComplete(look, name);
            }
        }

        [Test]
        public void ShippedFallbackLook_IsComplete()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);

            AssertComplete(config.FallbackLook, "FallbackLook");
            Assert.That(config.MoveThreshold, Is.GreaterThan(0f));
            Assert.That(config.StopThreshold, Is.InRange(0f, config.MoveThreshold), "walking keeps going at a lower speed than it starts at");
            Assert.That(config.FacingDeadZone, Is.InRange(0f, 0.5f));
        }

        [Test]
        public void Placeholders_CutAsPlanned()
        {
            var expected = new HashSet<string> { "warrior", "rat", "rat_king" };
            foreach (var (name, look, _) in ShippedLooks())
            {
                if (!expected.Remove(name))
                {
                    continue;
                }

                Assert.That(look.Idle.Front, Has.Length.EqualTo(2), name);
                Assert.That(look.Walk.Front, Has.Length.EqualTo(4), name);
                Assert.That(look.Attack.Front, Has.Length.EqualTo(4), name);
                Assert.That(look.AttackHitFrame, Is.EqualTo(2), name);
                Assert.That(look.Die.Front, Has.Length.EqualTo(3), name);
                Assert.That(AssetDatabase.GetAssetPath(look.Idle.Front[0]), Is.EqualTo(PlaceholderFolder + name + ".png"), name);
                foreach (var clip in new[] { look.Idle, look.Walk, look.Attack, look.Die })
                {
                    for (int i = 0; i < clip.Front.Length; i++)
                    {
                        Assert.That(clip.Back[i], Is.Not.SameAs(clip.Front[i]), $"{name}: front and back frames differ");
                    }
                }
            }

            Assert.That(expected, Is.Empty, "every placeholder has its content asset");
        }

        /// <summary>
        /// Point filtered, the placeholders' 64 pixels per unit, pivot at the feet (bottom center), and as wide as the
        /// body's footprint projects: a ground diameter is √2/2 as wide on screen on the 2:1 grid, so 2·r·√2/2 = r·√2.
        /// </summary>
        [Test]
        public void Placeholders_PointFilteredPivotAtFeet_AsWideAsFootprint()
        {
            var config = AssetDatabase.LoadAssetAtPath<PresentationConfig>(PresentationConfigPath);
            var looks = ShippedLooks();
            looks.Add(("fallback", config.FallbackLook, -1f));
            foreach (var (name, look, radius) in looks)
            {
                foreach (var sprite in Sprites(look))
                {
                    string label = $"{name}: {sprite.name}";
                    Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), label);
                    Assert.That(sprite.pixelsPerUnit, Is.EqualTo(PlaceholderPixelsPerUnit), label);
                    Assert.That(sprite.pivot.x, Is.EqualTo(sprite.rect.width / 2f).Within(1e-3f), label);
                    Assert.That(sprite.pivot.y, Is.EqualTo(0f).Within(1e-3f), label);
                    if (radius > 0f)
                    {
                        Assert.That(sprite.bounds.size.x, Is.EqualTo(radius * Mathf.Sqrt(2f)).Within(1f / PlaceholderPixelsPerUnit), label);
                    }
                }
            }
        }

        /// <summary>Each shipped class and enemy: its key, its look and its body radius.</summary>
        private List<(string Name, BodyLook Look, float Radius)> ShippedLooks()
        {
            var looks = new List<(string, BodyLook, float)>();
            foreach (var asset in new ShippedContent().LoadCatalog().Assets)
            {
                switch (asset)
                {
                    case ClassAsset characterClass:
                        looks.Add((characterClass.name, characterClass.Look, characterClass.BodyRadius));
                        break;
                    case EnemyAsset enemy:
                        looks.Add((enemy.name, enemy.Look, enemy.BodyRadius));
                        break;
                }
            }

            return looks;
        }

        private IEnumerable<Sprite> Sprites(BodyLook look)
        {
            foreach (var clip in new[] { look.Idle, look.Walk, look.Attack, look.Die })
            {
                foreach (var sprite in clip.Front)
                {
                    yield return sprite;
                }

                foreach (var sprite in clip.Back)
                {
                    yield return sprite;
                }
            }
        }

        private void AssertComplete(BodyLook look, string name)
        {
            Assert.That(look, Is.Not.Null, name);
            Assert.That(look.Idle.IsComplete, Is.True, $"{name}: idle");
            Assert.That(look.Walk.IsComplete, Is.True, $"{name}: walk");
            Assert.That(look.Attack.IsComplete, Is.True, $"{name}: attack");
            Assert.That(look.Die.IsComplete, Is.True, $"{name}: die");
            Assert.That(look.IsAttackComplete, Is.True, $"{name}: the hit frame is inside the attack clip");
            Assert.That(look.Tint.a, Is.GreaterThan(0f), $"{name}: tint");
        }
    }
}
