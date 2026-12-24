using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace Pit.Tests.Core
{
    /// <summary>
    /// Every feature of Pit.Sim builds on Core, so Core names none of them (guidelines, structure): what has to know the
    /// features lives in Setup.
    /// </summary>
    public sealed class CoreImportsTests
    {
        private const string Core = "Core";

        // Comments, verbatim strings, strings and characters; what an interpolated string computes goes with it.
        private readonly Regex _commentOrText = new Regex(@"//[^\n]*|/\*.*?\*/|(?:\$@|@\$?)""(?:[^""]|"""")*""|""(?:\\.|[^""\\\n])*""|'(?:\\.|[^'\\\n])+'", RegexOptions.Singleline);

        [Test]
        public void CoreFolder_ImportsNoFeature()
        {
            string simFolder = Path.Combine(Application.dataPath, "_Pit/Scripts/Sim");
            string[] features = Directory.GetDirectories(simFolder).Select(folder => Path.GetFileName(folder)).Where(folder => folder != Core).ToArray();
            string[] files = Directory.GetFiles(Path.Combine(simFolder, Core), "*.cs", SearchOption.AllDirectories);
            Assert.That(features, Is.Not.Empty, "the features' folders");
            Assert.That(files, Is.Not.Empty, "the files of Core");

            var imports = files.SelectMany(file => FindImports(File.ReadAllText(file), features).Select(import => $"{Path.GetFileName(file)}:{import}")).ToList();

            Assert.That(imports, Is.Empty, $"Core names other folders of Pit.Sim:\n{string.Join("\n", imports)}\n");
        }

        [TestCase("using Pit.Sim.Items;", "1: Pit.Sim.Items")]
        [TestCase("using Slot = Pit.Sim.Items.InventorySlot;", "1: Pit.Sim.Items")]
        [TestCase("private global::Pit.Sim.Items.InventorySlot _slot;", "1: Pit.Sim.Items")]
        [TestCase("private Sim.Items.InventorySlot _slot;", "1: Sim.Items")]
        [TestCase("[UpdateAfter(typeof(Items.ItemCommandSystem))]", "1: Items.ItemCommandSystem")]
        [TestCase("/* one\n two */\nusing Pit.Sim.Physics; // three", "3: Pit.Sim.Physics")]
        [TestCase("var path = @\"C:\\\"; Items.InventorySlot slot;", "1: Items.InventorySlot")]
        public void FindImports_NamesOfAFeature_AreFound(string source, string expected)
        {
            Assert.That(FindImports(source, new[] { "Items", "Physics" }), Is.EqualTo(new[] { expected }));
        }

        [TestCase("using Pit.Sim.Core;")]
        [TestCase("using Pit.Sim.ItemsOfOthers;")]
        [TestCase("using Unity.Physics.Systems;")]
        [TestCase("int count = stash.Items.Length;")]
        [TestCase("int Items;")]
        [TestCase("// Pit.Sim.Items")]
        [TestCase("/// <see cref=\"Items.InventorySlot\"/>")]
        [TestCase("/* Items.InventorySlot\n Pit.Sim.Items */")]
        [TestCase("string text = \"say \\\" Pit.Sim.Items\";")]
        [TestCase("string text = @\"a \"\" Items.InventorySlot\";")]
        public void FindImports_OtherNamesCommentsAndStrings_AreNot(string source)
        {
            Assert.That(FindImports(source, new[] { "Items", "Physics" }), Is.Empty);
        }

        /// <summary>
        /// The names in the code of one of these folders' namespaces, each as "line: name": whole (Pit.Sim.Items) or from a
        /// parent namespace (Sim.Items, Items.InventorySlot).
        /// </summary>
        private IEnumerable<string> FindImports(string source, string[] folders)
        {
            string code = _commentOrText.Replace(source, match => Regex.Replace(match.Value, @"[^\n]", " "));
            string folder = $"(?:{string.Join("|", folders.Select(Regex.Escape))})";
            foreach (Match name in Regex.Matches(code, $@"(?<![\w.])(?:(?:Pit\.)?Sim\.{folder}\b|{folder}\.\w+)"))
            {
                int line = code.Take(name.Index).Count(character => character == '\n') + 1;
                yield return $"{line}: {name.Value}";
            }
        }
    }
}
