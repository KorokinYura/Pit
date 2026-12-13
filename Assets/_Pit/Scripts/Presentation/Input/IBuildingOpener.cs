using Pit.ContentAssets;

namespace Pit.Presentation.Input
{
    /// <summary>Opens the window of a building with a window that the player clicked in the hub view (the UI's).</summary>
    public interface IBuildingOpener
    {
        void Open(BuildingKind building);
    }
}
