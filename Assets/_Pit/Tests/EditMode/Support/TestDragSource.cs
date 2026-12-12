using System.Collections.Generic;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.Tests.Support
{
    /// <summary>A drag's source that writes down how its drags ended.</summary>
    public sealed class TestDragSource : IDragSource
    {
        public bool IsStillValid { get; set; } = true;

        /// <summary>The source's own area.</summary>
        public GameObject? Area { get; set; }

        public List<DragEnd> Ends { get; } = new List<DragEnd>();

        public bool IsOver(GameObject hovered)
        {
            return hovered == Area;
        }

        public void Ended(in DragPayload payload, DragEnd end)
        {
            Ends.Add(end);
        }
    }
}
