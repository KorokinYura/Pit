using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.App;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Whether the editor was started by a <c>tools/</c> test script: batchmode with its own save directory
    /// (<c>-pitSaveDir</c>) and synchronous Burst. A test that must never run in an open editor (one that opens and closes
    /// project scenes, which could drop the user's unsaved edits) ignores itself otherwise.
    /// </summary>
    public sealed class ScriptedRun
    {
        public bool IsScripted(IReadOnlyList<string> commandLine, bool batchMode)
        {
            return batchMode
                && new SaveLocation().ChooseDirectory(commandLine, string.Empty).Length > 0
                && commandLine.Contains(SynchronousBurst.Flag);
        }

        /// <summary>Ignores the calling test unless the editor runs it from a <c>tools/</c> script.</summary>
        public void Require(string script)
        {
            if (!IsScripted(Environment.GetCommandLineArgs(), Application.isBatchMode))
            {
                Assert.Ignore($"Never runs in an open editor: run it with {script}.");
            }
        }
    }
}
