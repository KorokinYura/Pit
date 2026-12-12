using NUnit.Framework;
using Pit.Presentation.Input;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace Pit.Tests.Presentation
{
    public sealed class KeyNamesTests
    {
        // A keyboard whose I key reads as on a Russian layout.
        private const string RussianLayout = "PitRussianKeyboard";
        private const string RussianLayoutJson = @"{ ""name"": ""PitRussianKeyboard"", ""extend"": ""Keyboard"", ""controls"": [ { ""name"": ""i"", ""displayName"": ""Ш"" } ] }";

        [Test]
        public void Of_TwoBindings_JoinedWithComma()
        {
            var action = new InputAction("OpenInventory");
            action.AddBinding("<Keyboard>/i");
            action.AddBinding("<Keyboard>/tab");

            Assert.That(new KeyNames().Of(action), Is.EqualTo("I, Tab"));
            action.Dispose();
        }

        [Test]
        public void Of_NoBinding_Empty()
        {
            var action = new InputAction("Hub");

            Assert.That(new KeyNames().Of(action), Is.Empty);
            action.Dispose();
        }

        /// <summary>The key's own name on the device follows the layout; the binding's path doesn't.</summary>
        [Test]
        public void Of_ReadsPathNotLayout_ITabWhateverKeyboardLayout()
        {
            InputSystem.RegisterLayout(RussianLayoutJson);
            var keyboard = (Keyboard)InputSystem.AddDevice(RussianLayout);
            var action = new InputAction("OpenInventory");
            try
            {
                action.AddBinding("<Keyboard>/i");
                action.AddBinding("<Keyboard>/tab");
                Assert.That(((KeyControl)keyboard["i"]).displayName, Is.EqualTo("Ш"), "precondition: the device names the key by its layout");

                Assert.That(new KeyNames().Of(action), Is.EqualTo("I, Tab"));
            }
            finally
            {
                action.Dispose();
                InputSystem.RemoveDevice(keyboard);
                InputSystem.RemoveLayout(RussianLayout);
            }
        }

        [Test]
        public void Of_CompositeParts_Skipped()
        {
            var action = new InputAction("Move");
            action.AddCompositeBinding("2DVector").With("Up", "<Keyboard>/w").With("Down", "<Keyboard>/s").With("Left", "<Keyboard>/a").With("Right", "<Keyboard>/d");
            action.AddBinding("<Keyboard>/space");

            Assert.That(new KeyNames().Of(action), Is.EqualTo("Space"));
            action.Dispose();
        }
    }
}
