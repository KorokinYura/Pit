using System.Collections.Generic;

namespace Pit.Presentation.Input
{
    /// <summary>
    /// Everything that can take the pointer from the world: the EventSystem and any UI added later. A UI built in a child
    /// scope adds its own check here, since it can't replace what the root scope has already injected.
    /// </summary>
    public sealed class PointerBlockers : IPointerOverUi
    {
        private readonly EventSystemPointer _eventSystem;
        private readonly List<IPointerOverUi> _blockers = new List<IPointerOverUi>();

        public PointerBlockers(EventSystemPointer eventSystem)
        {
            _eventSystem = eventSystem;
        }

        public void Add(IPointerOverUi blocker)
        {
            _blockers.Add(blocker);
        }

        public bool IsPointerOverUi()
        {
            if (_eventSystem.IsPointerOverUi())
            {
                return true;
            }

            foreach (var blocker in _blockers)
            {
                if (blocker.IsPointerOverUi())
                {
                    return true;
                }
            }

            return false;
        }
    }
}
