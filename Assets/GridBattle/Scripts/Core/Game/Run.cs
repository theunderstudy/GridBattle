// Run state machine: map → battle → (grow) → loot → map (or shop / rest) … until death or the Act 3 boss falls.
// Pure functions over a serialisable RunState: each returns a new state and never mutates its input.
using System;
using System.Collections.Generic;
using System.Linq;

namespace GridBattle
{
    public sealed class FightResolution
    {
        public RunState Run;
        public FighterInput Player;
        public FighterInput Enemy;
        public BattleResult Result;
        /// <summary>The grid gained a column from this win (the UI animates it).</summary>
        public bool Grew;
    }

    public enum ShopFailure { None, Gold, Room, Sold }

    public sealed class ShopResult
    {
        public RunState Run;
        public ItemRef? Ref;
        public ShopFailure Error;
        public bool Ok => Error == ShopFailure.None;
        public static ShopResult Fail(ShopFailure f) => new ShopResult { Error = f };
    }

    public static class Run
    {
        public const int Version = 7;
        public const int Acts = 3;
        public const int BaseMaxHp = 125;
        public const int BenchWidth = 4;
        /// <summary>No healing after a win by default; the Field Medic upgrade adds it.</summary>
        public const double PostWinHeal = 0;
        public const double RestHeal = 0.3;

        /// <summary>
        /// Steps per act: opening fights, three random fight rows, the merchant (with healer), two elites, a rest
        /// site, the boss. The merchant is a single node, so it reaches either elite.
        /// </summary>
        public const int StepsPerAct = 8;

        /// <summary>
        /// The node types a map step offers. Layout varies per run (seeded): fight rows have 2 or 3 nodes, and in
        /// Acts 2–3 a mid-act row may swap one fight for a Rest or the Merchant. Act 1 has no rest or merchant
        /// before the pre-elite merchant.
        /// </summary>
        private static NodeType[] StepTypes(Rng rng, int act, int step)
        {
            NodeType[] Fights(int n) => Enumerable.Repeat(NodeType.Fight, n).ToArray();
            switch (step)
            {
                case 0: return act == 1 ? new[] { NodeType.Fight } : Fights(2 + rng.Int(2));
                case 1: return Fights(2 + rng.Int(2));
                case 2:
                case 3:
                {
                    var types = Fights(2 + rng.Int(2));
                    if (act > 1 && rng.Chance(50)) types[rng.Int(types.Length)] = rng.Chance(50) ? NodeType.Rest : NodeType.Shop;
                    return types;
                }
                case 4: return new[] { NodeType.Shop }; // guaranteed shop (with healer), linked to both elites
                case 5: return new[] { NodeType.Elite, NodeType.Elite };
                case 6: return new[] { NodeType.Rest }; // guaranteed rest before every boss
                default: return new[] { NodeType.Boss };
            }
        }

        // ---- difficulty knobs ----
        private static double TierHp(EnemyTier t) => t == EnemyTier.Normal ? 1 : t == EnemyTier.Elite ? 1.3 : 1.5;
        /// <summary>Growing the grid also grows the character: + max HP (and current HP).</summary>
        public const int GrowthMaxHp = 20;
        private const double BossFill = 0.75;
        private const int EnemyHpBase = 30;
        private const int EnemyHpPerStep = 5;
        private const double FillBase = 0.4, FillPerAct = 0.12, FillPerStep = 0.02, FillEliteBonus = 0.1;

        // ---- economy knobs ----
        public const int StartGold = 5;
        private static int GoldPerWin(EnemyTier t) => t == EnemyTier.Normal ? 3 : t == EnemyTier.Elite ? 5 : 7;
        private const int GoldPerAct = 1;
        public const int ShopItemCount = 5;
        private const int ShopPricePerAct = 1;
        public const double HealServicePct = 0.4;
        private const int HealServiceBase = 4, HealServicePerAct = 2;

        // ---------------------------------------------------------------------------
        // Creation
        // ---------------------------------------------------------------------------

