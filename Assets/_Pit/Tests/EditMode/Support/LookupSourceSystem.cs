using Unity.Entities;

namespace Pit.Tests.Support
{
    /// <summary>
    /// Never updates; tests use its SystemState to create component lookups, which EntityManager does not offer.
    /// </summary>
    [DisableAutoCreation]
    public partial struct LookupSourceSystem : ISystem
    {
        public void OnCreate(ref SystemState state)
        {
            state.Enabled = false;
        }
    }
}
