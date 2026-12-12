using System.Collections.Generic;
using Pit.UI.Common;

namespace Pit.Tests.Support
{
    /// <summary>A drop target that takes one kind of payload and writes down what it took.</summary>
    public sealed class TestDropTarget : IDropTarget
    {
        private readonly DragKind _kind;

        public TestDropTarget(DragKind kind)
        {
            _kind = kind;
        }

        public bool IsLit { get; private set; }

        /// <summary>How many drops it heard of, taken or not.</summary>
        public int Drops { get; private set; }

        public List<DragPayload> Taken { get; } = new List<DragPayload>();

        public bool Accepts(in DragPayload payload)
        {
            return payload.Kind == _kind;
        }

        public void Light(bool isLit)
        {
            IsLit = isLit;
        }

        public void Drop(in DragPayload payload)
        {
            Drops++;
            if (Accepts(payload))
            {
                Taken.Add(payload);
            }
        }
    }
}
