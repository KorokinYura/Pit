using Unity.Entities;

namespace Pit.Sim.Content
{
    /// <summary>Singleton holding all runtime content.</summary>
    public struct ContentDatabase : IComponentData
    {
        public BlobAssetReference<ContentBlob> Blob;
    }
}
