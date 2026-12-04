using System.Globalization;

namespace GridBattle
{
    public static class Seeds
    {
        /// <summary>Derive a stable 32-bit seed from a run seed plus labels (FNV-1a). Matches the web build.</summary>
        public static uint Derive(uint baseSeed, params object[] parts)
        {
            unchecked
            {
                uint h = 2166136261u ^ baseSeed;
                foreach (var part in parts)
                {
                    string s = "|" + (part is System.IFormattable f ? f.ToString(null, CultureInfo.InvariantCulture) : part.ToString());
                    foreach (char c in s)
                    {
                        h ^= c;
                        h *= 16777619u;
                    }
                }
                return h;
            }
        }

        private static readonly System.Random Source = new System.Random();

        public static uint Random()
        {
            lock (Source) return (uint)Source.Next(1 << 16) << 16 | (uint)Source.Next(1 << 16);
        }
    }
}
