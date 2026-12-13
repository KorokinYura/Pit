using Pit.ContentAssets;
using Pit.Presentation.Input;
using Pit.UI.Windowing;

namespace Pit.UI.Village
{
    /// <summary>
    /// Opens the window of a building with a window the player clicked in the hub view (added to presentation's
    /// <see cref="BuildingOpeners"/> by <see cref="UiInstaller"/>). An open one comes to the front, never closes. The
    /// storehouse opens the stash window; the others have no window yet (the shop comes in M4b, the rest in M5): a click on
    /// one opens nothing.
    /// </summary>
    public sealed class BuildingWindows : IBuildingOpener
    {
        private readonly WindowStack _windows;

        public BuildingWindows(WindowStack windows)
        {
            _windows = windows;
        }

        public void Open(BuildingKind building)
        {
            var id = WindowOf(building);
            if (id != WindowId.None)
            {
                _windows.TryOpen(id);
            }
        }

        private WindowId WindowOf(BuildingKind building)
        {
            switch (building)
            {
                case BuildingKind.Storehouse:
                    return WindowId.Stash;
                default:
                    return WindowId.None;
            }
        }
    }
}
