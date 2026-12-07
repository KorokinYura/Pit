using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Whether the editor was started by one particular <c>tools/</c> script: batchmode with its own save directory
    /// (<c>-pitSaveDir</c>), synchronous Burst and that script's own flag, which no other script passes (so a broad
    /// <c>-Filter</c> given to <c>tools/run-editmode-tests.ps1</c>, which passes the first two, doesn't count). A test that
    /// must never run in an open editor or in the normal suite (one that opens and closes project scenes, which could drop
    /// the user's unsaved edits, and runs for hours) ignores itself otherwise.
    /// </summary>
    public sealed class ScriptedRun
    {
        public bool IsScripted(IReadOnlyList<string> commandLine, bool batchMode, string scriptFlag)
        {
            return batchMode
                && new SaveLocation().ChooseDirectory(commandLine, string.Empty).Length > 0
                && commandLine.Contains(SynchronousBurst.Flag)
                && commandLine.Contains(scriptFlag);
        }

        /// <summary>Ignores the calling test unless the editor runs it from the given <c>tools/</c> script, which passes <paramref name="scriptFlag"/>.</summary>
        public void Require(string script, string scriptFlag)
        {
            if (!IsScripted(Environment.GetCommandLineArgs(), Application.isBatchMode, scriptFlag))
            {
                Assert.Ignore($"Never runs in an open editor: run it with {script}.");
            }
        }
    }
}
