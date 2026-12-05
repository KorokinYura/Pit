using UnityEngine.EventSystems;

namespace Pit.Presentation.Input
{
    /// <summary>The pointer is over a UI object the scene's EventSystem knows (uGUI and UI Toolkit panels); never without an EventSystem.</summary>
    public sealed class EventSystemPointer : IPointerOverUi
    {
        public bool IsPointerOverUi()
        {
            var eventSystem = EventSystem.current;
            return eventSystem != null && eventSystem.IsPointerOverGameObject();
        }
    }
}
