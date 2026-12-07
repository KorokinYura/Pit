using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using NUnit.Framework;
using Pit.Authoring;
using Pit.Tests.Balance;
using Pit.Tests.Support;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Pit.Tests.Reports
{
    /// <summary>
    /// The headless balance report: every scenario of the shipped BalanceScenarioSet × every seed, on the shipped content
    /// (the catalog in the Simulation subscene) with the shipped SimConfigAuthoring, written to
    /// BalanceReports/balance-&lt;date&gt;.md. Slow, so it never runs in the normal suite. A test filter is a regex
    /// matched anywhere in the full name, and a match selects an explicit test too: any filter that matches part of
    /// "Pit.Tests.Reports.BalanceReport.Write_ShippedScenarios" ("Balance", "Report", "Pit.Tests", ...) selects this
    /// report. Without tools/run-balance-report.ps1's own flag it then ignores itself at once, so such a filter given to
    /// tools/run-editmode-tests.ps1 only shows it as skipped. It lives outside the Pit.Tests.Balance namespace, so
    /// "-testFilter Pit.Tests.Balance" runs only the balance run's own tests.
    /// </summary>
    [Category("Balance")]
    [Explicit("Run with tools/run-balance-report.ps1")]
    public sealed class BalanceReport
    {
        /// <summary>Passed only by tools/run-balance-report.ps1 (<see cref="ScriptedRun"/>).</summary>
        private const string ScriptFlag = "-pitBalanceReport";
        private const string ScenariosPath = "Assets/_Pit/Balance/BalanceScenarios.asset";
        private const string SimulationScenePath = "Assets/_Pit/Scenes/SubScenes/Simulation.unity";
        private const string ReportDirectory = "BalanceReports";
        private const int SecondsPerFrame = 60;
        /// <summary>A UnityTest stops after 3 minutes by default; the whole report takes longer.</summary>
        private const int TimeoutMs = 4 * 60 * 60 * 1000;

        /// <summary>
        /// Ignores itself unless tools/run-balance-report.ps1 started the editor (<see cref="ScriptedRun"/>), and closes the
        /// subscene only if it opened it. Plays a game minute per editor frame: the engine frees its per-frame temporary
        /// memory (Allocator.Temp, which every system update uses) only between frames, so game hours in one frame would
        /// grow the editor by gigabytes.
        /// </summary>
        [UnityTest]
        [Timeout(TimeoutMs)]
        public IEnumerator Write_ShippedScenarios()
        {
            // It opens and closes the Simulation subscene: in an open editor that could drop the user's unsaved edits.
            new ScriptedRun().Require("tools/run-balance-report.ps1", ScriptFlag);
            var scenarios = AssetDatabase.LoadAssetAtPath<BalanceScenarioSet>(ScenariosPath);
            Assert.That(scenarios, Is.Not.Null, ScenariosPath);
            Assert.That(scenarios.Seeds, Is.Not.Empty, $"{ScenariosPath} has no seeds.");
            bool wasLoaded = SceneManager.GetSceneByPath(SimulationScenePath).isLoaded;
            var scene = wasLoaded ? SceneManager.GetSceneByPath(SimulationScenePath) : EditorSceneManager.OpenScene(SimulationScenePath, OpenSceneMode.Additive);
            BalanceSession session = null;
            // One cleanup for every way out, including the test runner disposing this enumerator mid-run.
            try
            {
                var settings = FindInScene<SimConfigAuthoring>(scene);
                var run = new BalanceRun(new ContentAssetConverter(new MapReader()).Convert(FindInScene<ContentCatalogAuthoring>(scene).Catalog!.Assets), settings);
                int ticksPerFrame = SecondsPerFrame * settings.CreateSimConfig().TicksPerSecond;
                var rows = new List<(BalanceSetup setup, BalanceMetrics mean)>();
                foreach (var scenario in scenarios.Scenarios)
                {
                    var setup = scenario.ToSetup();
                    var runs = new List<BalanceMetrics>();
                    foreach (int seed in scenarios.Seeds)
                    {
                        session = run.Start(setup, seed, scenarios.Hours, scenarios.UnloadEveryMinutes);
                        while (!session.IsDone)
                        {
                            session.Advance(ticksPerFrame);
                            yield return null;
                        }

                        runs.Add(session.Finish());
                        session.Dispose();
                        session = null;
                        Debug.Log($"Balance: '{setup.Name}' seed {seed} played.");
                    }

                    rows.Add((setup, Mean(runs)));
                }

                string report = new BalanceReportWriter().Write(rows, scenarios.Hours, scenarios.Seeds);
                Directory.CreateDirectory(ReportDirectory);
                string path = Path.GetFullPath(Path.Combine(ReportDirectory, $"balance-{DateTime.Now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture)}.md"));
                File.WriteAllText(path, report);
                Debug.Log($"Balance report written to {path}\n{report}");
            }
            finally
            {
                session?.Dispose();
                if (!wasLoaded)
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        private BalanceMetrics Mean(IReadOnlyList<BalanceMetrics> runs)
        {
            double gold = 0, xp = 0, kills = 0, loot = 0, deaths = 0, level = 0, tickMs = 0;
            foreach (var metrics in runs)
            {
                gold += metrics.GoldPerHour;
                xp += metrics.XpPerHour;
                kills += metrics.KillsPerHour;
                loot += metrics.LootValuePerHour;
                deaths += metrics.DeathsPerHour;
                level += metrics.EndLevel;
                tickMs += metrics.TickMs;
            }

            int count = runs.Count;
            return new BalanceMetrics(gold / count, xp / count, kills / count, loot / count, deaths / count, level / count, tickMs / count);
        }

        private T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (var root in scene.GetRootGameObjects())
            {
                var component = root.GetComponentInChildren<T>(true);
                if (component != null)
                {
                    return component;
                }
            }

            throw new InvalidOperationException($"{typeof(T).Name} is missing from {scene.path}.");
        }
    }
}