        public static List<MapStep> GenerateMap(uint seed)
        {
            var map = new List<MapStep>();
            for (int act = 1; act <= Acts; act++)
            {
                var rng = new Rng(Seeds.Derive(seed, "map", act));
                List<EnemyDef> ByTier(EnemyTier tier, int a) => Enemies.All.Where(e => e.Tier == tier && e.Acts.Contains(a)).ToList();
                var usedInAct = new HashSet<string>();
                var usedLastStep = new HashSet<string>();
                // Acts with three or more elites also hide one among the normal fights (steps 1–3), as an optional
                // harder fight; the elite row still offers two others. Its own random stream keeps the rest of the
                // map's layout unchanged.
                var optRng = new Rng(Seeds.Derive(seed, "optional-elite", act));
                int optStep = ByTier(EnemyTier.Elite, act).Count >= 3 ? 1 + optRng.Int(3) : -1;
                for (int step = 0; step < StepsPerAct; step++)
                {
                    var used = new HashSet<string>();
                    var ms = new MapStep();
                    var types = StepTypes(rng, act, step);
                    if (step == optStep)
                    {
                        var fights = Enumerable.Range(0, types.Length).Where(i => types[i] == NodeType.Fight).ToList();
                        // Keep a normal fight beside it; a row with only one fight passes it on to the next row.
                        if (fights.Count >= 2 || (step == 3 && fights.Count == 1)) types[fights[optRng.Int(fights.Count)]] = NodeType.Elite;
                        else optStep++;
                    }
                    // Every run opens with one easy fight, picked from the opening fights that exist. It has its own
                    // random stream so the rest of the map is the same whichever opener comes up.
                    var openers = Enemies.OpeningFights.Where(id => Enemies.All.Any(e => e.Id == id)).ToList();
                    if (act == 1 && step == 0 && openers.Count > 0)
                    {
                        string first = new Rng(Seeds.Derive(seed, "opener")).Pick(openers);
                        ms.choices.Add(new MapNode { id = "a1s0c0", type = NodeType.Fight, enemyId = first });
                        usedInAct.Add(first);
                        usedLastStep = new HashSet<string> { first };
                        map.Add(ms);
                        continue;
                    }
                    for (int i = 0; i < types.Length; i++)
                    {
                        var type = types[i];
                        var node = new MapNode { id = $"a{act}s{step}c{i}", type = type };
                        if (type != NodeType.Rest && type != NodeType.Shop)
                        {
                            var tier = type == NodeType.Fight ? EnemyTier.Normal : type == NodeType.Elite ? EnemyTier.Elite : EnemyTier.Boss;
                            // Prefer enemies not yet met this act, then ones not in the previous row; never repeat within a row.
                            var all = ByTier(tier, act);
                            var options = all.Where(e => !used.Contains(e.Id) && !usedInAct.Contains(e.Id)).ToList();
                            if (options.Count == 0) options = all.Where(e => !used.Contains(e.Id) && !usedLastStep.Contains(e.Id)).ToList();
                            if (options.Count == 0) options = all.Where(e => !used.Contains(e.Id)).ToList();
                            var enemy = rng.Pick(options.Count > 0 ? options : all);
                            used.Add(enemy.Id);
                            usedInAct.Add(enemy.Id);
                            node.enemyId = enemy.Id;
                        }
                        ms.choices.Add(node);
                    }
                    usedLastStep = used;
                    map.Add(ms);
                }
            }
            return map;
        }

        /// <summary>A fresh profile's setup: the Warrior, no upgrades.</summary>
        public static RunSetup DefaultSetup() => new RunSetup
        {
            Kit = MetaData.Warrior.Items,
            BaseMaxHp = BaseMaxHp,
            StartGold = StartGold,
            BenchWidth = BenchWidth,
            GridWidth = 3,
            PostWinHeal = PostWinHeal,
            GoldPerWinBonus = 0,
            ItemPool = null,
        };

        public static BoardState StarterBoard(RunSetup setup)
        {
            var b = Board.Create(setup.GridWidth, setup.BenchWidth);
            // Kit items are your starting items: forge upgrades apply to them (and whatever merges with them).
            foreach (var i in setup.Kit) { var c = i.Clone(); c.starter = true; b.grid.items.Add(c); }
            return b;
        }

        /// <summary>The item defs this run may offer in shops and general loot.</summary>
        public static List<ItemDef> Pool(RunState run, IEnumerable<ItemDef> all)
        {
            if (run.itemPool.Count == 0) return all.ToList();
            var allowed = new HashSet<string>(run.itemPool);
            return all.Where(d => allowed.Contains(d.Id)).ToList();
        }

