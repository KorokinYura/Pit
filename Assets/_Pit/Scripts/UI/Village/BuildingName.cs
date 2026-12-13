using System;
using Pit.ContentAssets;

namespace Pit.UI.Village
{
    /// <summary>What the interface calls a building with a window.</summary>
    [Serializable]
    public struct BuildingName
    {
        public BuildingKind Building;
        public string Name;
    }
}
