using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pit.Tests.UI
{
    /// <summary>The window keys, in the input asset and in the class generated from it alike.</summary>
    public sealed class ControlsBindingTests
    {
        private const string AssetPath = "Assets/_Pit/Scripts/Presentation/Input/PitControls.inputactions";

        private readonly List<InputActionAsset> _assets = new List<InputActionAsset>();

        [SetUp]
        public void SetUp()
        {
            try
            {
                _assets.Add(InputActionAsset.FromJson(File.ReadAllText(AssetPath)));
                // Not disposed: the generated Dispose destroys its asset as in play mode.
                _assets.Add(new PitControls().asset);
            }
            catch
            {
                // NUnit skips the tear-down of a set-up that throws.
                TearDown();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var asset in _assets)
            {
                Object.DestroyImmediate(asset);
            }

            _assets.Clear();
        }

        [Test]
        public void OpenInventory_BoundToIAndTab_OpenSkillsToK_OpenStatsToT()
        {
            foreach (var asset in _assets)
            {
                Assert.That(PathsOf(asset, "Ui/OpenInventory"), Is.EquivalentTo(new[] { "<Keyboard>/i", "<Keyboard>/tab" }));
                Assert.That(PathsOf(asset, "Ui/OpenSkills"), Is.EquivalentTo(new[] { "<Keyboard>/k" }));
                Assert.That(PathsOf(asset, "Ui/OpenStats"), Is.EquivalentTo(new[] { "<Keyboard>/t" }));
            }
        }

        [Test]
        public void TabAndT_BoundToNoOtherAction()
        {
            foreach (var asset in _assets)
            {
                Assert.That(ActionsOn(asset, "<Keyboard>/tab"), Is.EqualTo(new[] { "OpenInventory" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/t"), Is.EqualTo(new[] { "OpenStats" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/c"), Is.Empty, "the stats' old key is free");
            }
        }

        /// <summary>Decision 32: J opens or closes the quests window, as G the groups window.</summary>
        [Test]
        public void OpenQuests_BoundToJ_NoOtherAction()
        {
            foreach (var asset in _assets)
            {
                var action = asset.FindAction("Ui/OpenQuests", throwIfNotFound: true);
                Assert.That(action.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "Ui/OpenQuests"), Is.EquivalentTo(new[] { "<Keyboard>/j" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/j"), Is.EqualTo(new[] { "OpenQuests" }));
            }
        }

        [Test]
        public void OpenWiki_BoundToB_NoOtherAction()
        {
            foreach (var asset in _assets)
            {
                var action = asset.FindAction("Ui/OpenWiki", throwIfNotFound: true);
                Assert.That(action.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "Ui/OpenWiki"), Is.EquivalentTo(new[] { "<Keyboard>/b" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/b"), Is.EqualTo(new[] { "OpenWiki" }));
            }
        }

        /// <summary>Decision 71: ` opens or closes the Debug window, which only the dev tools have.</summary>
        [Test]
        public void OpenDebug_BoundToBackquote_NoOtherAction()
        {
            foreach (var asset in _assets)
            {
                var action = asset.FindAction("Ui/OpenDebug", throwIfNotFound: true);
                Assert.That(action.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "Ui/OpenDebug"), Is.EquivalentTo(new[] { "<Keyboard>/backquote" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/backquote"), Is.EqualTo(new[] { "OpenDebug" }));
            }
        }

        [Test]
        public void Stop_BoundToS_NoOtherAction()
        {
            foreach (var asset in _assets)
            {
                var action = asset.FindAction("World/Stop", throwIfNotFound: true);
                Assert.That(action.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "World/Stop"), Is.EqualTo(new[] { "<Keyboard>/s" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/s"), Is.EqualTo(new[] { "Stop" }));
            }
        }

        /// <summary>Shift is a held button on both keys, which a click asks about (decision 11).</summary>
        [Test]
        public void Shift_BoundToBothShiftKeys_AHeldButton()
        {
            foreach (var asset in _assets)
            {
                var shift = asset.FindAction("Ui/Shift", throwIfNotFound: true);
                Assert.That(shift.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "Ui/Shift"), Is.EquivalentTo(new[] { "<Keyboard>/leftShift", "<Keyboard>/rightShift" }));
            }
        }

        /// <summary>The field's details: left Alt alone, never right Alt, which is AltGr on many keyboards.</summary>
        [Test]
        public void Details_BoundToLeftAlt_NoOtherAction()
        {
            foreach (var asset in _assets)
            {
                var details = asset.FindAction("World/Details", throwIfNotFound: true);
                Assert.That(details.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "World/Details"), Is.EqualTo(new[] { "<Keyboard>/leftAlt" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/leftAlt"), Is.EqualTo(new[] { "Details" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/rightAlt"), Is.Empty);
                Assert.That(ActionsOn(asset, "<Keyboard>/alt"), Is.Empty);
            }
        }

        /// <summary>
        /// The right button gives the orders, the left one selects and strikes; Press only tells the UI that a button went down.
        /// </summary>
        [TestCase("Order", "<Mouse>/rightButton")]
        [TestCase("Click", "<Mouse>/leftButton")]
        public void WorldButton_BoundToOneMouseButton(string name, string path)
        {
            foreach (var asset in _assets)
            {
                var action = asset.FindAction($"World/{name}", throwIfNotFound: true);
                Assert.That(action.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, $"World/{name}"), Is.EqualTo(new[] { path }));
                Assert.That(ActionsOn(asset, path), Is.EquivalentTo(new[] { name, "Press" }));
            }
        }

        /// <summary>Decision 68: Enter and the keypad's Enter answer the save message's OK, a button of the UI's map.</summary>
        [Test]
        public void Submit_IsEnterAndNumpadEnter()
        {
            foreach (var asset in _assets)
            {
                var submit = asset.FindAction("Ui/Submit", throwIfNotFound: true);
                Assert.That(submit.type, Is.EqualTo(InputActionType.Button));
                Assert.That(PathsOf(asset, "Ui/Submit"), Is.EquivalentTo(new[] { "<Keyboard>/enter", "<Keyboard>/numpadEnter" }));
                // Both Enters also follow the selected character: a game key, which waits while the message is open.
                Assert.That(ActionsOn(asset, "<Keyboard>/enter"), Is.EquivalentTo(new[] { "Follow", "Submit" }));
                Assert.That(ActionsOn(asset, "<Keyboard>/numpadEnter"), Is.EquivalentTo(new[] { "Follow", "Submit" }));
            }
        }

        private string[] PathsOf(InputActionAsset asset, string action)
        {
            return asset.FindAction(action, throwIfNotFound: true).bindings.Select(binding => binding.path).ToArray();
        }

        private string[] ActionsOn(InputActionAsset asset, string path)
        {
            return asset.actionMaps.SelectMany(map => map.bindings).Where(binding => binding.path == path).Select(binding => binding.action).ToArray();
        }
    }
}