        public static RunState New(uint seed, RunSetup setup = null)
        {
            setup = setup ?? DefaultSetup();
            return new RunState
            {
                version = Version,
                seed = seed,
                adventure = setup.Adventure ?? Adventures.Forest,
                act = 1,
                step = 0,
                hp = setup.BaseMaxHp,
                baseMaxHp = setup.BaseMaxHp,
                board = StarterBoard(setup),
                map = GenerateMap(seed),
                phase = RunPhase.Map,
                gold = setup.StartGold,
                mods = new RunMods { postWinHeal = setup.PostWinHeal, goldPerWinBonus = setup.GoldPerWinBonus },
                itemPool = setup.ItemPool?.ToList() ?? new List<string>(),
                gear = setup.Gear?.Select(g => g.Clone()).ToList() ?? new List<GearMods>(),
            };
        }

        // ---------------------------------------------------------------------------
        // Queries
        // ---------------------------------------------------------------------------

        public static MapStep CurrentStep(RunState run)
        {
            int i = (run.act - 1) * StepsPerAct + run.step;
            return run.act >= 1 && run.act <= Acts && i >= 0 && i < run.map.Count ? run.map[i] : null;
        }

        /// <summary>
        /// Map paths only link nearby nodes: node i of a row of n connects to node j of the next row of m when their
        /// horizontal positions are close, and every node keeps at least one link each way.
        /// </summary>
        public static bool Connected(int from, int fromCount, int to, int toCount)
        {
            if (fromCount <= 0 || toCount <= 0) return false;
            double Pos(int i, int n) => (i + 0.5) / n;
            double a = Pos(from, fromCount), b = Pos(to, toCount);
            if (Math.Abs(a - b) <= 0.34) return true; // also links diagonal neighbours between two rows of 3
            // Fallbacks so nothing is stranded: link to the nearest node in the other row.
            bool NearestOf(double p, int idx, int n) =>
                Enumerable.Range(0, n).All(k => Math.Abs(Pos(idx, n) - p) <= Math.Abs(Pos(k, n) - p) + 1e-9);
            return NearestOf(a, to, toCount) || NearestOf(b, from, fromCount);
        }

        /// <summary>Can the player travel to this node of the current step from the node they took last?</summary>
        public static bool CanReach(RunState run, int index)
        {
            var cur = CurrentStep(run);
            if (cur == null || index < 0 || index >= cur.choices.Count) return false;
            int i = (run.act - 1) * StepsPerAct + run.step;
            if (run.lastChoice < 0 || i == 0) return true;
            return Connected(run.lastChoice, run.map[i - 1].choices.Count, index, cur.choices.Count);
        }

        public static bool CanReach(RunState run, MapNode node)
        {
            var cur = CurrentStep(run);
            return cur != null && CanReach(run, cur.choices.FindIndex(c => c.id == node.id));
        }

        /// <summary>First node of the current step the player can reach.</summary>
        public static int FirstReachable(RunState run)
        {
            var cur = CurrentStep(run);
            if (cur == null) return 0;
            for (int i = 0; i < cur.choices.Count; i++) if (CanReach(run, i)) return i;
            return 0;
        }

        private static void Took(RunState next, RunState run, MapNode node)
        {
            var cur = CurrentStep(run);
            next.lastChoice = node == null || cur == null ? -1 : cur.choices.FindIndex(c => c.id == node.id);
        }

        public static FighterInput PlayerFighter(RunState run) => new FighterInput
        {
            Name = "You",
            Hp = run.hp,
            BaseMaxHp = run.baseMaxHp,
            Grid = run.board.grid,
            Skills = Skills.ForBattle(run.SkillRanks()),
            Gear = run.gear,
        };

        // ---------------------------------------------------------------------------
        // XP and the skill tree (resets every run)
        // ---------------------------------------------------------------------------

        /// <summary>XP for a win: 1 normal, 2 elite, 3 boss, plus skill bonuses.</summary>
        public static int XpForWin(RunState run, EnemyTier tier) =>
            (tier == EnemyTier.Boss ? 3 : tier == EnemyTier.Elite ? 2 : 1) + Skills.Value(run.SkillRanks(), SkillEffect.BonusXp);

