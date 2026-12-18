#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// A test tool (a click on an item in the Debug window): puts Count of the item into the character's
    /// inventory, anywhere, a dead character's too. Only in the editor and development builds.
    /// </summary>
    public struct GiveItemRequest : IComponentData
    {
        public Entity Character;
        public ContentId ItemId;
        public int Count;
    }
}
#endif
