using System.Collections.Generic;
using Pit.ContentAssets;
using Pit.Presentation.Input;

namespace Pit.Tests.Support
{
    /// <summary>Records the buildings it was asked to open, in order.</summary>
    public sealed class TestBuildingOpener : IBuildingOpener
    {
        public List<BuildingKind> Opened { get; } = new List<BuildingKind>();

        public void Open(BuildingKind building)
        {
            Opened.Add(building);
        }
    }
}
