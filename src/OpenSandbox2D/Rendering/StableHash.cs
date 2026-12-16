using System.Text;

namespace OpenSandbox2D.Rendering;

/// <summary>Deterministic 32-bit hash. No <see cref="object.GetHashCode"/> / <see cref="Random"/>.</summary>
public static class StableHash
{
    public static uint Of(string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return MixBytes(bytes);
    }

    public static uint Of(string mapId, int x, int y) =>
        Mix(Of(mapId), (uint)x, (uint)y);

    public static uint Of(string mapId, int x, int y, uint salt) =>
        Mix(Of(mapId, x, y), salt);

    public static uint Mix(uint a, uint b = 0, uint c = 0)
    {
        unchecked
        {
            var h = 0x811C9DC5u;
            h = (h ^ a) * 0x01000193u;
            h = (h ^ b) * 0x01000193u;
            h = (h ^ c) * 0x01000193u;
            h ^= h >> 13;
            h *= 0x5BD1E995u;
            h ^= h >> 15;
            return h;
        }
    }

    private static uint MixBytes(byte[] bytes)
    {
        unchecked
        {
            var h = 0x811C9DC5u;
            foreach (var b in bytes)
                h = (h ^ b) * 0x01000193u;

            // fold length
            h = (h ^ (uint)bytes.Length) * 0x01000193u;
            h ^= h >> 13;
            h *= 0x5BD1E995u;
            h ^= h >> 15;
            return h;
        }
    }

    /// <summary>Tiny LCG for content generation tools (not used by TileVariant.Pick).</summary>
    public struct Lcg
    {
        private uint _state;

        public Lcg(uint seed) => _state = seed == 0 ? 1u : seed;

        public uint NextUInt()
        {
            unchecked
            {
                _state = _state * 1664525u + 1013904223u;
                return _state;
            }
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive)
                return minInclusive;
            var span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }

        public bool Chance(float probability)
        {
            probability = Math.Clamp(probability, 0f, 1f);
            return NextUInt() / (float)uint.MaxValue < probability;
        }
    }
}
