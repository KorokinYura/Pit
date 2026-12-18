using NUnit.Framework;
using Pit.DevTools;
using Pit.Sim.Progression;
using Pit.Tests.Support;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.DevTools
{
    /// <summary>The experience cap of the dev tools config against the simulation's own (decision 77); the speeds are in <see cref="GameSpeedTests"/>.</summary>
    public sealed class DevToolsConfigTests
    {
        /// <summary>So what the experience field says it can give is never refused.</summary>
        [Test]
        public void ShippedMaxGiveXp_PassesItsCheck()
        {
            var config = AssetDatabase.LoadAssetAtPath<DevToolsConfig>(DebugStage.ConfigPath);

            Assert.That(config.CheckMaxGiveXp(), Is.Empty);
        }

        [Test]
        public void CheckMaxGiveXp_SaysWhatIsWrong_NamingTheAsset()
        {
            var config = ScriptableObject.CreateInstance<DevToolsConfig>();
            try
            {
                config.name = "TestTools";
                foreach (int cap in new[] { 0, -1, (int)GiveXpRules.MaxAmount + 1 })
                {
                    config.MaxGiveXp = cap;
                    Assert.That(config.CheckMaxGiveXp(), Does.Contain("TestTools").And.Contain("MaxGiveXp"), cap.ToString());
                }

                foreach (int cap in new[] { 1, (int)GiveXpRules.MaxAmount })
                {
                    config.MaxGiveXp = cap;
                    Assert.That(config.CheckMaxGiveXp(), Is.Empty, cap.ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
