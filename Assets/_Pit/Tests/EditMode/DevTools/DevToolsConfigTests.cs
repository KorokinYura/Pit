using System;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.DevTools;
using Pit.Sim.Progression;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.DevTools
{
    /// <summary>
    /// The caps of the dev tools config, the experience's against the simulation's own (decision 77), and Quick start's class; the
    /// speeds are in <see cref="GameSpeedTests"/>.
    /// </summary>
    public sealed class DevToolsConfigTests
    {
        private const int MostXp = (int)GiveXpRules.MaxAmount;

        private DevToolsConfig _config = null!;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<DevToolsConfig>();
            _config.name = "TestTools";
            _config.RejectionCount = 1;
            _config.MaxGiveCount = 1;
            _config.MaxGiveGold = 1;
            _config.MaxGiveXp = 1;
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_config);
        }

        /// <summary>So what a field says it can give is never refused.</summary>
        [Test]
        public void ShippedCaps_PassTheirCheck()
        {
            var config = AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);

            Assert.That(config.CheckCaps(), Is.Empty);
        }

        [TestCase(nameof(DevToolsConfig.RejectionCount), 0)]
        [TestCase(nameof(DevToolsConfig.RejectionCount), -1)]
        [TestCase(nameof(DevToolsConfig.MaxGiveCount), 0)]
        [TestCase(nameof(DevToolsConfig.MaxGiveCount), -1)]
        [TestCase(nameof(DevToolsConfig.MaxGiveGold), 0)]
        [TestCase(nameof(DevToolsConfig.MaxGiveGold), -1)]
        [TestCase(nameof(DevToolsConfig.MaxGiveXp), 0)]
        [TestCase(nameof(DevToolsConfig.MaxGiveXp), -1)]
        [TestCase(nameof(DevToolsConfig.MaxGiveXp), MostXp + 1)]
        public void CheckCaps_OutOfRange_NamesTheAssetAndTheField(string field, int cap)
        {
            Set(field, cap);

            Assert.That(_config.CheckCaps(), Does.Contain("TestTools").And.Contain(field).And.Contain(cap.ToString()));
        }

        [TestCase(nameof(DevToolsConfig.RejectionCount), 1)]
        [TestCase(nameof(DevToolsConfig.MaxGiveCount), int.MaxValue)]
        [TestCase(nameof(DevToolsConfig.MaxGiveGold), int.MaxValue)]
        [TestCase(nameof(DevToolsConfig.MaxGiveXp), MostXp)]
        public void CheckCaps_InRange_SaysNothing(string field, int cap)
        {
            Set(field, cap);

            Assert.That(_config.CheckCaps(), Is.Empty);
        }

        [Test]
        public void ShippedQuickStartClass_IsTheWarrior_PassesItsCheck()
        {
            var config = AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);

            Assert.That(config.QuickStartClass.name, Is.EqualTo("warrior"));
            Assert.That(config.CheckQuickStartClass(), Is.Empty);
        }

        /// <summary>A new game's first character is of a starter class, so Quick start's must be one.</summary>
        [Test]
        public void CheckQuickStartClass_NoneOrNoStarter_NamesTheAssetAndTheField()
        {
            Assert.That(_config.CheckQuickStartClass(), Does.Contain("TestTools").And.Contain(nameof(DevToolsConfig.QuickStartClass)));

            var characterClass = ScriptableObject.CreateInstance<ClassAsset>();
            try
            {
                characterClass.name = "helper";
                _config.QuickStartClass = characterClass;
                Assert.That(_config.CheckQuickStartClass(), Does.Contain("TestTools").And.Contain("helper"));

                characterClass.IsStarter = true;
                Assert.That(_config.CheckQuickStartClass(), Is.Empty);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(characterClass);
            }
        }

        private void Set(string field, int cap)
        {
            switch (field)
            {
                case nameof(DevToolsConfig.RejectionCount):
                    _config.RejectionCount = cap;
                    break;
                case nameof(DevToolsConfig.MaxGiveCount):
                    _config.MaxGiveCount = cap;
                    break;
                case nameof(DevToolsConfig.MaxGiveGold):
                    _config.MaxGiveGold = cap;
                    break;
                case nameof(DevToolsConfig.MaxGiveXp):
                    _config.MaxGiveXp = cap;
                    break;
                default:
                    throw new ArgumentException(field, nameof(field));
            }
        }
    }
}
