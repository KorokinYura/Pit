using System.Collections.Generic;
using System.Linq;
using Pit.ContentAssets;
using UnityEngine;

namespace Pit.Tests.PlayMode
{
    /// <summary>The meadows' strips that hang on a drawn map when this is made: the map's own as the game draws them, or a test's.</summary>
    public sealed class DrawnMeadows
    {
        /// <param name="others">Those there were before, not among these.</param>
        public DrawnMeadows(LocationMap map, DrawnMeadows? others = null)
        {
            var roots = map.GetComponentsInChildren<Transform>(true).Where(child => child.name == "Meadows").Select(child => child.gameObject);
            Roots = roots.Except(others?.Roots ?? new List<GameObject>()).ToList();
        }

        /// <summary>One for each drawing of meadows on the map.</summary>
        public IReadOnlyList<GameObject> Roots { get; }

        public void Show(bool isShown)
        {
            foreach (var root in Roots)
            {
                root.SetActive(isShown);
            }
        }

        /// <summary>How many of the shown strips a camera sees, by their bounds; none while they are hidden.</summary>
        public int CountStripsSeen(Camera camera)
        {
            var planes = GeometryUtility.CalculateFrustumPlanes(camera);
            // Below a root that is switched off itself, GetComponentsInChildren still finds the strips.
            return Roots.Where(root => root.activeInHierarchy).Sum(root => root.GetComponentsInChildren<MeshRenderer>().Count(strip => GeometryUtility.TestPlanesAABB(planes, strip.bounds)));
        }
    }
}
