// Run state machine: map → battle → (grow) → loot → map (or shop / rest) … until death or Lucifer falls.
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

    /// <summary>One row of the Inferno map: which circle it is in, what it offers, and whether winning there grows the grid.</summary>
    public sealed class StepTemplate
    {
        /// <summary>0 = the dark wood, 1–9 = the circles.</summary>
        public int Circle;
        public string Label;
        public NodeType[] Types;
        /// <summary>Beating this row's fight widens the grid by a column (and adds max HP).</summary>
        public bool Grow;
        /// <summary>A merchant here leans its stock towards these tags.</summary>
        public Tag[] Bias = Array.Empty<Tag>();
    }

    public static class Run
    {
        /// <summary>Run save format; 12 since the talent tree grew to 28 slots (2026-12-22), so older saves are dropped.</summary>
        public const int Version = 12;
        /// <summary>Act 1, the Inferno, is the whole game for now; later acts are where the power keeps scaling.</summary>
        public const int Acts = 1;
        /// <summary>Was 100 until 2026-12-22: runs now start with two items instead of three.</summary>
        public const int BaseMaxHp = 120;
        public const int BenchWidth = 4;
        /// <summary>Fraction of max HP healed after every win.</summary>
        public const double PostWinHeal = 0.1;
        public const double RestHeal = 0.3;

        private static StepTemplate Step(int circle, string label, NodeType[] types, bool grow = false, params Tag[] bias) =>
            new StepTemplate { Circle = circle, Label = label, Types = types, Grow = grow, Bias = bias };
        private static readonly NodeType[] F = { NodeType.Fight }, FF = { NodeType.Fight, NodeType.Fight };

        private static readonly NodeType[] FightShopRest = { NodeType.Fight, NodeType.Shop, NodeType.Rest }, EliteOrFight = { NodeType.Elite, NodeType.Fight };
        private static readonly NodeType[] Merchant = { NodeType.Shop };

        /// <summary>
        /// The descent: the dark wood, then the nine circles, in 32 rows (16 until 2026-12-22). A merchant or a choice
        /// of one comes every four to six rows, the last right before Lucifer; the grid grows on leaving Heresy (the
        /// gate of Dis) and after Geryon carries you into the abyss.
        /// </summary>
        public static readonly StepTemplate[] Act1Steps =
        {
            Step(0, "The Dark Wood", FF),
            Step(0, "The Dark Wood · The Three Beasts", FF),
            Step(0, "The Dark Wood · The Barred Hill", FF),
            Step(1, "Acheron & Limbo", FF),
            Step(1, "Limbo · The Shades", F),
            Step(1, "Limbo · The Noble Castle", Merchant, false, Tag.Physical, Tag.Defensive),
            Step(1, "Limbo · The Edge of the Storm", FF),
            Step(2, "Circle II · Lust", F),
            Step(2, "Circle II · The Black Wind", FF),
            Step(3, "Circle III · Gluttony", F),
            Step(3, "Circle III · The Foul Rain", F),
            Step(4, "Circle IV · Greed", FightShopRest, false, Tag.Blunt, Tag.Defensive),
            Step(4, "Circle IV · The Great Weights", F),
            Step(5, "Circle V · Wrath", F),
            Step(5, "Circle V · The Styx", F),
            Step(6, "Circle VI · Heresy", EliteOrFight),
            Step(6, "Circle VI · The Open Tombs", FightShopRest, false, Tag.Fire, Tag.Physical),
            Step(6, "Circle VI · The Gate of Dis", EliteOrFight, true),
            Step(7, "Circle VII · Violence", FF),
            Step(7, "Circle VII · The Wood of Thorns", FF),
            Step(7, "Circle VII · The Burning Sand", FF),
            Step(7, "Circle VII · The Cliff's Edge", Merchant, false, Tag.Piercing, Tag.Ranged),
            Step(7, "Circle VII · The Abyss", new[] { NodeType.Elite }, true),
            Step(8, "Circle VIII · Fraud", FF),
            Step(8, "Circle VIII · The Evil Ditches", FF),
            Step(8, "Circle VIII · The Broken Bridge", Merchant, false, Tag.Nature, Tag.Fire),
            Step(8, "Circle VIII · The Well of Giants", FF),
            Step(9, "Circle IX · Treachery", EliteOrFight),
            Step(9, "Circle IX · Antenora", F),
            Step(9, "Circle IX · Ptolomea", EliteOrFight),
            Step(9, "The Frozen Lake", Merchant, false, Tag.Ice, Tag.Defensive),
            Step(9, "Judecca", new[] { NodeType.Boss }),
        };

        /// <summary>Steps per act: the length of the template.</summary>
        public static readonly int StepsPerAct = Act1Steps.Length;

        /// <summary>The template for a step; later acts (none yet) reuse the deepest row.</summary>
        public static StepTemplate Template(int act, int step) =>
            Act1Steps[Math.Max(0, Math.Min(Act1Steps.Length - 1, act <= 1 ? step : Act1Steps.Length - 1))];
        public static StepTemplate Template(RunState run) => Template(run.act, run.step);

        /// <summary>The circle the run is in (9 for anything past act 1).</summary>
        public static int CircleOf(int act, int step) => act > 1 ? 9 : Template(act, step).Circle;
        public static int CircleOf(RunState run) => CircleOf(run.act, run.step);
        public static string StepLabel(RunState run) => Template(run).Label;

        // ---- difficulty knobs ----
        private static double TierHp(EnemyTier t) => t == EnemyTier.Normal ? 1 : t == EnemyTier.Elite ? 1.3 : 1.5;
        /// <summary>Growing the grid also grows the character: + max HP (and current HP).</summary>
        public const int GrowthMaxHp = 20;
        private const double BossFill = 0.75;
        private const int EnemyHpBase = 20;
        /// <summary>Enemy HP gained per map step after the early rows (was 5 everywhere until 2026-12-22).</summary>
        public const int EnemyHpPerStep = 15;
        /// <summary>The first rows (the Dark Wood and Limbo) grow enemy HP gently, so the opening fights stay fair.</summary>
        public const int EarlyHpRows = 6, EnemyHpPerEarlyStep = 7;

        /// <summary>All of that growth is multiplied by this: how steeply the act gets harder (100 until 2026-12-22).</summary>
        public const int EnemyHpGrowthPct = 115;

        /// <summary>Enemy HP at a step before its tier: 20, +7 per row through the early rows and +15 per row after, times the growth %.</summary>
        public static int BaseEnemyHpAt(int progress) => EnemyHpBase + JsMath.Round(EnemyHpGrowthPct / 100.0 *
            (EnemyHpPerEarlyStep * Math.Min(progress, EarlyHpRows) + EnemyHpPerStep * Math.Max(0, progress - EarlyHpRows)));
        /// <summary>Map enemies deal this much more damage (+20% since 2026-12-22).</summary>
        public const int EnemyDamagePct = 20;
        private const double FillBase = 0.4, FillPerAct = 0.12, FillPerStep = 0.03, FillEliteBonus = 0.1;

        // ---- economy knobs ----
        public const int StartGold = 5;
        private static int GoldPerWin(EnemyTier t) => t == EnemyTier.Normal ? 4 : t == EnemyTier.Elite ? 7 : 10;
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
                List<EnemyDef> ByTier(EnemyTier tier, int circle) =>
                    Enemies.All.Where(e => e.Tier == tier && e.Acts.Contains(act) && (act > 1 || e.Circle == circle)).ToList();
                var usedInAct = new HashSet<string>();
                var usedLastStep = new HashSet<string>();
                for (int step = 0; step < StepsPerAct; step++)
                {
                    var template = Template(act, step);
                    var used = new HashSet<string>();
                    var ms = new MapStep();
                    for (int i = 0; i < template.Types.Length; i++)
                    {
                        var type = template.Types[i];
                        var node = new MapNode { id = $"a{act}s{step}c{i}", type = type };
                        if (type != NodeType.Rest && type != NodeType.Shop)
                        {
                            var tier = type == NodeType.Fight ? EnemyTier.Normal : type == NodeType.Elite ? EnemyTier.Elite : EnemyTier.Boss;
                            // Prefer enemies not yet met this act, then ones from the circle above, then ones not in the
                            // previous row; never repeat within a row. Several circles have a single encounter.
                            var all = ByTier(tier, template.Circle);
                            if (all.Count == 0) throw new InvalidOperationException($"No {tier} enemy for circle {template.Circle}");
                            var near = act > 1 || template.Circle == 0 ? all : all.Concat(ByTier(tier, template.Circle - 1)).ToList();
                            var options = all.Where(e => !used.Contains(e.Id) && !usedInAct.Contains(e.Id)).ToList();
                            if (options.Count == 0) options = near.Where(e => !used.Contains(e.Id) && !usedInAct.Contains(e.Id)).ToList();
                            if (options.Count == 0) options = near.Where(e => !used.Contains(e.Id) && !usedLastStep.Contains(e.Id)).ToList();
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

        /// <summary>A fresh profile's setup: the Pilgrim, no upgrades.</summary>
        public static RunSetup DefaultSetup() => new RunSetup
        {
            Kit = MetaData.Pilgrim.Items,
            BaseMaxHp = BaseMaxHp,
            StartGold = StartGold,
            BenchWidth = BenchWidth,
            GridWidth = 3,
            PostWinHeal = PostWinHeal,
            GoldPerWinBonus = 0,
            ItemPool = null,
        };

        /// <summary>A starting grid: <paramref name="width"/> full columns, then a column with only its top cells open.</summary>
        public static ItemGrid StarterGrid(int width, int extraCells)
        {
            extraCells = Math.Max(0, Math.Min(Board.GridHeight, extraCells));
            var g = new ItemGrid(width + (extraCells > 0 ? 1 : 0), Board.GridHeight);
            if (extraCells > 0) for (int y = extraCells; y < Board.GridHeight; y++) g.closed.Add(width * Board.GridHeight + y);
            return g;
        }

        public static BoardState StarterBoard(RunSetup setup)
        {
            var b = Board.Create(setup.GridWidth, setup.BenchWidth);
            b.bench = new ItemGrid(setup.BenchWidth, setup.BenchHeight);
            b.grid = StarterGrid(setup.GridWidth, setup.ExtraCells);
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
                adventure = setup.Adventure ?? Adventures.Inferno,
                act = 1,
                step = 0,
                hp = setup.BaseMaxHp,
                baseMaxHp = setup.BaseMaxHp,
                board = StarterBoard(setup),
                map = GenerateMap(seed),
                phase = RunPhase.Map,
                gold = setup.StartGold,
                mods = new RunMods { postWinHeal = setup.PostWinHeal, goldPerWinBonus = setup.GoldPerWinBonus, bonusXpPct = setup.BonusXpPct },
                itemPool = setup.ItemPool?.ToList() ?? new List<string>(),
                powerItems = setup.PowerItems?.ToList() ?? new List<string>(),
                talentsOffered = Talents.Roll(seed),
                rerolls = setup.LootRerolls,
                maxRerolls = setup.LootRerolls,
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
            if (fromCount == 2 && toCount == 2) return true; // always free to change lanes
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
            Talents = run.talents,
        };

        public static int MaxHp(RunState run, DefLookup getDef) => Battle.Preview(PlayerFighter(run), getDef).MaxHp;

        /// <summary>How far into the run a step is (0-based over the whole map), for enemy HP and grid fill.</summary>
        private static int Progress(RunState run) => (run.act - 1) * StepsPerAct + run.step;

        /// <summary>Rises steadily through the whole descent, more so in a harder adventure.</summary>
        public static int EnemyHp(RunState run, EnemyTier tier) => ForAdventure(run, JsMath.Round(BaseEnemyHpAt(Progress(run)) * TierHp(tier)));

        /// <summary>The adventure's + % on enemy HP and damage at the run's current step.</summary>
        public static int AdventurePct(RunState run)
        {
            var a = Adventures.Get(run.adventure);
            return a.EnemyPctFirst + JsMath.Round((a.EnemyPctLast - a.EnemyPctFirst) * Math.Min(run.step, StepsPerAct - 1) / (double)(StepsPerAct - 1));
        }

        private static int ForAdventure(RunState run, int hp)
        {
            int pct = AdventurePct(run);
            return pct == 0 ? hp : JsMath.Round(hp * (100 + pct) / 100.0);
        }

        /// <summary>+ % on enemy hits in this run: the map's own bonus times the adventure's.</summary>
        public static int EnemyDamagePctFor(RunState run) =>
            JsMath.Round((100 + EnemyDamagePct) * (100 + AdventurePct(run)) / 100.0) - 100;

        /// <summary>An enemy's HP in a run: its fixed HP if it has one, else the map's scaling.</summary>
        public static int EnemyHp(RunState run, EnemyDef def) => def.Hp > 0 ? ForAdventure(run, def.Hp) : EnemyHp(run, def.Tier);

        /// <summary>What the map's scaling gives an enemy of this tier on the first Act 1 step of its circle (for the editor).</summary>
        public static int ScaledEnemyHp(int circle, EnemyTier tier)
        {
            int step = 0;
            while (step < StepsPerAct - 1 && CircleOf(1, step) < circle) step++;
            return JsMath.Round(BaseEnemyHpAt(step) * TierHp(tier));
        }

        private static double EnemyFill(RunState run, EnemyTier tier)
        {
            if (tier == EnemyTier.Boss) return BossFill;
            double b = FillBase + FillPerAct * (run.act - 1) + FillPerStep * run.step;
            return Math.Min(1, tier == EnemyTier.Elite ? b + FillEliteBonus : b);
        }

        /// <summary>
        /// The grid width an encounter is built for, set by where it is on the map, never by the player's grid: the
        /// dark wood through Heresy are 3 wide, Violence 4, Fraud and Treachery 5. Later acts use the full width.
        /// </summary>
        public static int EnemyWidth(int act, int circle) =>
            act > 1 ? 6 : circle <= 6 ? 3 : circle == 7 ? 4 : 5;
        public static int EnemyWidth(RunState run) => EnemyWidth(run.act, CircleOf(run));

        /// <summary>
        /// The enemy a node will field. Deterministic: previews always match the real fight. A group encounter is one
        /// fighter: its members' grids side by side with an empty column between (so nothing is adjacent across
        /// enemies), and the sum of their HP as one shared pool.
        /// </summary>
        public static FighterInput EnemyFor(RunState run, MapNode node, DefLookup getDef)
        {
            var def = Enemies.Get(node.enemyId);
            var members = def.IsGroup ? def.Members.Select(Enemies.Get).ToArray() : new[] { def };
            var items = new List<PlacedItem>();
            var info = new List<EnemyMember>();
            int x0 = 0, hp = 0;
            for (int m = 0; m < members.Length; m++)
            {
                var grid = MemberGrid(run, node, members[m], m, getDef);
                foreach (var p in grid.items) items.Add(p.At(p.x + x0, p.y));
                info.Add(new EnemyMember { Name = members[m].Name, Body = members[m].Body, X0 = x0, Width = grid.width });
                hp += EnemyHp(run, members[m]);
                x0 += grid.width + 1;
            }
            int width = Math.Max(1, x0 - 1);
            if (def.IsGroup && def.Hp > 0) hp = ForAdventure(run, def.Hp);
            return new FighterInput
            {
                Name = def.Name, Hp = hp, BaseMaxHp = hp, StartFull = true, DamagePct = EnemyDamagePctFor(run),
                Grid = new ItemGrid(width, Board.GridHeight, items), Members = info.ToArray(),
            };
        }

        /// <summary>One enemy's own grid: its handcrafted loadout for the encounter width (else the nearest, wider
        /// first), or generated from its pool when it has none.</summary>
        private static ItemGrid MemberGrid(RunState run, MapNode node, EnemyDef def, int member, DefLookup getDef)
        {
            int width = EnemyWidth(run);
            if (def.Loadouts.Count > 0)
            {
                int w = def.Loadouts.ContainsKey(width) ? width
                    : def.Loadouts.Keys.OrderBy(k => Math.Abs(k - width)).ThenByDescending(k => k).First();
                return new ItemGrid(w, Board.GridHeight, def.Loadouts[w]);
            }
            uint seed = member == 0 ? Seeds.Derive(run.seed, node.id, "enemy", width) : Seeds.Derive(run.seed, node.id, "enemy" + member, width);
            return EnemyGen.Generate(width, seed, def.Pool.Select(id => getDef(id)).ToList(), getDef, def.Name, 1, EnemyFill(run, def.Tier)).Grid;
        }

        /// <summary>Winning a fight on this row widens the grid.</summary>
        private static bool GrowsAt(int act, int step) => Template(act, step).Grow;

        /// <summary>
        /// The run as it will be at a later step, for previewing fights there: act and step moved on, and the grid
        /// widened by every growth on the way (the gate of Dis and the abyss). The current step counts: it hasn't
        /// been fought yet.
        /// </summary>
        public static RunState AsOf(RunState run, int act, int step)
        {
            var at = run.Clone();
            int from = (run.act - 1) * StepsPerAct + run.step, to = (act - 1) * StepsPerAct + step;
            for (int g = from; g < to && g < run.map.Count; g++)
            {
                int a = g / StepsPerAct + 1, s = g % StepsPerAct;
                if (GrowsAt(a, s) && Board.CanGrow(at.board)) at.board = Board.Grow(at.board, false);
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
            next.lastXpBonus = run.mods.bonusXpPct > 0 && new Rng(Seeds.Derive(run.seed, node.id, "xp")).Chance(run.mods.bonusXpPct);
            next.lastXp = XpForWin(def.Tier) + (next.lastXpBonus ? 1 : 0);
            next.xp += next.lastXp;
            next.xpEarned += next.lastXp;

            // Consumables that fired are used up for the rest of the run.
            next.lastConsumed = UsedUp(result);
            if (next.lastConsumed.Count > 0)
            {
                var used = new HashSet<int>(result.Events
                    .Where(e => e.Type == SimEventType.Fire && e.Side == Sides.Player && result.ItemIndex[e.Uid].Def.Consumable)
                    .Select(e => result.ItemIndex[e.Uid].Index));
                next.board.grid.items = next.board.grid.items.Where((p, i) => !used.Contains(i)).ToList();
            }

            int max = result.Final[0].MaxHp;
            double heal = run.mods.postWinHeal + Talents.ForBattle(run.talents).PostWinHealPct / 100.0;
            next.hp = Math.Min(max, Math.Max(1, result.Final[0].Hp) + JsMath.Round(max * heal));
            next.gold += reward;

            if (def.Tier == EnemyTier.Boss && run.act == Acts)
            {
                next.phase = RunPhase.Won;
                return new FightResolution { Player = player, Enemy = enemy, Result = result, Run = next };
            }

            next.loot = Loot.Roll(Seeds.Derive(run.seed, node.id, "loot"), run.act, CircleOf(run), def.Tier, def.Name,
                enemy.Grid.items.Select(i => i.defId), pool, def.ExtraLoot, run.powerItems);
            // Growth is automatic: a new column on the right and more Max HP.
            bool grows = Board.CanGrow(run.board) && (GrowsAt(run.act, run.step) || (node.type == NodeType.Boss && run.act < Acts));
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
            next.rerolls = next.maxRerolls;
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

        public static bool CanRerollLoot(RunState run) => run.phase == RunPhase.Loot && run.rerolls > 0 && run.loot.Count > 0 && FoughtNode(run) != null;

        /// <summary>The fight whose rewards are being chosen (the step has already moved on). Null if there isn't one.</summary>
        private static MapNode FoughtNode(RunState run)
        {
            int prev = (run.act - 1) * StepsPerAct + run.step - 1;
            if (prev < 0 || prev >= run.map.Count) return null;
            var choices = run.map[prev].choices;
            return run.lastChoice >= 0 && run.lastChoice < choices.Count && choices[run.lastChoice].HasEnemy ? choices[run.lastChoice] : null;
        }

        /// <summary>
        /// Spend a reroll on a fresh set of rewards from the same fight. Nothing on offer comes back, except a reward
        /// that fight always gives. Unchanged if there are no rerolls left.
        /// </summary>
        public static RunState RerollLoot(RunState run, DefLookup getDef, IEnumerable<ItemDef> pool)
        {
            if (!CanRerollLoot(run)) return run;
            var node = FoughtNode(run);
            int prev = (run.act - 1) * StepsPerAct + run.step - 1;
            var at = run.Clone();
            at.act = prev / StepsPerAct + 1;
            at.step = prev % StepsPerAct;
            var def = Enemies.Get(node.enemyId);
            var enemy = EnemyFor(at, node, getDef);
            var shown = new HashSet<string>(run.loot.Select(o => o.defId));
            var next = run.Clone();
            next.loot = Loot.Roll(Seeds.Derive(run.seed, node.id, "reroll", run.rerolls), at.act, CircleOf(at), def.Tier, def.Name,
                enemy.Grid.items.Select(i => i.defId).Where(id => !shown.Contains(id)), pool.Where(d => !shown.Contains(d.Id)), def.ExtraLoot, run.powerItems);
            next.rerolls--;
            return next;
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
        // Talents
        // ---------------------------------------------------------------------------

        /// <summary>XP for beating a fight, before any bonus.</summary>
        public static int XpForWin(EnemyTier tier) => tier == EnemyTier.Normal ? 1 : tier == EnemyTier.Elite ? 2 : 3;

        public static Talents.Failure CanLearn(RunState run, string talentId) =>
            IsOver(run) ? Talents.Failure.Unknown : Talents.CanLearn(talentId, run.talentsOffered, run.talents, run.xp);

        /// <summary>Whether there's any talent to learn right now.</summary>
        public static bool AnyTalentAffordable(RunState run) => run.talentsOffered.Any(id => CanLearn(run, id) == Talents.Failure.None);

        /// <summary>Learn a talent for its slot's XP. More HP also gives that HP now, and Extra Tile widens the grid. Unchanged if it can't be learned.</summary>
        public static RunState LearnTalent(RunState run, string talentId)
        {
            if (CanLearn(run, talentId) != Talents.Failure.None) return run;
            var next = run.Clone();
            next.xp -= Talents.SlotOf(talentId).Cost;
            next.talents.Add(talentId);
            var m = Talents.ForBattle(new[] { talentId });
            next.hp += m.MaxHp;
            for (int i = 0; i < m.GridTiles; i++) next.board = Board.OpenTile(next.board);
            return next;
        }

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

        /// <summary>Gold for the merchant's heal; nothing with Free Healing.</summary>
        public static int HealServiceCost(RunState run) => Talents.ForBattle(run.talents).FreeMerchantHeal ? 0 : HealServiceBase + HealServicePerAct * (run.act - 1);

        /// <summary>A merchant's stock is fixed for the visit (no rerolls): the circle's specials, then biased general stock.</summary>
        private static ShopState StockShop(RunState run, string nodeId, IEnumerable<ItemDef> pool, DefLookup getDef)
        {
            uint seed = Seeds.Derive(run.seed, nodeId, "shop", 0);
            int bump = ShopPricePerAct * (run.act - 1);
            var shop = new ShopState { nodeId = nodeId };
            foreach (var id in Loot.RollShopItems(seed, run.act, CircleOf(run), pool, ShopItemCount, Template(run).Bias, run.powerItems))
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
