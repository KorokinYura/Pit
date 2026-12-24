using System;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>Whose a stamp in tall grass is, the same from frame to frame: numbers of different sources never meet.</summary>
    internal readonly struct StampKey : IEquatable<StampKey>
    {
        private readonly StampSource _source;
        private readonly int2 _id;

        public StampKey(StampSource source, int id)
        {
            _source = source;
            _id = new int2(id, 0);
        }

        public StampKey(StampSource source, Entity entity)
        {
            _source = source;
            _id = new int2(entity.Index, entity.Version);
        }

        public bool Equals(StampKey other)
        {
            return _source == other._source && _id.Equals(other._id);
        }

        public override bool Equals(object? other)
        {
            return other is StampKey key && Equals(key);
        }

        public override int GetHashCode()
        {
            return (int)math.hash(new int3(_id, (int)_source));
        }
    }
}
