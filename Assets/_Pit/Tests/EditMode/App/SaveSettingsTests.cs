using System.Reflection;
using NUnit.Framework;
using Pit.App;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.App
{
    public sealed class SaveSettingsTests
    {
        private const string AssetPath = "Assets/_Pit/Presentation/SaveSettings.asset";

        [Test]
        public void ShippedAsset_DefaultIsAChoice_ChoicesAscendingPositive()
        {
            var asset = AssetDatabase.LoadAssetAtPath<SaveSettings>(AssetPath);

            Assert.That(asset, Is.Not.Null, AssetPath);
            Assert.That(asset.AutosaveChoices, Is.Not.Empty);
            Assert.That(asset.AutosaveChoices, Is.All.GreaterThan(0));
            Assert.That(asset.AutosaveChoices, Is.Ordered.Ascending);
            Assert.That(asset.AutosaveChoices, Is.Unique);
            Assert.That(asset.AutosaveChoices, Does.Contain(asset.DefaultAutosaveMinutes));
            Assert.That(asset.Build().AutosaveMinutes, Is.EqualTo(asset.DefaultAutosaveMinutes));
        }

        [Test]
        public void OnValidate_ChoicesPositiveAscending_DefaultAmongThem()
        {
            var settings = ScriptableObject.CreateInstance<SaveSettings>();
            try
            {
                settings.AutosaveChoices = new[] { 10, 0, 2, -3, 2, 5 };
                settings.DefaultAutosaveMinutes = 4;

                Validate(settings);

                Assert.That(settings.AutosaveChoices, Is.EqualTo(new[] { 2, 5, 10 }));
                Assert.That(settings.DefaultAutosaveMinutes, Is.EqualTo(5), "the nearest choice, the larger on a tie");

                settings.AutosaveChoices = new int[0];
                settings.DefaultAutosaveMinutes = 3;
                Validate(settings);
                Assert.That(settings.AutosaveChoices, Is.EqualTo(new[] { 3 }), "no choice left: the default becomes the one");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        /// <summary>Off (0) is a valid default (GameSettings takes it; design README, Saving): it is kept, not moved to a choice.</summary>
        [Test]
        public void OnValidate_DefaultOff_Kept()
        {
            var settings = ScriptableObject.CreateInstance<SaveSettings>();
            try
            {
                settings.AutosaveChoices = new[] { 1, 2, 5 };
                settings.DefaultAutosaveMinutes = 0;

                Validate(settings);

                Assert.That(settings.DefaultAutosaveMinutes, Is.Zero);
                Assert.That(settings.AutosaveChoices, Is.EqualTo(new[] { 1, 2, 5 }));
                Assert.That(settings.Build().AutosaveMinutes, Is.Zero, "the game starts with autosave Off");

                settings.AutosaveChoices = new int[0];
                Validate(settings);
                Assert.That(settings.AutosaveChoices, Is.EqualTo(new[] { 1 }), "no choice left: one minute");
                Assert.That(settings.DefaultAutosaveMinutes, Is.Zero, "the default still Off");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        private void Validate(SaveSettings settings)
        {
            // Unity calls it when the inspector changes a value.
            typeof(SaveSettings).GetMethod("OnValidate", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(settings, null);
        }
    }
}
