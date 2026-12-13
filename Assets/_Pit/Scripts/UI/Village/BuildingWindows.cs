using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Input;
using Pit.UI.Windowing;
using UnityEngine;

namespace Pit.UI.Village
{
    /// <summary>
    /// Opens the window of a building with a window the player clicked in the hub view (added to presentation's
    /// <see cref="BuildingOpeners"/> by <see cref="UiInstaller"/>). An open one comes to the front, never closes. The
    /// storehouse opens the stash window, the shop the shop window (none while the hub names no shop: one warning); the
    /// others have no window yet (M5): a click on one opens nothing.
    /// </summary>
    public sealed class BuildingWindows : IBuildingOpener
    {
        private readonly WindowStack _windows;
        private readonly ContentAssetIndex _assets;
        private bool _hasWarned;

        public BuildingWindows(WindowStack windows, ContentAssetIndex assets)
        {
            _windows = windows;
            _assets = assets;
        }

        public void Open(BuildingKind building)
        {
            var id = WindowOf(building);
            if (id == WindowId.Shop && _assets.HubShop == null)
            {
                WarnNoShop();
                return;
            }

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
                case BuildingKind.Shop:
                    return WindowId.Shop;
                default:
                    return WindowId.None;
            }
        }

        private void WarnNoShop()
        {
            if (!_hasWarned)
            {
                _hasWarned = true;
                Debug.LogWarning("The hub's location asset names no shop (LocationAsset.Shop): the shop building opens nothing.");
            }
        }
    }
}
