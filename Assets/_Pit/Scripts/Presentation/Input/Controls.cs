using System;
using VContainer.Unity;

namespace Pit.Presentation.Input
{
    /// <summary>The one owner of the game's input actions: the world's and the UI's input read them here.</summary>
    public sealed class Controls : IStartable, IDisposable
    {
        /// <summary>The enabled actions; null before the start and after the end.</summary>
        public PitControls? Actions { get; private set; }

        public void Start()
        {
            // Created here, not in the constructor: building the container doesn't start the input.
            Actions = new PitControls();
            Actions.World.Enable();
            Actions.Ui.Enable();
        }

        public void Dispose()
        {
            if (Actions == null)
            {
                return;
            }

            // The generated finalizer asserts that every map is disabled.
            Actions.World.Disable();
            Actions.Ui.Disable();
            Actions.Dispose();
            Actions = null;
        }
    }
}
