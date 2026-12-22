using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    /// <summary>What happened at one map step of a bot run.</summary>
    [Serializable]
    public sealed class BotStep
    {
        public int Act, Step;
        public string Label;
        /// <summary>"Fight", "Elite", "Boss", "Rest" or "Shop".</summary>
        public string Node;
        public string Enemy = "";
        public bool Won;
        public int HpBefore, HpAfter, MaxHp;
        public int GoldAfter;
        public List<string> Offered = new List<string>();
        public string Taken = "";
        public List<string> Bought = new List<string>();
        public List<string> Sold = new List<string>();
        public bool Healed;
        /// <summary>The grid after this step, for the run viewer.</summary>
        public List<PlacedItem> Grid = new List<PlacedItem>();
        public int GridWidth;
        /// <summary>Talents learned after this step (names).</summary>
        public List<string> Learned = new List<string>();
    }

    /// <summary>One whole bot run with a tag preference.</summary>
    [Serializable]
    public sealed class BotRun
    {
        public Tag[] Tags;
        public uint Seed;
        public bool Won;
        public int FightsWon;
        /// <summary>Map steps cleared (all of Act 1 = <see cref="Run.StepsPerAct"/>).</summary>
        public int StepsCleared;
        public int CircleReached;
        public string DiedAt = "";
        public string KilledBy = "";
        public int FinalHp, FinalMaxHp, Gold;
        public List<PlacedItem> FinalGrid = new List<PlacedItem>();
        public int FinalGridWidth;
        /// <summary>Talents owned at the end (names, in the order learned).</summary>
        public List<string> Talents = new List<string>();
        /// <summary>Grid items that list at least one of the bot's tags.</summary>
        public int MatchingItems;
        public List<BotStep> Steps = new List<BotStep>();
    }

    /// <summary>
    /// A bot that plays a run favouring three tags (design note 25). Every choice ranks items by
    /// <see cref="Score"/>: how many of the tags an item lists, then its level, then rarity. It takes the best loot,
    /// buys tag items at merchants (and the heal when low), rests when hurt, swaps low-priority items out when a better
    /// one needs room, packs its grid best-first, and spends XP down the talent branch its grid suits best.
    /// Deterministic for a seed.
    /// </summary>
    public static class TagBot
    {
        /// <summary>Rest below this share of max HP when a rest is reachable.</summary>
        public const double RestBelow = 0.45;
        /// <summary>Buy the merchant's heal below this share of max HP.</summary>
        public const double HealBelow = 0.55;
        private const int StepGuard = 200;

        /// <summary>Every unordered set of 3 from these tags, in a stable order.</summary>
        public static List<Tag[]> Triples(IList<Tag> tags)
        {
            var list = new List<Tag[]>();
            for (int a = 0; a < tags.Count; a++)
                for (int b = a + 1; b < tags.Count; b++)
                    for (int c = b + 1; c < tags.Count; c++)
                        list.Add(new[] { tags[a], tags[b], tags[c] });
            return list;
        }

        public static int Matches(ItemDef d, Tag[] tags) => d?.Tags == null ? 0 : tags.Count(t => d.HasTag(t));

        /// <summary>How much the bot wants an item: tag matches first, then level, then rarity, then whether it deals damage.</summary>
        public static int Score(ItemDef d, int level, Tag[] tags) =>
            d == null ? 0 : Matches(d, tags) * 10000 + level * 1000 + (int)d.Rarity * 100 + (d.DealsDamage ? 10 : 0);

        private static int Score(PlacedItem p, Tag[] tags, DefLookup getDef) => Score(getDef(p.defId), p.Level, tags);

        public static BotRun Play(uint seed, Tag[] tags, DefLookup getDef, IReadOnlyList<ItemDef> all, RunSetup setup = null)
        {
            var run = Run.New(seed, setup);
            var report = new BotRun { Tags = tags, Seed = seed };
            for (int guard = 0; guard < StepGuard && !Run.IsOver(run); guard++)
            {
                var cur = Run.CurrentStep(run);
                if (cur == null || run.phase != RunPhase.Map) break;
                var step = new BotStep { Act = run.act, Step = run.step, Label = Run.StepLabel(run), HpBefore = run.hp, MaxHp = Run.MaxHp(run, getDef) };
                var node = ChooseNode(run, cur, getDef);
                step.Node = node.type.ToString();
                var pool = Run.Pool(run, all);
                switch (node.type)
                {
                    case NodeType.Rest:
                        run = Run.Rest(run, getDef, node);
                        break;
                    case NodeType.Shop:
                        run = Shop(Run.EnterShop(run, node, pool, getDef), tags, getDef, step);
                        break;
                    default:
                        var fight = Run.ResolveFight(run, node, getDef, pool, false);
                        step.Enemy = fight.Enemy.Name;
                        step.Won = fight.Result.Winner == Sides.Player;
                        run = fight.Run;
                        if (run.phase == RunPhase.Loot)
                        {
                            // Rerolls go on rewards with none of the wanted tags.
                            while (Run.CanRerollLoot(run) && !run.loot.Any(o => getDef(o.defId).Tags.Any(tags.Contains))) run = Run.RerollLoot(run, getDef, pool);
                            run = TakeLoot(run, tags, getDef, step);
                        }
                        break;
                }
                run = Arrange(run, tags, getDef, step);
                run = Learn(run, tags, getDef, step);
                step.HpAfter = run.hp;
                step.MaxHp = Run.MaxHp(run, getDef);
                step.GoldAfter = run.gold;
                step.Grid = run.board.grid.items.Select(p => p.Clone()).ToList();
                step.GridWidth = run.board.grid.width;
                report.Steps.Add(step);
            }

            report.Won = run.phase == RunPhase.Won;
            report.FightsWon = run.stats.fightsWon;
            report.StepsCleared = report.Steps.Count(s => s.Node == "Rest" || s.Node == "Shop" || s.Won);
            var last = report.Steps.LastOrDefault();
            report.CircleReached = last == null ? 0 : Run.CircleOf(last.Act, last.Step);
            if (!report.Won && last != null) { report.DiedAt = last.Label; report.KilledBy = run.killedBy; }
            report.FinalHp = Math.Max(0, run.hp);
            report.FinalMaxHp = Run.MaxHp(run, getDef);
            report.Gold = run.gold;
            report.FinalGrid = run.board.grid.items.Select(p => p.Clone()).ToList();
            report.FinalGridWidth = run.board.grid.width;
            report.Talents = run.talents.Select(id => Talents.Get(id).Name).ToList();
            report.MatchingItems = run.board.grid.items.Count(p => Matches(getDef(p.defId), tags) > 0);
            return report;
        }

        // ---------------- talents ----------------

        /// <summary>
        /// Spend XP: More HP first, then the branch that fits the grid best (Ranged weapons, Slashing weapons or
        /// Defensive items, with a nudge from the bot's tags), saving up for its next talent before starting another.
        /// </summary>
        private static RunState Learn(RunState run, Tag[] tags, DefLookup getDef, BotStep step)
        {
            var defs = run.board.grid.items.Select(p => getDef(p.defId)).ToList();
            int Fit(TalentBranch b)
            {
                switch (b)
                {
                    case TalentBranch.Bows: return 3 * defs.Count(d => d.DealsDamage && d.HasTag(Tag.Ranged)) + (tags.Contains(Tag.Ranged) ? 2 : 0);
                    case TalentBranch.Blades: return 3 * defs.Count(d => d.DealsDamage && d.HasTag(Tag.Slashing)) + (tags.Contains(Tag.Slashing) ? 2 : 0);
                    case TalentBranch.Shields: return 2 * defs.Count(d => d.HasTag(Tag.Defensive)) + tags.Count(t => TagRules.Family(t) == "Defensive");
                    default: return int.MaxValue;
                }
            }
            while (!Run.IsOver(run))
            {
                // A branch already started is worth finishing.
                int Weight(TalentBranch b) => b == TalentBranch.Root ? int.MaxValue
                    : Fit(b) + 2 * run.talents.Count(id => Talents.SlotOf(id).Branch == b);
                int next = Enumerable.Range(0, Talents.Slots.Length)
                    .Where(i => Run.CanLearn(run, run.talentsOffered[i]) is Talents.Failure f && (f == Talents.Failure.None || f == Talents.Failure.Xp))
                    .OrderByDescending(i => Weight(Talents.Slots[i].Branch)).ThenBy(i => Talents.Slots[i].Column).ThenBy(i => i)
                    .DefaultIfEmpty(-1).First();
                if (next < 0) return run;
                string id0 = run.talentsOffered[next];
                if (Run.CanLearn(run, id0) != Talents.Failure.None) return run;
                run = Run.LearnTalent(run, id0);
                step?.Learned.Add(Talents.Get(id0).Name);
            }
            return run;
        }

        // ---------------- map ----------------

        private static MapNode ChooseNode(RunState run, MapStep cur, DefLookup getDef)
        {
            var reachable = Enumerable.Range(0, cur.choices.Count).Where(i => Run.CanReach(run, i)).Select(i => cur.choices[i]).ToList();
            if (reachable.Count == 0) reachable = cur.choices.ToList();
            double hp = run.hp / (double)Math.Max(1, Run.MaxHp(run, getDef));
            var rest = reachable.FirstOrDefault(n => n.type == NodeType.Rest);
            if (rest != null && hp < RestBelow) return rest;
            var shop = reachable.FirstOrDefault(n => n.type == NodeType.Shop);
            if (shop != null && run.gold >= 5) return shop;
            return reachable.FirstOrDefault(n => n.HasEnemy) ?? rest ?? shop ?? reachable[0];
        }

        // ---------------- loot and shop ----------------

        /// <summary>The level an item would have once added (it merges into an identical level-1 item).</summary>
        private static int LevelIfAdded(BoardState b, string id) =>
            b.grid.items.Concat(b.bench.items).Any(p => p.defId == id && p.Level == 1) ? 2 : 1;

        private static RunState TakeLoot(RunState run, Tag[] tags, DefLookup getDef, BotStep step)
        {
            step.Offered = run.loot.Select(o => o.defId).ToList();
            var order = Enumerable.Range(0, run.loot.Count)
                .OrderByDescending(i => Score(getDef(run.loot[i].defId), LevelIfAdded(run.board, run.loot[i].defId), tags)).ToList();
            foreach (int i in order)
            {
                string id = run.loot[i].defId;
                int want = Score(getDef(id), LevelIfAdded(run.board, id), tags);
                var made = MakeRoom(run, want, tags, getDef, step, r => Run.TakeLoot(r, i, getDef)?.run);
                if (made == null) continue;
                step.Taken = id;
                return made;
            }
            return Run.PassLoot(run);
        }

        private static RunState Shop(RunState run, Tag[] tags, DefLookup getDef, BotStep step)
        {
            if (!run.HasShop) return run;
            int max = Run.MaxHp(run, getDef);
            if (run.hp < max * HealBelow || (run.hp < max && Run.HealServiceCost(run) == 0))
            {
                var heal = Run.BuyHeal(run, getDef);
                if (heal.Ok) { run = heal.Run; step.Healed = true; }
            }
            while (true)
            {
                var shop = run.shop;
                int best = -1, bestScore = 0;
                for (int i = 0; i < shop.items.Count; i++)
                {
                    var o = shop.items[i];
                    var d = getDef(o.defId);
                    if (o.sold || o.price > run.gold || Matches(d, tags) == 0) continue;
                    int s = Score(d, LevelIfAdded(run.board, o.defId), tags);
                    if (s > bestScore) { best = i; bestScore = s; }
                }
                if (best < 0) break;
                int index = best;
                string id = shop.items[index].defId;
                var bought = MakeRoom(run, bestScore, tags, getDef, step, r =>
                {
                    var res = Run.BuyItem(r, index, getDef);
                    return res.Ok ? res.Run : null;
                });
                if (bought == null)
                {
                    // Can't fit it: mark it skipped by pretending it sold, so the loop moves on.
                    var skip = run.Clone();
                    skip.shop.items[index].sold = true;
                    run = skip;
                    continue;
                }
                step.Bought.Add(id);
                run = bought;
            }
            // Put back what the skip loop marked, so the saved shop state stays honest (the run leaves the shop anyway).
            return Run.LeaveShop(run);
        }

        /// <summary>
        /// Try an add; if there's no room, sell the lowest-priority item worth less than <paramref name="want"/> and try
        /// again (bench first). Null if it still doesn't fit.
        /// </summary>
        private static RunState MakeRoom(RunState run, int want, Tag[] tags, DefLookup getDef, BotStep step, Func<RunState, RunState> add)
        {
            var tried = add(run);
            if (tried != null) return tried;
            var cur = run;
            for (int n = 0; n < 4; n++)
            {
                var victims = cur.board.bench.items.Select((p, i) => (p, r: new ItemRef(ContainerId.Bench, i)))
                    .Concat(cur.board.grid.items.Select((p, i) => (p, r: new ItemRef(ContainerId.Grid, i))))
                    .Where(v => Score(v.p, tags, getDef) < want)
                    .OrderBy(v => Score(v.p, tags, getDef)).ToList();
                if (victims.Count == 0) return null;
                var v0 = victims[0];
                step.Sold.Add(v0.p.defId);
                cur = Run.SellItem(cur, v0.r, getDef);
                tried = add(cur);
                if (tried != null) return tried;
            }
            return null;
        }

        // ---------------- arranging ----------------

        /// <summary>
        /// Merge twins, then repack: search for the grid layout with the highest total <see cref="Score"/> (so tag items
        /// win the space, but a spare cell still takes whatever fits), the rest on the bench; anything that fits nowhere is sold.
        /// </summary>
        public static RunState Arrange(RunState run, Tag[] tags, DefLookup getDef, BotStep step = null)
        {
            if (Run.IsOver(run)) return run;
            var merged = Board.AutoMerge(run.board).State;
            var items = merged.grid.items.Concat(merged.bench.items)
                .OrderByDescending(p => Score(p, tags, getDef))
                .ThenByDescending(p => { var d = getDef(p.defId); return d.W * d.H; })
                .ToList();
            var onGrid = Pack(items, merged.grid, p => Score(p, tags, getDef), getDef);
            var next = merged.Clone();
            next.grid.items.Clear();
            next.bench.items.Clear();
            int gold = 0;
            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                if (onGrid[i].HasValue) { next.grid.items.Add(new PlacedItem(p.defId, onGrid[i].Value.x, onGrid[i].Value.y, p.Level)); continue; }
            }
            for (int i = 0; i < items.Count; i++)
            {
                if (onGrid[i].HasValue) continue;
                var p = items[i];
                var spot = Board.FindFreeSpot(next.bench, p.defId, getDef);
                if (spot != null) { next.bench.items.Add(new PlacedItem(p.defId, spot.Value.x, spot.Value.y, p.Level)); continue; }
                gold += Run.SellPrice(ItemLevels.ForItem(p, getDef));
                step?.Sold.Add(p.defId);
            }
            var arranged = Run.SetBoard(run, next, getDef);
            arranged.gold += gold;
            return arranged;
        }

        /// <summary>
        /// Branch-and-bound packing: each item (best first) goes in any spot that fits, or is left out; keeps the layout
        /// with the highest total score. Small grids (≤ 6×3) make this cheap; a node budget caps the worst case.
        /// </summary>
        private static (int x, int y)?[] Pack(List<PlacedItem> items, ItemGrid grid, Func<PlacedItem, int> score, DefLookup getDef)
        {
            int n = items.Count, w = grid.width, h = grid.height;
            var size = items.Select(p => { var d = getDef(p.defId); return (w: d.W, h: d.H); }).ToArray();
            var value = items.Select(score).Select(v => Math.Max(1, v)).ToArray();
            var rest = new int[n + 1];
            for (int i = n - 1; i >= 0; i--) rest[i] = rest[i + 1] + value[i];
            var used = new bool[w, h];
            for (int x = 0; x < w; x++) for (int y = 0; y < h; y++) used[x, y] = grid.IsClosed(x, y);
            var cur = new (int x, int y)?[n];
            var best = new (int x, int y)?[n];
            int bestScore = -1, nodes = 0;

            bool Fits(int i, int x, int y)
            {
                if (x + size[i].w > w || y + size[i].h > h) return false;
                for (int a = x; a < x + size[i].w; a++) for (int b = y; b < y + size[i].h; b++) if (used[a, b]) return false;
                return true;
            }
            void Mark(int i, int x, int y, bool on)
            {
                for (int a = x; a < x + size[i].w; a++) for (int b = y; b < y + size[i].h; b++) used[a, b] = on;
            }
            void Search(int i, int got)
            {
                if (++nodes > 40000 || got + rest[i] <= bestScore) return;
                if (i == n) { bestScore = got; Array.Copy(cur, best, n); return; }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        if (!Fits(i, x, y)) continue;
                        Mark(i, x, y, true); cur[i] = (x, y);
                        Search(i + 1, got + value[i]);
                        Mark(i, x, y, false); cur[i] = null;
                        if (got + rest[i] <= bestScore) return;
                    }
                Search(i + 1, got);
            }
            Search(0, 0);
            return best;
        }
    }
}
