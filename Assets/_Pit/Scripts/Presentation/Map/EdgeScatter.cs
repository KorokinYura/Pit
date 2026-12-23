using System.Diagnostics.CodeAnalysis;
using Pit.ContentAssets;
using Unity.Mathematics;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Which prop of an edge stands on a cell of the strip past a map, and where in the cell: read from a hash of the cell
    /// and the location's key, so a location looks the same on every visit and no two locations alike.
    /// </summary>
    public readonly struct EdgeScatter
    {
        // Few enough places in a cell: a tilemap looks every new tile's transform up among its distinct ones, one by one, so
        // a place of its own for each of the field's 4000 trees took 270 ms.
        private const int ShiftsPerAxis = 7;

        private readonly uint _seed;

        public EdgeScatter(int locationId)
        {
            _seed = math.hash(new int2(locationId, 0));
        }

        /// <summary>
        /// False for a gap (the edge's density) and for an edge without props. <paramref name="offset"/> is how far the prop
        /// stands off the cell's center, in cells along each axis.
        /// </summary>
        public bool TryPick(MapEdgeAsset edge, int2 cell, [NotNullWhen(true)] out MapTile? tile, out float2 offset)
        {
            var random = Random.CreateFromIndex(math.hash(new uint3(math.asuint(cell), _seed)) & int.MaxValue);
            bool isGap = random.NextFloat() >= edge.Density;
            float share = random.NextFloat();
            offset = edge.PropShift * (2f * new float2(random.NextInt2(ShiftsPerAxis)) / (ShiftsPerAxis - 1) - 1f);
            tile = null;
            if (isGap)
            {
                return false;
            }

            var stands = StandsAt(new float2(cell) / edge.StandSize);
            float total = 0f;
            for (int i = 0; i < edge.Props.Count; i++)
            {
                float weight = edge.Props[i].Weight * stands.NoiseOf((uint)i);
                total += weight;
                // One pass: each prop takes the place of the one so far by its share of the weights up to it.
                if (weight > 0f && share * total < weight)
                {
                    tile = edge.Props[i].Tile;
                    share = share * total / weight;
                }
                else if (total > weight)
                {
                    share = (share * total - weight) / (total - weight);
                }
            }

            return tile != null;
        }

        /// <summary>The noise the stands are made of around a place, in steps of their size.</summary>
        private Stands StandsAt(float2 place)
        {
            var low = math.floor(place);
            var step = new int2(low);
            var hashes = new uint4(HashAt(step), HashAt(step + new int2(1, 0)), HashAt(step + new int2(0, 1)), HashAt(step + 1));
            return new Stands(hashes, math.smoothstep(0f, 1f, place - low));
        }

        private uint HashAt(int2 step)
        {
            return math.hash(new int3(step, (int)_seed));
        }

        /// <summary>A smooth noise from 0 to 1 at one place for each prop, blended between the four whole steps around it.</summary>
        private readonly struct Stands
        {
            // Two odd numbers that spread a prop's number and a step's hash over all bits (xxHash's primes).
            private const uint PropSpread = 2654435761;
            private const uint HashSpread = 2246822519;
            // A step's value is the top bits of its product.
            private const int ValueShift = 16;
            private const float MaxValue = uint.MaxValue >> ValueShift;

            private readonly uint4 _hashes;
            private readonly float2 _between;

            public Stands(uint4 hashes, float2 between)
            {
                _hashes = hashes;
                _between = between;
            }

            public float NoiseOf(uint prop)
            {
                uint spread = prop * PropSpread;
                float bottom = math.lerp(Value(_hashes.x, spread), Value(_hashes.y, spread), _between.x);
                float top = math.lerp(Value(_hashes.z, spread), Value(_hashes.w, spread), _between.x);
                return math.lerp(bottom, top, _between.y);
            }

            private float Value(uint hash, uint spread)
            {
                return (((hash ^ spread) * HashSpread) >> ValueShift) / MaxValue;
            }
        }
    }
}