        /// <summary>Whether a node can be bought now: requirements owned, condition met (first tier only), not maxed, enough XP.</summary>
        public static SkillTree.Failure CanBuySkill(RunState run, string id, DefLookup getDef)
        {
            if (IsOver(run)) return SkillTree.Failure.Unknown;
            var node = Skills.Get(id);
            if (node == null) return SkillTree.Failure.Unknown;
            return SkillTree.CanBuy(node, run.SkillRanks(), run.xp, Skills.ConditionMet(node, run.board, getDef));
        }

        /// <summary>Buy the next tier of a node. More HP also raises current HP by the same amount.</summary>
        public static (RunState run, SkillTree.Failure error) BuySkill(RunState run, string id, DefLookup getDef)
        {
            var err = CanBuySkill(run, id, getDef);
            if (err != SkillTree.Failure.None) return (run, err);
            var node = Skills.Get(id);
            var ranks = run.SkillRanks();
            int rank = SkillTree.Rank(ranks, id);
            int cost = SkillTree.NextCost(node, ranks).Value;
            int maxBefore = MaxHp(run, getDef);
            var next = run.Clone();
            next.xp -= cost;
            var entry = next.skills.FirstOrDefault(s => s.id == id);
            if (entry == null) next.skills.Add(new SkillRank { id = id, rank = rank + 1 });
            else entry.rank = rank + 1;
            int gained = MaxHp(next, getDef) - maxBefore;
            if (gained > 0) next.hp += gained;
            return (next, SkillTree.Failure.None);
        }

        public static int MaxHp(RunState run, DefLookup getDef) => Battle.Preview(PlayerFighter(run), getDef).MaxHp;

        /// <summary>Overall progress index (0-based) used for difficulty scaling.</summary>
        /// <summary>
        /// How far into the run a step is, for enemy HP and grid fill. Counted on the original 7-step act (four fight
        /// rows, elites, boss) so adding the rest site didn't make later fights tougher: the merchant and elites count
        /// as step 4, the rest site and boss as step 6.
        /// </summary>
        private static int CurveStep(int step) => step <= 3 ? step : step <= 5 ? 4 : 6;
        private const int CurveStepsPerAct = 7;
        private static int Progress(RunState run) => (run.act - 1) * CurveStepsPerAct + CurveStep(run.step);

        public static int EnemyHp(RunState run, EnemyTier tier)
        {
            // Rises steadily through the whole run (no per-act reduction).
            return JsMath.Round((EnemyHpBase + EnemyHpPerStep * Progress(run)) * TierHp(tier));
        }

        private static double EnemyFill(RunState run, EnemyTier tier)
        {
            if (tier == EnemyTier.Boss) return BossFill;
            double b = FillBase + FillPerAct * (run.act - 1) + FillPerStep * CurveStep(run.step);
            return Math.Min(1, tier == EnemyTier.Elite ? b + FillEliteBonus : b);
        }

        /// <summary>The enemy a node will field. Deterministic: previews always match the real fight.</summary>
        /// <summary>
        /// The grid width an encounter is built for, set by where it is on the map, never by the player's grid:
        /// Act 1 is 3 wide (its boss 4), Act 2 is 5 and Act 3 is 6.
        /// </summary>
        public static int EnemyWidth(int act, EnemyTier tier) =>
            act <= 1 ? (tier == EnemyTier.Boss ? 4 : 3) : act == 2 ? 5 : Board.MaxGridWidth;

        public static FighterInput EnemyFor(RunState run, MapNode node, DefLookup getDef)
        {
            var def = Enemies.Get(node.enemyId);
            int width = EnemyWidth(run.act, def.Tier);
            int hp = EnemyHp(run, def.Tier);
            // The handcrafted loadout for that width, else the nearest handcrafted one (wider first); generated only
            // for an encounter with none at all.
            if (def.Loadouts.Count > 0)
            {
                int w = def.Loadouts.ContainsKey(width) ? width
                    : def.Loadouts.Keys.OrderBy(k => Math.Abs(k - width)).ThenByDescending(k => k).First();
                return new FighterInput { Name = def.Name, Hp = hp, BaseMaxHp = hp, StartFull = true, Grid = new ItemGrid(w, Board.GridHeight, def.Loadouts[w]) };
            }
            var generated = EnemyGen.Generate(width, Seeds.Derive(run.seed, node.id, "enemy", width),
                def.Pool.Select(id => getDef(id)).ToList(), getDef, def.Name, hp, EnemyFill(run, def.Tier));
            generated.StartFull = true;
            return generated;
        }

