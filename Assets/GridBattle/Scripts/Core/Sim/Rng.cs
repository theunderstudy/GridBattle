using System.Collections.Generic;

namespace GridBattle
{
    /// <summary>Small, fast, seedable PRNG (mulberry32). Deterministic across platforms; matches the web build.</summary>
    public sealed class Rng
    {
        private uint _state;

        public Rng(uint seed) { _state = seed; }

        /// <summary>Double in [0, 1).</summary>
        public double Next()
        {
            unchecked
            {
                _state += 0x6d2b79f5u;
                uint t = _state;
                t = (t ^ (t >> 15)) * (t | 1u);
                t ^= t + (t ^ (t >> 7)) * (t | 61u);
                return (t ^ (t >> 14)) / 4294967296.0;
            }
        }

        /// <summary>Integer in [0, maxExclusive).</summary>
        public int Int(int maxExclusive) => (int)System.Math.Floor(Next() * maxExclusive);

        /// <summary>True with probability pct/100.</summary>
        public bool Chance(double pct) => Next() * 100 < pct;

        /// <summary>Random element, or default when the list is empty.</summary>
        public T Pick<T>(IReadOnlyList<T> list) => list.Count == 0 ? default : list[Int(list.Count)];
    }
}
