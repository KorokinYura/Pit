#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Unity.Entities;

namespace Pit.Sim.Quests
{
    /// <summary>A test tool (the Debug window, Quick start): the training done, every location open, the hub too. Only in the editor and development builds.</summary>
    public struct CompleteTrainingRequest : IComponentData
    {
    }
}
#endif