        /// <summary>
        /// The run as it will be at a later step, for previewing fights there: act and step moved on, and the grid
        /// widened by every growth on the way (the Act 1 elite and each boss but the last). The current step counts:
        /// it hasn't been fought yet.
        /// </summary>
        public static RunState AsOf(RunState run, int act, int step)
        {
            var at = run.Clone();
            int from = (run.act - 1) * StepsPerAct + run.step, to = (act - 1) * StepsPerAct + step;
            for (int g = from; g < to && g < run.map.Count; g++)
            {
                int a = g / StepsPerAct + 1;
                bool grows = run.map[g].choices.Any(n => (n.type == NodeType.Elite && a == 1) || (n.type == NodeType.Boss && a < Acts));
                if (grows && Board.CanGrow(at.board)) at.board = Board.Grow(at.board, false);
            }
            at.act = act;
            at.step = step;
            return at;
        }

        public static bool IsOver(RunState run) => run.phase == RunPhase.Dead || run.phase == RunPhase.Won;

        // ---------------------------------------------------------------------------
        // Transitions
        // ---------------------------------------------------------------------------

        private static void AdvanceStep(RunState run)
        {
            run.step++;
            if (run.step < StepsPerAct) return;
            run.act++;
            run.step = 0;
        }

        /// <summary>
        /// Resolve a fight node completely (the replay is just presentation). The returned run state is already
        /// post-battle, so quitting during the animation can't undo a loss.
        /// </summary>
        public static FightResolution ResolveFight(RunState run, MapNode node, DefLookup getDef, IEnumerable<ItemDef> pool, bool recordFrames = true)
        {
            if (run.phase != RunPhase.Map) throw new InvalidOperationException($"Cannot fight in phase {run.phase}");
            var player = PlayerFighter(run);
            var enemy = EnemyFor(run, node, getDef);
            var result = Battle.Simulate(player, enemy, new BattleOptions
            {
                Seed = Seeds.Derive(run.seed, node.id, "battle"),
                GetDef = getDef,
                RecordFrames = recordFrames,
            });

            var next = run.Clone();
            Took(next, run, node);
            next.loot.Clear();

            if (result.Winner != Sides.Player)
            {
                next.hp = 0;
                next.phase = RunPhase.Dead;
                next.killedBy = enemy.Name;
                return new FightResolution { Player = player, Enemy = enemy, Result = result, Run = next };
            }

            var def = Enemies.Get(node.enemyId);
            int reward = GoldForWin(def.Tier, run.act) + run.mods.goldPerWinBonus;
            next.stats.fightsWon++;
            next.stats.goldEarned += reward;
            if (def.Tier == EnemyTier.Elite) next.stats.elitesWon++;
            if (def.Tier == EnemyTier.Boss) next.stats.bossesWon++;

            // Consumables that fired are used up for the rest of the run.
            next.lastConsumed = UsedUp(result);
            if (next.lastConsumed.Count > 0)
            {
                var used = new HashSet<int>(result.Events
                    .Where(e => e.Type == SimEventType.Fire && e.Side == Sides.Player && result.ItemIndex[e.Uid].Def.Consumable)
                    .Select(e => result.ItemIndex[e.Uid].Index));
                next.board.grid.items = next.board.grid.items.Where((p, i) => !used.Contains(i)).ToList();
            }

            var ranks = run.SkillRanks();
            int max = result.Final[0].MaxHp;
            double heal = run.mods.postWinHeal + Skills.Value(ranks, SkillEffect.HealBetweenFights) / 100.0;
            next.hp = Math.Min(max, Math.Max(1, result.Final[0].Hp) + JsMath.Round(max * heal));
            next.gold += reward;
            next.lastXp = XpForWin(run, def.Tier);
            next.xp += next.lastXp;
            next.xpEarned += next.lastXp;
            next.lastMaterials = Materials.Roll(Seeds.Derive(run.seed, node.id, "materials"), def.Id, def.Tier, run.act,
                Skills.Value(ranks, SkillEffect.Resources));
            next.materials = Materials.Add(next.materials, next.lastMaterials);

            if (def.Tier == EnemyTier.Boss && run.act == Acts)
            {
                next.phase = RunPhase.Won;
                return new FightResolution { Player = player, Enemy = enemy, Result = result, Run = next };
            }

            next.loot = Loot.Roll(Seeds.Derive(run.seed, node.id, "loot"), run.act, def.Tier, def.Name,
                enemy.Grid.items.Select(i => i.defId), pool);
            // Growth is automatic: a new column on the right and more Max HP.
            bool grows = Board.CanGrow(run.board) &&
                ((node.type == NodeType.Elite && run.act == 1) || (node.type == NodeType.Boss && run.act < Acts));
            if (grows) ApplyGrowth(next);
            next.phase = RunPhase.Loot;
            AdvanceStep(next);
            return new FightResolution { Player = player, Enemy = enemy, Result = result, Run = next, Grew = grows };
        }

