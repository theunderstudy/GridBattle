using System.Collections.Generic;
using System.Linq;

namespace GridBattle.Tests
{
    internal static class H
    {
        public static FighterInput Fighter(string name, int hp, params (string id, int x, int y)[] items) =>
            FighterW(name, hp, 6, items);

        public static FighterInput FighterW(string name, int hp, int width, params (string id, int x, int y)[] items) => new FighterInput
        {
            Name = name,
            Hp = hp,
            BaseMaxHp = hp,
            Grid = new ItemGrid(width, 3, items.Select(i => new PlacedItem(i.id, i.x, i.y))),
        };

        public static FighterInput Dummy(int hp = 1000) => Fighter("Dummy", hp);

        public static BattleResult Fight(FighterInput a, FighterInput b, uint seed = 1, bool frames = false) =>
            Battle.Simulate(a, b, new BattleOptions { Seed = seed, GetDef = Items.Lookup, RecordFrames = frames });

        public static List<int> FireTimes(BattleResult r, int side, string defId) =>
            r.Events.Where(e => e.Type == SimEventType.Fire && e.Side == side && r.ItemIndex[e.Uid].DefId == defId)
                .Select(e => e.T).ToList();

        public static List<SimEvent> Damage(BattleResult r, int side) =>
            r.Events.Where(e => e.Type == SimEventType.Damage && e.Side == side).ToList();

        /// <summary>Simple bot: first choice, take first loot that fits, grow right, leave shops.</summary>
        public static RunState PlayBot(uint seed)
        {
            var pool = Items.All;
            var run = Run.New(seed);
            for (int guard = 0; guard < 100 && !Run.IsOver(run); guard++)
            {
                if (run.phase == RunPhase.Grow) run = Run.ChooseGrowth(run, false);
                else if (run.phase == RunPhase.Loot)
                {
                    (RunState run, ItemRef where)? taken = null;
                    for (int i = 0; i < run.loot.Count && taken == null; i++) taken = Run.TakeLoot(run, i, Items.Lookup);
                    run = taken?.run ?? Run.SkipLoot(run);
                }
                else if (run.phase == RunPhase.Shop) run = Run.LeaveShop(run);
                else
                {
                    var node = Run.CurrentStep(run).choices[0];
                    if (node.type == NodeType.Rest) run = Run.Rest(run, Items.Lookup);
                    else if (node.type == NodeType.Shop) run = Run.EnterShop(run, node, pool, Items.Lookup);
                    else run = Run.ResolveFight(run, node, Items.Lookup, pool, false).Run;
                }
            }
            return run;
        }
    }
}
