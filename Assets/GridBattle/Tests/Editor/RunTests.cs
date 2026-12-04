using System;
using System.Linq;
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
                new PlacedItem("greataxe", 0, 0), new PlacedItem("ring_of_haste", 2, 0),
                new PlacedItem("whetstone", 2, 1), new PlacedItem("healing_potion", 2, 2),
            });
            run.hp = 1000;
            run.baseMaxHp = 1000;
            node = Run.CurrentStep(run).choices[0];
            return run;
        }

        [Test]
        public void MapHasThreeActsOfSevenStepsEndingInBoss()
        {
            var run = Run.New(5);
            Assert.AreEqual(Run.Acts * Run.StepsPerAct, run.map.Count);
            for (int a = 0; a < Run.Acts; a++)
            {
                var last = run.map[a * Run.StepsPerAct + Run.StepsPerAct - 1];
                Assert.AreEqual(1, last.choices.Count);
                Assert.AreEqual(NodeType.Boss, last.choices[0].type);
                for (int s = 0; s < Run.StepsPerAct; s++)
                    foreach (var n in run.map[a * Run.StepsPerAct + s].choices.Where(c => c.HasEnemy))
                        CollectionAssert.Contains(Enemies.Get(n.enemyId).Acts, a + 1);
            }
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
        public void WinCarriesHpHealsAdvancesAndOffersLoot()
        {
            var run = Winnable(out var node);
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(0, r.Result.Winner);
            Assert.AreEqual(RunPhase.Loot, r.Run.phase);
            Assert.AreEqual(3, r.Run.loot.Count);
            Assert.AreEqual(1, r.Run.step);
            Assert.AreEqual(1, r.Run.stats.fightsWon);
            int taken = 1000 - Math.Max(1, r.Result.Final[0].Hp);
            Assert.AreEqual(Math.Min(1000, 1000 - taken + 100), r.Run.hp);
            Assert.AreEqual(1000, run.hp, "input state must not be mutated");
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
        public void TakingLootPutsItOnBench()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            var t = Run.TakeLoot(after, 0, Items.Lookup).Value;
            Assert.AreEqual(RunPhase.Map, t.run.phase);
            Assert.AreEqual(ContainerId.Bench, t.where.Container);
            Assert.AreEqual(after.loot[0].defId, t.run.board.bench.items[t.where.Index].defId);
        }

        [Test]
        public void WinningAct1EliteGrowsGrid()
        {
            var run = Winnable(out _);
            run.step = 4;
            var node = Run.CurrentStep(run).choices[0];
            Assert.AreEqual(NodeType.Elite, node.type);
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(RunPhase.Grow, r.Run.phase);
            var grown = Run.ChooseGrowth(r.Run, true);
            Assert.AreEqual(4, grown.board.grid.width);
            Assert.AreEqual(RunPhase.Loot, grown.phase);
        }

        [Test]
        public void RestHealsThirtyPercentCapped()
        {
            var run = Run.New(1);
            run.hp = 50;
            run.step = 2;
            Assert.AreEqual(80, Run.Rest(run, Items.Lookup).hp);
            Assert.AreEqual(3, Run.Rest(run, Items.Lookup).step);
            run.hp = 95;
            Assert.AreEqual(100, Run.Rest(run, Items.Lookup).hp);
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
        public void ShopBuySellRerollAndLeave()
        {
            var run = Run.New(9);
            run.gold = 100;
            run.step = 5; // guaranteed shop
            var node = Run.CurrentStep(run).choices[0];
            var shop = Run.EnterShop(run, node, Items.All, Items.Lookup);
            Assert.AreEqual(RunPhase.Shop, shop.phase);
            Assert.AreEqual(Run.ShopItemCount, shop.shop.items.Count);
            var bought = Run.BuyItem(shop, 0, Items.Lookup);
            Assert.IsTrue(bought.Ok);
            Assert.AreEqual(100 - shop.shop.items[0].price, bought.Run.gold);
            Assert.AreEqual(ShopFailure.Sold, Run.BuyItem(bought.Run, 0, Items.Lookup).Error);
            var rerolled = Run.RerollShop(bought.Run, Items.All, Items.Lookup);
            Assert.IsTrue(rerolled.Ok);
            Assert.AreEqual(1, rerolled.Run.shop.rerolls);
            var sold = Run.SellItem(rerolled.Run, bought.Ref.Value, Items.Lookup);
            Assert.Greater(sold.gold, rerolled.Run.gold);
            var left = Run.LeaveShop(sold);
            Assert.AreEqual(RunPhase.Map, left.phase);
            Assert.AreEqual(6, left.step);
        }

        [Test]
        public void ConsumablesHealAndBuff()
        {
            var run = Run.New(1);
            run.hp = 40;
            run.consumables.Add("healing_draught");
            run.consumables.Add("whetting_oil");
            var healed = Run.UseConsumable(run, 0, Items.Lookup);
            Assert.AreEqual(70, healed.hp);
            var buffed = Run.UseConsumable(healed, 0, Items.Lookup);
            Assert.AreEqual(3, buffed.buffs.weaponDamage);
            Assert.IsEmpty(buffed.consumables);
        }
    }
}