        /// <summary>Names of the player's consumable items that fired in this battle (each once, in grid order).</summary>
        public static List<string> UsedUp(BattleResult result) => result.Events
            .Where(e => e.Type == SimEventType.Fire && e.Side == Sides.Player && result.ItemIndex[e.Uid].Def.Consumable)
            .Select(e => result.ItemIndex[e.Uid]).GroupBy(i => i.Index).OrderBy(g => g.Key).Select(g => g.First().Def.Name).ToList();

        public static RunState Rest(RunState run, DefLookup getDef, MapNode node = null)
        {
            if (run.phase != RunPhase.Map) throw new InvalidOperationException($"Cannot rest in phase {run.phase}");
            int max = MaxHp(run, getDef);
            var next = run.Clone();
            Took(next, run, node ?? CurrentStep(run)?.choices.FirstOrDefault(c => c.type == NodeType.Rest));
            next.hp = Math.Min(max, run.hp + JsMath.Round(max * RestHeal));
            next.stats.rests++;
            AdvanceStep(next);
            return next;
        }

        private static void ApplyGrowth(RunState run)
        {
            run.board = Board.Grow(run.board, false);
            run.baseMaxHp += GrowthMaxHp;
            run.hp += GrowthMaxHp;
        }

        /// <summary>Saves from before growth was automatic can be parked in the Grow phase: finish it.</summary>
        public static RunState MigrateLegacyGrow(RunState run)
        {
            if (run.phase != RunPhase.Grow) return run;
            var next = run.Clone();
            ApplyGrowth(next);
            next.phase = RunPhase.Loot;
            return next;
        }

        /// <summary>Take a loot offer: the grid first, then the bench, merging with an identical item. Null if there is no room anywhere.</summary>
        public static (RunState run, ItemRef where)? TakeLoot(RunState run, int index, DefLookup getDef)
        {
            if (run.phase != RunPhase.Loot || index < 0 || index >= run.loot.Count) return null;
            return FinishLoot(run, Board.AddAndMerge(run.board, run.loot[index].defId, getDef, gridFirst: true));
        }

        /// <summary>Take a loot offer by dropping it at (x, y) in a container. Null if it can't go there.</summary>
        public static (RunState run, ItemRef where)? TakeLootAt(RunState run, int index, ContainerId c, int x, int y, DefLookup getDef)
        {
            if (run.phase != RunPhase.Loot || index < 0 || index >= run.loot.Count) return null;
            return FinishLoot(run, Board.AddAt(run.board, c, run.loot[index].defId, x, y, getDef));
        }

        private static (RunState run, ItemRef where)? FinishLoot(RunState run, MoveResult placed)
        {
            if (placed == null) return null;
            var next = run.Clone();
            next.board = placed.State;
            next.loot.Clear();
            next.phase = RunPhase.Map;
            return (next, placed.Ref);
        }

        /// <summary>Pass on the rewards: take nothing (no gold either).</summary>
        public static RunState PassLoot(RunState run)
        {
            if (run.phase != RunPhase.Loot) return run;
            var next = run.Clone();
            next.loot.Clear();
            next.phase = RunPhase.Map;
            return next;
        }

        /// <summary>Rearranging is allowed in any live phase. HP is clamped if max HP dropped.</summary>
        public static RunState SetBoard(RunState run, BoardState board, DefLookup getDef)
        {
            var next = run.Clone();
            next.board = board.Clone();
            next.hp = Math.Min(next.hp, MaxHp(next, getDef));
            return next;
        }

