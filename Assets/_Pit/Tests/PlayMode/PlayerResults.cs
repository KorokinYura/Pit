using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using NUnit.Framework.Interfaces;
using Pit.App;
using Pit.Tests.PlayMode;
using UnityEngine;
using UnityEngine.TestRunner;

[assembly: TestRunCallback(typeof(PlayerResults))]

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// Writes the results of a test run to the file after <c>-pitResults</c> and quits, for a player that
    /// <c>tools/run-player-speed.ps1</c> started: no editor waits for its results. Without the flag, as in every run in an
    /// editor, it does nothing.
    /// </summary>
    public sealed class PlayerResults : ITestRunCallback
    {
        public const string FileFlag = "-pitResults";

        public void RunStarted(ITest testsToRun)
        {
        }

        public void RunFinished(ITestResult testResults)
        {
            if (ChooseFile(Environment.GetCommandLineArgs()) is { } file)
            {
                File.WriteAllText(file, Report(testResults));
                Application.Quit();
            }
        }

        public void TestStarted(ITest test)
        {
        }

        public void TestFinished(ITestResult result)
        {
        }

        /// <summary>The argument after the flag; null when there is none or it is blank.</summary>
        public string? ChooseFile(IReadOnlyList<string> commandLine)
        {
            return new CommandLine(commandLine).ValueAfter(FileFlag);
        }

        /// <summary>The results as the editor's runner writes them (NUnit's XML), with an <c>environment</c> that names what drew and ran the player.</summary>
        public string Report(ITestResult result)
        {
            var run = new TNode("test-run");
            run.AddAttribute("total", Text(result.PassCount + result.FailCount + result.SkipCount + result.InconclusiveCount));
            run.AddAttribute("passed", Text(result.PassCount));
            run.AddAttribute("failed", Text(result.FailCount));
            run.AddAttribute("inconclusive", Text(result.InconclusiveCount));
            run.AddAttribute("skipped", Text(result.SkipCount));
            var environment = run.AddElement("environment");
            environment.AddAttribute("graphics-api", SystemInfo.graphicsDeviceType.ToString());
            environment.AddAttribute("threading-mode", SystemInfo.renderingThreadingMode.ToString());
            environment.AddAttribute("scripting-backend", RuntimeInformation.FrameworkDescription);
            environment.AddAttribute("window", $"{Screen.width}x{Screen.height}");
            run.ChildNodes.Add(result.ToXml(true));
            return run.OuterXml;
        }

        private string Text(int count)
        {
            return count.ToString(CultureInfo.InvariantCulture);
        }
    }
}
