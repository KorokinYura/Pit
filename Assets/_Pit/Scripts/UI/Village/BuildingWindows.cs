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
    /// storehouse opens the stash window, the shop the shop window (none while the hub names no shop: one warning), the
    /// quest board the quests window, the forge the forge window (decision 40), the tavern the tavern window (decision 45).
    /// A window with tabs shows the tab it opens on (<see cref="IOpensOnTab"/>), also when it was open on another: the quests
    /// window Available (decision 32), the tavern Hire.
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

            if (id == WindowId.None || !_windows.CanOpen(id))
            {
                return;
            }

            if (_windows.Open(id) is IOpensOnTab window)
            {
                window.ShowOpeningTab();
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
                case BuildingKind.QuestBoard:
                    return WindowId.Quests;
                case BuildingKind.Forge:
                    return WindowId.Forge;
                case BuildingKind.Tavern:
                    return WindowId.Tavern;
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