        public static RunState DiscardItem(RunState run, ItemRef r, DefLookup getDef) => SetBoard(run, Board.RemoveItem(run.board, r), getDef);

        // ---------------------------------------------------------------------------
        // Gold and selling
        // ---------------------------------------------------------------------------

        public static int GoldForWin(EnemyTier tier, int act) => GoldPerWin(tier) + GoldPerAct * (act - 1);

        /// <summary>Half the item's value; pass the levelled definition (ItemLevels.ForItem) for merged items.</summary>
        public static int SellPrice(ItemDef def) => Math.Max(1, def.Price / 2);

        /// <summary>Selling works between fights (map, loot, shop).</summary>
        public static RunState SellItem(RunState run, ItemRef r, DefLookup getDef)
        {
            if (IsOver(run)) return run;
            var item = Board.GetItem(run.board, r);
            if (item == null) return run;
            var next = SetBoard(run, Board.RemoveItem(run.board, r), getDef);
            next.gold += SellPrice(ItemLevels.ForItem(item, getDef));
            return next;
        }

        // ---------------------------------------------------------------------------
        // Shop
        // ---------------------------------------------------------------------------

        public static int HealServiceCost(RunState run) => HealServiceBase + HealServicePerAct * (run.act - 1);

        /// <summary>A merchant's stock is fixed for the visit (no rerolls).</summary>
        private static ShopState StockShop(RunState run, string nodeId, IEnumerable<ItemDef> pool, DefLookup getDef)
        {
            uint seed = Seeds.Derive(run.seed, nodeId, "shop", 0);
            int bump = ShopPricePerAct * (run.act - 1);
            var shop = new ShopState { nodeId = nodeId };
            foreach (var id in Loot.RollGeneralItems(seed, run.act, pool, ShopItemCount))
                shop.items.Add(new ShopItem { defId = id, price = getDef(id).Price + bump });
            return shop;
        }

        public static RunState EnterShop(RunState run, MapNode node, IEnumerable<ItemDef> pool, DefLookup getDef)
        {
            if (run.phase != RunPhase.Map || node.type != NodeType.Shop) return run;
            var next = run.Clone();
            Took(next, run, node);
            next.phase = RunPhase.Shop;
            next.shop = StockShop(run, node.id, pool, getDef);
            return next;
        }

        public static ShopResult BuyItem(RunState run, int index, DefLookup getDef)
        {
            if (!run.HasShop || index < 0 || index >= run.shop.items.Count || run.shop.items[index].sold) return ShopResult.Fail(ShopFailure.Sold);
            var offer = run.shop.items[index];
            if (run.gold < offer.price) return ShopResult.Fail(ShopFailure.Gold);
            var placed = Board.AddAndMerge(run.board, offer.defId, getDef);
            if (placed == null) return ShopResult.Fail(ShopFailure.Room);
            var next = run.Clone();
            next.gold -= offer.price;
            next.board = placed.State;
            next.shop.items[index].sold = true;
            return new ShopResult { Run = next, Ref = placed.Ref };
        }

        public static ShopResult BuyHeal(RunState run, DefLookup getDef)
        {
            if (!run.HasShop || run.shop.healUsed) return ShopResult.Fail(ShopFailure.Sold);
            int cost = HealServiceCost(run);
            if (run.gold < cost) return ShopResult.Fail(ShopFailure.Gold);
            int max = MaxHp(run, getDef);
            var next = run.Clone();
            next.gold -= cost;
            next.hp = Math.Min(max, run.hp + JsMath.Round(max * HealServicePct));
            next.shop.healUsed = true;
            return new ShopResult { Run = next };
        }

        public static RunState LeaveShop(RunState run)
        {
            if (run.phase != RunPhase.Shop) return run;
            var next = run.Clone();
            next.phase = RunPhase.Map;
            next.shop = null;
            AdvanceStep(next);
            return next;
        }

        /// <summary>Give up the current run (counts as a death).</summary>
        public static RunState Abandon(RunState run)
        {
            if (IsOver(run)) return run;
            var next = run.Clone();
            next.phase = RunPhase.Dead;
            next.loot.Clear();
            next.shop = null;
            next.killedBy = "giving up";
            return next;
        }
    }
}
