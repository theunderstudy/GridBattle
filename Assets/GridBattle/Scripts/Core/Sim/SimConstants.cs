namespace GridBattle
{
    public static class SimConstants
    {
        /// <summary>Simulation tick length. All timings are integer milliseconds.</summary>
        public const int TickMs = 100;
        /// <summary>Burn deals its stack count every interval, then loses one stack. Hits shield first.</summary>
        public const int BurnIntervalMs = 500;
        /// <summary>Poison deals its stack count every interval. Ignores shield, never decays.</summary>
        public const int PoisonIntervalMs = 1000;
        /// <summary>Bleed ticks like poison (stack count every interval, ignores shield), but only every 3 seconds.</summary>
        public const int BleedIntervalMs = 3000;
        /// <summary>With Elemental 2 / 4, each heal removes this fraction of your Bleed / Poison (rounded up).</summary>
        public const double HealDotReduction = 0.15;
        /// <summary>Burn damage counts this many times over against shield.</summary>
        public const int BurnShieldMultiplier = 2;
        /// <summary>An item takes at most one charge every this many ms; extra charges wait in a queue.</summary>
        public const int ChargeIntervalMs = 200;
        /// <summary>Sudden death begins here; both sides take escalating damage every second (shield absorbs it first).</summary>
        public const int SuddenDeathMs = 30000;
        public const int SuddenDeathIntervalMs = 1000;
        /// <summary>Damage on the n-th sudden-death tick (1-based) = n * step.</summary>
        public const int SuddenDeathStep = 2;
        /// <summary>Hard cap; if both still stand, it's a draw.</summary>
        public const int MaxBattleMs = 120000;
        /// <summary>Base charge per tick in "speed points"; 100 = 1x.</summary>
        public const int BaseSpeed = 100;
    }

    public static class JsMath
    {
        /// <summary>JavaScript Math.round: halves round toward +infinity (C# Math.Round uses banker's rounding).</summary>
        public static int Round(double v) => (int)System.Math.Floor(v + 0.5);
    }
}
