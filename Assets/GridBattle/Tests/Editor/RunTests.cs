using System;
using System.Linq;
using System.Collections.Generic;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class RunTests
    {
        private static RunState Winnable(out MapNode node)
        {
            var run = Run.New(11);
            run.board.grid = new ItemGrid(3, 3, new[]
            {
                new PlacedItem("chirons_longbow", 0, 0), new PlacedItem("infernal_gale", 2, 0),
                new PlacedItem("whetstone", 2, 1), new PlacedItem("beatrices_veil", 0, 2),
            });
            run.hp = 1000;
            run.baseMaxHp = 1000;
            node = Run.CurrentStep(run).choices[0];
            return run;
        }

        private static int StepOf(NodeType type, int nth = 0) =>
            Enumerable.Range(0, Run.StepsPerAct).Where(s => Run.Act1Steps[s].Types.Contains(type)).Skip(nth).First();

        [Test]
        public void TheMapIsOneActThatDescendsToLucifer()
        {
            var run = Run.New(5);
            Assert.AreEqual(1, Run.Acts);
            Assert.AreEqual(Run.StepsPerAct, run.map.Count);
            var last = run.map[run.map.Count - 1];
            Assert.AreEqual(1, last.choices.Count);
            Assert.AreEqual(NodeType.Boss, last.choices[0].type);
            Assert.AreEqual("lucifer", last.choices[0].enemyId);
            for (int s = 0; s < Run.StepsPerAct; s++)
            {
                CollectionAssert.AreEqual(Run.Act1Steps[s].Types, run.map[s].choices.Select(c => c.type), $"step {s}");
                foreach (var n in run.map[s].choices.Where(c => c.HasEnemy))
                    Assert.AreEqual(Run.Act1Steps[s].Circle, Enemies.Get(n.enemyId).Circle, $"{n.enemyId} at step {s}");
            }
        }

        [Test]
        public void NoEnemyAppearsTwiceInARun()
        {
            for (uint seed = 1; seed <= 60; seed++)
                CollectionAssert.AllItemsAreUnique(Run.New(seed).map.SelectMany(s => s.choices).Where(c => c.HasEnemy).Select(c => c.enemyId), $"seed {seed}");
        }

        [Test]
        public void MerchantsAreSpreadThroughTheDescentAndTheLastIsBeforeLucifer()
        {
            var labels = Run.Act1Steps.Where(t => t.Types.Contains(NodeType.Shop)).Select(t => t.Label).ToList();
            CollectionAssert.AreEqual(new[] { "Limbo · The Noble Castle", "Circle IV · Greed", "Circle VI · The Open Tombs", "Circle VII · The Cliff's Edge", "Circle VIII · The Broken Bridge", "The Frozen Lake" }, labels);
            Assert.IsTrue(Run.Act1Steps[StepOf(NodeType.Rest)].Types.Contains(NodeType.Shop), "Greed offers a rest beside its merchant");
            Assert.AreEqual(Run.StepsPerAct - 2, StepOf(NodeType.Shop, 5), "the last merchant is the step before Lucifer");
            Assert.AreEqual(0, Run.CircleOf(1, 0));
            Assert.AreEqual(9, Run.CircleOf(1, Run.StepsPerAct - 1));
        }

        [Test]
        public void TheDarkWoodOpensWithTwoOfItsSixEnemies()
        {
            var beasts = new[] { "leopard", "lion", "she_wolf", "wild_boar", "poacher", "lost_pilgrim" };
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 30; seed++)
            {
                var first = Run.New(seed).map[0];
                Assert.AreEqual(2, first.choices.Count);
                foreach (var c in first.choices) { CollectionAssert.Contains(beasts, c.enemyId); seen.Add(c.enemyId); }
                Assert.AreNotEqual(first.choices[0].enemyId, first.choices[1].enemyId);
            }
            Assert.AreEqual(6, seen.Count, "every one turns up");
        }

        [Test]
        public void MapEnemiesVaryBetweenRuns()
        {
            string Layout(uint seed) => string.Join("|", Run.New(seed).map.Select(s => string.Join(",", s.choices.Select(c => c.enemyId ?? c.type.ToString()))));
            var layouts = Enumerable.Range(1, 20).Select(i => Layout((uint)i)).Distinct().Count();
            Assert.Greater(layouts, 10);
        }

        [Test]
        public void FightChoicesInAStepAreDifferentEnemies()
        {
            for (uint seed = 1; seed <= 30; seed++)
                foreach (var s in Run.New(seed).map)
                {
                    var ids = s.choices.Where(c => c.HasEnemy).Select(c => c.enemyId).ToList();
                    Assert.AreEqual(ids.Count, ids.Distinct().Count());
                }
        }

        [Test]
        public void EnemyPreviewIsDeterministicAndMatchesWidth()
        {
            var run = Run.New(3);
            var node = Run.CurrentStep(run).choices[0];
            var a = Run.EnemyFor(run, node, Items.Lookup);
            var b = Run.EnemyFor(run, node, Items.Lookup);
            Assert.AreEqual(3, a.Grid.width);
            CollectionAssert.AreEqual(a.Grid.items.Select(i => (i.defId, i.x, i.y)), b.Grid.items.Select(i => (i.defId, i.x, i.y)));
            Assert.IsTrue(GridMath.IsValid(a.Grid, Items.Lookup));
        }

        [Test]
        public void EnemyHpRisesThroughTheDescent()
        {
            var run = Run.New(3);
            int At(int step, EnemyTier t) { run.act = 1; run.step = step; return Run.EnemyHp(run, t); }
            Assert.AreEqual(20, At(0, EnemyTier.Normal));
            Assert.AreEqual(28, At(1, EnemyTier.Normal), "+7 per row early, ×1.15");
            Assert.AreEqual(60, At(5, EnemyTier.Normal), "20 + 35 × 1.15");
            Assert.AreEqual(86, At(7, EnemyTier.Normal), "Lust: 20 + 57 × 1.15");
            Assert.AreEqual(291, At(15, EnemyTier.Elite), "the Furies at Heresy: (20 + 177 × 1.15) × 1.3, rounded");
            Assert.AreEqual(32, Run.StepsPerAct);
            Assert.AreEqual(750, At(Run.StepsPerAct - 1, EnemyTier.Boss), "Lucifer: (20 + 417 × 1.15) × 1.5, rounded");
        }

        [Test]
        public void EnemiesStartAtFullHpIncludingItemBonusesButThePlayerDoesNot()
        {
            var grid = new ItemGrid(3, 3, new[] { new PlacedItem("she_wolf_hide", 0, 0) });
            var enemy = new FighterInput { Name = "E", Hp = 50, BaseMaxHp = 50, StartFull = true, Grid = grid };
            var player = new FighterInput { Name = "P", Hp = 50, BaseMaxHp = 50, Grid = grid };
            var b = new Battle(player, enemy, new BattleOptions { Seed = 1, GetDef = Items.Lookup });
            Assert.AreEqual(70, b.Fighters[1].Hp, "enemy: full 50 + 20");
            Assert.AreEqual(70, b.Fighters[1].MaxHp);
            Assert.AreEqual(50, b.Fighters[0].Hp, "player keeps the HP it carried in");

            // Every map enemy starts full.
            var run = Run.New(3);
            var node = Run.CurrentStep(run).choices[0];
            Assert.IsTrue(Run.EnemyFor(run, node, Items.Lookup).StartFull);
        }

        [Test]
        public void GoldPerWinScalesWithTier()
        {
            Assert.AreEqual(4, Run.GoldForWin(EnemyTier.Normal, 1));
            Assert.AreEqual(7, Run.GoldForWin(EnemyTier.Elite, 1));
            Assert.AreEqual(10, Run.GoldForWin(EnemyTier.Boss, 1));
            Assert.AreEqual(5, Run.GoldForWin(EnemyTier.Normal, 2));
        }

        [Test]
        public void WinCarriesHpHealsAdvancesAndOffersLoot()
        {
            var run = Winnable(out var node);
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(0, r.Result.Winner);
            Assert.AreEqual(RunPhase.Loot, r.Run.phase);
            Assert.AreEqual(Loot.Offers, r.Run.loot.Count);
            Assert.AreEqual(3, Loot.Offers, "three rewards to choose from");
            Assert.AreEqual(1, r.Run.step);
            Assert.AreEqual(1, r.Run.stats.fightsWon);
            int taken = 1000 - Math.Max(1, r.Result.Final[0].Hp);
            Assert.AreEqual(Math.Min(1000, 1000 - taken + 100), r.Run.hp, "a win heals 10% of max HP");
            Assert.AreEqual(1000, run.hp, "input state must not be mutated");
            Assert.AreEqual(Run.StartGold + Run.GoldForWin(EnemyTier.Normal, 1), r.Run.gold);
        }

        [Test]
        public void LossEndsRun()
        {
            var run = Run.New(2);
            run.hp = 1;
            run.board.grid.items.Clear();
            var r = Run.ResolveFight(run, Run.CurrentStep(run).choices[0], Items.Lookup, Items.All, false);
            Assert.AreEqual(RunPhase.Dead, r.Run.phase);
            Assert.IsTrue(Run.IsOver(r.Run));
            Assert.IsNotEmpty(r.Run.killedBy);
        }

        [Test]
        public void TakingLootFillsTheGridFirst()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            after.loot[0] = new LootOffer { defId = "centurion_helm" };
            var t = Run.TakeLoot(after, 0, Items.Lookup).Value;
            Assert.AreEqual(RunPhase.Map, t.run.phase);
            Assert.AreEqual(ContainerId.Grid, t.where.Container);
            Assert.AreEqual("centurion_helm", t.run.board.grid.items[t.where.Index].defId);
        }

        [Test]
        public void TakingLootFallsBackToBenchWhenGridIsFull()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            after.loot[0] = new LootOffer { defId = "legion_gladius" };
            var t = Run.TakeLoot(after, 0, Items.Lookup).Value;
            Assert.AreEqual(ContainerId.Bench, t.where.Container);
            Assert.AreEqual("legion_gladius", t.run.board.bench.items[t.where.Index].defId);
        }

        [Test]
        public void DroppingLootPlacesItWhereDropped()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            after.loot[0] = new LootOffer { defId = "leopard_claw" };
            Assert.IsNull(Run.TakeLootAt(after, 0, ContainerId.Grid, 0, 0, Items.Lookup), "occupied by the longbow");
            var t = Run.TakeLootAt(after, 0, ContainerId.Bench, 2, 1, Items.Lookup).Value;
            var placed = t.run.board.bench.items[t.where.Index];
            Assert.AreEqual(("leopard_claw", 2, 1), (placed.defId, placed.x, placed.y));
        }

        [Test]
        public void PassingLootGivesNoGold()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            var passed = Run.PassLoot(after);
            Assert.AreEqual(RunPhase.Map, passed.phase);
            Assert.AreEqual(after.gold, passed.gold);
            Assert.IsEmpty(passed.loot);
        }

        [Test]
        public void BeatingHeresyGrowsTheGrid()
        {
            var run = Winnable(out _);
            run.step = StepOf(NodeType.Elite, 1);
            Assert.AreEqual("Circle VI · The Gate of Dis", Run.StepLabel(run));
            var node = Run.CurrentStep(run).choices[1];
            Assert.AreEqual(NodeType.Fight, node.type, "the normal fight grows the grid just as the elite does");
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(0, r.Result.Winner, "the Heretic should fall to a 1000 HP longbow");
            Assert.IsTrue(r.Grew);
            Assert.AreEqual(RunPhase.Loot, r.Run.phase);
            Assert.AreEqual(4, r.Run.board.grid.width);
            Assert.AreEqual(run.baseMaxHp + Run.GrowthMaxHp, r.Run.baseMaxHp);
            // Grows to the right: existing items keep their columns.
            Assert.AreEqual(run.board.grid.items[0].x, r.Run.board.grid.items[0].x);
            // A fight that isn't on a growth row doesn't grow.
            var plain = Winnable(out var first);
            Assert.IsFalse(Run.ResolveFight(plain, first, Items.Lookup, Items.All, false).Grew);
        }

        [Test]
        public void RestHealsThirtyPercentCapped()
        {
            var run = Run.New(1);
            run.hp = 50;
            run.step = StepOf(NodeType.Rest);
            Assert.AreEqual(50 + 36, Run.Rest(run, Items.Lookup).hp, "30% of 120 Max HP");
            Assert.AreEqual(run.step + 1, Run.Rest(run, Items.Lookup).step);
            run.hp = Run.BaseMaxHp - 5;
            Assert.AreEqual(Run.BaseMaxHp, Run.Rest(run, Items.Lookup).hp, "capped at Max HP");
        }

        [Test]
        public void BotPlaysRunsToCompletion()
        {
            for (uint seed = 1; seed <= 25; seed++)
            {
                var end = H.PlayBot(seed);
                Assert.IsTrue(Run.IsOver(end));
                Assert.IsTrue(GridMath.IsValid(end.board.grid, Items.Lookup));
            }
        }

        [Test]
        public void ShopBuySellAndLeave()
        {
            var run = Run.New(9);
            run.gold = 100;
            run.step = StepOf(NodeType.Shop);
            var node = Run.CurrentStep(run).choices[0];
            var shop = Run.EnterShop(run, node, Items.All, Items.Lookup);
            Assert.AreEqual(RunPhase.Shop, shop.phase);
            Assert.AreEqual(Run.ShopItemCount, shop.shop.items.Count);
            var bought = Run.BuyItem(shop, 0, Items.Lookup);
            Assert.IsTrue(bought.Ok);
            Assert.AreEqual(100 - shop.shop.items[0].price, bought.Run.gold);
            Assert.AreEqual(ShopFailure.Sold, Run.BuyItem(bought.Run, 0, Items.Lookup).Error);
            var sold = Run.SellItem(bought.Run, bought.Ref.Value, Items.Lookup);
            Assert.Greater(sold.gold, bought.Run.gold);
            var left = Run.LeaveShop(sold);
            Assert.AreEqual(RunPhase.Map, left.phase);
            Assert.AreEqual(run.step + 1, left.step);
        }

        [Test]
        public void TheLimboMerchantAlwaysSellsTheLightOfTheNobleCastle()
        {
            for (uint seed = 1; seed <= 10; seed++)
            {
                var run = Run.New(seed);
                run.step = StepOf(NodeType.Shop);
                var shop = Run.EnterShop(run, Run.CurrentStep(run).choices[0], Items.All, Items.Lookup).shop;
                Assert.AreEqual("light_of_the_noble_castle", shop.items[0].defId, $"seed {seed}");
                CollectionAssert.AllItemsAreUnique(shop.items.Select(i => i.defId));
                foreach (var i in shop.items.Skip(1)) Assert.LessOrEqual(Items.Get(i.defId).MinCircle, 2, $"seed {seed}: {i.defId} is too deep for Limbo's band");
                // The Greed merchant doesn't sell Limbo's special.
                var greed = Run.New(seed);
                greed.step = StepOf(NodeType.Shop, 1);
                var shop2 = Run.EnterShop(greed, Run.CurrentStep(greed).choices.First(c => c.type == NodeType.Shop), Items.All, Items.Lookup).shop;
                Assert.IsFalse(shop2.items.Any(i => i.defId == "light_of_the_noble_castle"), $"seed {seed}");
                Assert.IsFalse(shop2.items.Any(i => Items.Get(i.defId).IsExclusive), $"seed {seed}: exclusives aren't sold");
            }
        }

        [Test]
        public void LaterFightsArePreviewedAtTheGridWidthYoullHaveThen()
        {
            var run = Run.New(5);
            int heresy = StepOf(NodeType.Elite, 1), abyss = StepOf(NodeType.Elite, 2);
            Assert.AreEqual(3, Run.AsOf(run, 1, heresy).board.grid.width, "the gate of Dis: not grown yet");
            Assert.AreEqual(4, Run.AsOf(run, 1, heresy + 1).board.grid.width, "Violence: after the gate of Dis");
            Assert.AreEqual(4, Run.AsOf(run, 1, abyss).board.grid.width);
            Assert.AreEqual(5, Run.AsOf(run, 1, abyss + 1).board.grid.width, "Fraud: after Geryon");
            Assert.AreEqual(5, Run.AsOf(run, 1, Run.StepsPerAct - 1).board.grid.width);
            var node = run.map[abyss + 1].choices[0];
            var enemy = Run.EnemyFor(Run.AsOf(run, 1, abyss + 1), node, Items.Lookup);
            CollectionAssert.AreEqual(Enemies.Get(node.enemyId).Loadouts[5].Select(p => p.defId), enemy.Grid.items.Select(p => p.defId), "handcrafted loadout");
        }

        [Test]
        public void EnemiesUseTheirHandcraftedLoadoutWhateverThePlayersGrid()
        {
            var run = Run.New(5);
            var node = run.map[0].choices[0];
            var normal = Run.EnemyFor(run, node, Items.Lookup);
            run.board = Board.Grow(Board.Grow(run.board, false), false);
            var wide = Run.EnemyFor(run, node, Items.Lookup);
            Assert.AreEqual(3, wide.Grid.width);
            CollectionAssert.AreEqual(normal.Grid.items.Select(p => p.defId), wide.Grid.items.Select(p => p.defId));
            CollectionAssert.AreEqual(Enemies.Get(node.enemyId).Loadouts[3].Select(p => p.defId), wide.Grid.items.Select(p => p.defId));
            Assert.AreEqual(3, Run.EnemyWidth(1, 6));
            Assert.AreEqual(4, Run.EnemyWidth(1, 7));
            Assert.AreEqual(5, Run.EnemyWidth(1, 8));
            Assert.AreEqual(5, Run.EnemyWidth(1, 9));
        }

        [Test]
        public void BeatingLuciferWinsTheRun()
        {
            var run = Run.New(4);
            run.step = Run.StepsPerAct - 1;
            run.board = Board.Grow(Board.Grow(run.board, false), false);
            run.board.grid = new ItemGrid(5, 3, new[] { new PlacedItem("giants_cudgel", 0, 0), new PlacedItem("giants_cudgel", 2, 0) });
            run.hp = 5000;
            run.baseMaxHp = 5000;
            var node = Run.CurrentStep(run).choices[0];
            Assert.AreEqual("lucifer", node.enemyId);
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(0, r.Result.Winner);
            Assert.AreEqual(RunPhase.Won, r.Run.phase);
            Assert.AreEqual(1, r.Run.stats.bossesWon);
        }
    }
}
