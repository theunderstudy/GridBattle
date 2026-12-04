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
    }

    public enum ShopFailure { None, Gold, Room, Sold, Full }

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
        public const int Version = 4;
        public const int Acts = 3;
        public const int BaseMaxHp = 100;
        public const int BenchWidth = 4;
        public const double PostWinHeal = 0.1;
        public const double RestHeal = 0.3;

        /// <summary>One act: which node types each step offers.</summary>
        private static readonly NodeType[][] ActTemplate =
        {
            new[] { NodeType.Fight, NodeType.Fight },
            new[] { NodeType.Fight, NodeType.Fight },
            new[] { NodeType.Rest, NodeType.Shop, NodeType.Fight },
            new[] { NodeType.Fight, NodeType.Fight },
            new[] { NodeType.Elite, NodeType.Elite },
            new[] { NodeType.Shop }, // guaranteed shop (with healer) before every boss
            new[] { NodeType.Boss },
        };

        public static int StepsPerAct => ActTemplate.Length;

        // ---- difficulty knobs ----
        private static double TierHp(EnemyTier t) => t == EnemyTier.Normal ? 1 : t == EnemyTier.Elite ? 1.3 : 1.5;
        /// <summary>Growing the grid also grows the character: + max HP (and current HP).</summary>
        public const int GrowthMaxHp = 20;
        private const double BossFill = 0.75;
        private const int EnemyHpBase = 30;
        private const int EnemyHpPerStep = 5;
        /// <summary>Extra enemy HP multiplier per act (index = act - 1).</summary>
        private static readonly double[] EnemyHpActMult = { 1, 0.75, 0.65 };
        private const double FillBase = 0.4, FillPerAct = 0.12, FillPerStep = 0.02, FillEliteBonus = 0.1;

        // ---- economy knobs ----
        public const int StartGold = 5;
        private static int GoldPerWin(EnemyTier t) => t == EnemyTier.Normal ? 4 : t == EnemyTier.Elite ? 7 : 10;
        private const int GoldPerAct = 2;
        public const int SkipLootGold = 2;
        public const int ShopItemCount = 5;
        public const int ShopConsumableCount = 2;
        public const int MaxConsumables = 3;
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
                for (int step = 0; step < ActTemplate.Length; step++)
                {
                    var used = new HashSet<string>();
                    var ms = new MapStep();
                    var types = ActTemplate[step];
                    for (int i = 0; i < types.Length; i++)
                    {
                        var type = types[i];
                        var node = new MapNode { id = $"a{act}s{step}c{i}", type = type };
                        if (type != NodeType.Rest && type != NodeType.Shop)
                        {
                            var tier = type == NodeType.Fight ? EnemyTier.Normal : type == NodeType.Elite ? EnemyTier.Elite : EnemyTier.Boss;
                            var options = ByTier(tier, act).Where(e => !used.Contains(e.Id)).ToList();
                            var enemy = rng.Pick(options.Count > 0 ? options : ByTier(tier, act));
                            used.Add(enemy.Id);
                            node.enemyId = enemy.Id;
                        }
                        ms.choices.Add(node);
                    }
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
            foreach (var i in setup.Kit) b.grid.items.Add(i.Clone());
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

        public static FighterInput PlayerFighter(RunState run) => new FighterInput
        {
            Name = "You",
            Hp = run.hp,
            BaseMaxHp = run.baseMaxHp,
            Grid = run.board.grid,
            Buffs = run.buffs,
        };

        public static int MaxHp(RunState run, DefLookup getDef) => Battle.Preview(PlayerFighter(run), getDef).MaxHp;

        /// <summary>Overall progress index (0-based) used for difficulty scaling.</summary>
        private static int Progress(RunState run) => (run.act - 1) * StepsPerAct + run.step;

        public static int EnemyHp(RunState run, EnemyTier tier)
        {
            double actMult = run.act - 1 < EnemyHpActMult.Length ? EnemyHpActMult[run.act - 1] : 1;
            return JsMath.Round((EnemyHpBase + EnemyHpPerStep * Progress(run)) * TierHp(tier) * actMult);
        }

        private static double EnemyFill(RunState run, EnemyTier tier)
        {
            if (tier == EnemyTier.Boss) return BossFill;
            double b = FillBase + FillPerAct * (run.act - 1) + FillPerStep * run.step;
            return Math.Min(1, tier == EnemyTier.Elite ? b + FillEliteBonus : b);
        }

        /// <summary>The enemy a node will field. Deterministic: previews always match the real fight.</summary>
        public static FighterInput EnemyFor(RunState run, MapNode node, DefLookup getDef)
        {
            var def = Enemies.Get(node.enemyId);
            int width = run.board.grid.width;
            int hp = EnemyHp(run, def.Tier);
            if (def.Loadouts.TryGetValue(width, out var handcrafted))
                return new FighterInput { Name = def.Name, Hp = hp, BaseMaxHp = hp, Grid = new ItemGrid(width, Board.GridHeight, handcrafted) };
            return EnemyGen.Generate(width, Seeds.Derive(run.seed, node.id, "enemy", width),
                def.Pool.Select(id => getDef(id)).ToList(), getDef, def.Name, hp, EnemyFill(run, def.Tier));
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
            next.buffs = new FighterBuffs();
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

            int max = result.Final[0].MaxHp;
            next.hp = Math.Min(max, Math.Max(1, result.Final[0].Hp) + JsMath.Round(max * run.mods.postWinHeal));
            next.gold += reward;

            if (def.Tier == EnemyTier.Boss && run.act == Acts)
            {
                next.phase = RunPhase.Won;
                return new FightResolution { Player = player, Enemy = enemy, Result = result, Run = next };
            }

            next.loot = Loot.Roll(Seeds.Derive(run.seed, node.id, "loot"), run.act, def.Tier, def.Name,
                enemy.Grid.items.Select(i => i.defId), pool);
            bool grows = Board.CanGrow(run.board) &&
                ((node.type == NodeType.Elite && run.act == 1) || (node.type == NodeType.Boss && run.act < Acts));
            next.phase = grows ? RunPhase.Grow : RunPhase.Loot;
            AdvanceStep(next);
            return new FightResolution { Player = player, Enemy = enemy, Result = result, Run = next };
        }

        public static RunState Rest(RunState run, DefLookup getDef)
        {
            if (run.phase != RunPhase.Map) throw new InvalidOperationException($"Cannot rest in phase {run.phase}");
            int max = MaxHp(run, getDef);
            var next = run.Clone();
            next.hp = Math.Min(max, run.hp + JsMath.Round(max * RestHeal));
            next.stats.rests++;
            AdvanceStep(next);
            return next;
        }

        public static RunState ChooseGrowth(RunState run, bool left)
        {
            if (run.phase != RunPhase.Grow) return run;
            var next = run.Clone();
            next.board = Board.Grow(run.board, left);
            next.baseMaxHp += GrowthMaxHp;
            next.hp += GrowthMaxHp;
            next.phase = RunPhase.Loot;
            return next;
        }

        /// <summary>Take a loot offer: bench first, then the grid. Null if there is no room anywhere.</summary>
        public static (RunState run, ItemRef where)? TakeLoot(RunState run, int index, DefLookup getDef)
        {
            if (run.phase != RunPhase.Loot || index < 0 || index >= run.loot.Count) return null;
            var offer = run.loot[index];
            var placed = Board.AddItem(run.board, ContainerId.Bench, offer.defId, getDef)
                         ?? Board.AddItem(run.board, ContainerId.Grid, offer.defId, getDef);
            if (placed == null) return null;
            var next = run.Clone();
            next.board = placed.State;
            next.loot.Clear();
            next.phase = RunPhase.Map;
            return (next, placed.Ref);
        }

        public static RunState SkipLoot(RunState run)
        {
            if (run.phase != RunPhase.Loot) return run;
            var next = run.Clone();
            next.loot.Clear();
            next.phase = RunPhase.Map;
            next.gold += SkipLootGold;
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
        // Gold, selling, consumables
        // ---------------------------------------------------------------------------

        public static int GoldForWin(EnemyTier tier, int act) => GoldPerWin(tier) + GoldPerAct * (act - 1);

        public static int SellPrice(ItemDef def) => Math.Max(1, def.Price / 2);

        /// <summary>Selling works between fights (map, loot, shop).</summary>
        public static RunState SellItem(RunState run, ItemRef r, DefLookup getDef)
        {
            if (IsOver(run) || run.phase == RunPhase.Grow) return run;
            var item = Board.GetItem(run.board, r);
            if (item == null) return run;
            var next = SetBoard(run, Board.RemoveItem(run.board, r), getDef);
            next.gold += SellPrice(getDef(item.defId));
            return next;
        }

        public static RunState UseConsumable(RunState run, int index, DefLookup getDef)
        {
            if (index < 0 || index >= run.consumables.Count || IsOver(run)) return run;
            var c = Consumables.Get(run.consumables[index]);
            var next = run.Clone();
            next.consumables.RemoveAt(index);
            if (c.Heal > 0) next.hp = Math.Min(MaxHp(run, getDef), run.hp + c.Heal);
            if (c.Buffs != null) next.buffs = Consumables.Merge(run.buffs, c.Buffs);
            return next;
        }

        // ---------------------------------------------------------------------------
        // Shop
        // ---------------------------------------------------------------------------

        public static int HealServiceCost(RunState run) => HealServiceBase + HealServicePerAct * (run.act - 1);

        public static int RerollCost(ShopState shop) => 1 + shop.rerolls;

        private static ShopState StockShop(RunState run, string nodeId, int rerolls, IEnumerable<ItemDef> pool, DefLookup getDef)
        {
            uint seed = Seeds.Derive(run.seed, nodeId, "shop", rerolls);
            int bump = ShopPricePerAct * (run.act - 1);
            var shop = new ShopState { nodeId = nodeId, rerolls = rerolls };
            foreach (var id in Loot.RollGeneralItems(seed, run.act, pool, ShopItemCount))
                shop.items.Add(new ShopItem { defId = id, price = getDef(id).Price + bump });
            var rng = new Rng(Seeds.Derive(seed, "consumables"));
            var ids = Consumables.All.Select(c => c.Id).ToList();
            while (shop.consumables.Count < ShopConsumableCount && ids.Count > 0)
            {
                int k = rng.Int(ids.Count);
                string id = ids[k];
                ids.RemoveAt(k);
                shop.consumables.Add(new ShopConsumable { id = id, price = Consumables.Get(id).Price + bump });
            }
            return shop;
        }

        public static RunState EnterShop(RunState run, MapNode node, IEnumerable<ItemDef> pool, DefLookup getDef)
        {
            if (run.phase != RunPhase.Map || node.type != NodeType.Shop) return run;
            var next = run.Clone();
            next.phase = RunPhase.Shop;
            next.shop = StockShop(run, node.id, 0, pool, getDef);
            return next;
        }

        public static ShopResult BuyItem(RunState run, int index, DefLookup getDef)
        {
            if (!run.HasShop || index < 0 || index >= run.shop.items.Count || run.shop.items[index].sold) return ShopResult.Fail(ShopFailure.Sold);
            var offer = run.shop.items[index];
            if (run.gold < offer.price) return ShopResult.Fail(ShopFailure.Gold);
            var placed = Board.AddItem(run.board, ContainerId.Bench, offer.defId, getDef)
                         ?? Board.AddItem(run.board, ContainerId.Grid, offer.defId, getDef);
            if (placed == null) return ShopResult.Fail(ShopFailure.Room);
            var next = run.Clone();
            next.gold -= offer.price;
            next.board = placed.State;
            next.shop.items[index].sold = true;
            return new ShopResult { Run = next, Ref = placed.Ref };
        }

        public static ShopResult BuyConsumable(RunState run, int index)
        {
            if (!run.HasShop || index < 0 || index >= run.shop.consumables.Count || run.shop.consumables[index].sold) return ShopResult.Fail(ShopFailure.Sold);
            var offer = run.shop.consumables[index];
            if (run.gold < offer.price) return ShopResult.Fail(ShopFailure.Gold);
            if (run.consumables.Count >= MaxConsumables) return ShopResult.Fail(ShopFailure.Full);
            var next = run.Clone();
            next.gold -= offer.price;
            next.consumables.Add(offer.id);
            next.shop.consumables[index].sold = true;
            return new ShopResult { Run = next };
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

        public static ShopResult RerollShop(RunState run, IEnumerable<ItemDef> pool, DefLookup getDef)
        {
            if (!run.HasShop) return ShopResult.Fail(ShopFailure.Sold);
            int cost = RerollCost(run.shop);
            if (run.gold < cost) return ShopResult.Fail(ShopFailure.Gold);
            var restocked = StockShop(run, run.shop.nodeId, run.shop.rerolls + 1, pool, getDef);
            // Only the items are rerolled; consumables and the healer stay as they were.
            restocked.consumables = run.shop.consumables.Select(c => c.Clone()).ToList();
            restocked.healUsed = run.shop.healUsed;
            var next = run.Clone();
            next.gold -= cost;
            next.shop = restocked;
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

        /// <summary>Give up the current run (counts as a death for Renown).</summary>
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
