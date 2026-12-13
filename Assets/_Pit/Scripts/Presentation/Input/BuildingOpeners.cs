using System.Collections.Generic;
using Pit.ContentAssets;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Everything that opens a building's window: none in presentation itself. The UI, installed after presentation into
    /// the same container, adds its own opener here from a build callback (<c>RegisterBuildCallback</c>, UiInstaller), the
    /// <see cref="PointerBlockers"/> pattern: containers are also built without a UI (the DevTools scene, presentation
    /// tests) and must still resolve <see cref="PlayerOrders"/>; with no opener added a click on a building does nothing.
    /// </summary>
    public sealed class BuildingOpeners
    {
        private readonly List<IBuildingOpener> _openers = new List<IBuildingOpener>();

        public void Add(IBuildingOpener opener)
        {
            _openers.Add(opener);
        }

        public void Open(BuildingKind building)
        {
            foreach (var opener in _openers)
            {
                opener.Open(building);
            }
        }
    }
}
