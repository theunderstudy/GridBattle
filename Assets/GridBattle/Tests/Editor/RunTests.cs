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
        public void Act1HasNoRestOrMerchantBeforeThePreEliteMerchant()
        {
            for (uint seed = 1; seed <= 50; seed++)
            {
                var map = Run.New(seed).map;
                for (int step = 0; step < 4; step++)
                    Assert.IsTrue(map[step].choices.All(c => c.HasEnemy), $"seed {seed} step {step}");
                Assert.AreEqual(NodeType.Shop, map[4].choices.Single().type);
            }
        }

        [Test]
        public void MapLayoutVariesBetweenRuns()
        {
            string Layout(uint seed) => string.Join("|", Run.New(seed).map.Select(s => string.Join(",", s.choices.Select(c => c.enemyId ?? c.type.ToString()))));
            var layouts = Enumerable.Range(1, 20).Select(i => Layout((uint)i)).Distinct().Count();
            Assert.Greater(layouts, 15);
            var rowSizes = Enumerable.Range(1, 20).SelectMany(i => Run.New((uint)i).map.Take(4).Skip(1).Select(s => s.choices.Count)).Distinct().ToList();
            CollectionAssert.IsSubsetOf(new[] { 2, 3 }, rowSizes);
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
        public void AConsumableThatFiresIsUsedUpForTheRestOfTheRun()
        {
            // Just above 40% HP: the first hit drops below it and the Healing Potion fires.
            var run = Winnable(out var node);
            run.hp = 401;
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(0, r.Result.Winner);
            CollectionAssert.AreEqual(new[] { "Healing Potion" }, r.Run.lastConsumed);
            Assert.IsFalse(r.Run.board.grid.items.Any(p => p.defId == "healing_potion"), "used up");
            Assert.AreEqual(3, r.Run.board.grid.items.Count, "the other items stay");
            Assert.IsTrue(run.board.grid.items.Any(p => p.defId == "healing_potion"), "input state must not be mutated");

            // Not triggered (full HP): kept.
            var full = Winnable(out var node2);
            var r2 = Run.ResolveFight(full, node2, Items.Lookup, Items.All, false);
            CollectionAssert.IsEmpty(r2.Run.lastConsumed);
            Assert.IsTrue(r2.Run.board.grid.items.Any(p => p.defId == "healing_potion"));
        }

        [Test]
        public void EnemyHpRisesThroughEveryAct()
        {
            var run = Run.New(3);
            int At(int act, int step, EnemyTier t) { run.act = act; run.step = step; return Run.EnemyHp(run, t); }
            Assert.AreEqual(30, At(1, 0, EnemyTier.Normal));
            Assert.AreEqual(90, At(1, 7, EnemyTier.Boss));
            Assert.AreEqual(65, At(1, 5, EnemyTier.Elite), "elites keep their old HP after the merchant moved ahead of them");
            Assert.AreEqual(65, At(2, 0, EnemyTier.Normal));
            Assert.AreEqual(100, At(3, 0, EnemyTier.Normal));
            Assert.AreEqual(195, At(3, 7, EnemyTier.Boss));
        }

        [Test]
        public void EachActEndsWithMerchantThenElitesThenRestThenBoss()
        {
            var map = Run.New(7).map;
            for (int act = 0; act < Run.Acts; act++)
            {
                var steps = map.Skip(act * Run.StepsPerAct).Take(Run.StepsPerAct).ToList();
                CollectionAssert.AreEqual(new[] { NodeType.Shop }, steps[4].choices.Select(c => c.type));
                CollectionAssert.AreEqual(new[] { NodeType.Elite, NodeType.Elite }, steps[5].choices.Select(c => c.type));
                CollectionAssert.AreEqual(new[] { NodeType.Rest }, steps[6].choices.Select(c => c.type));
                CollectionAssert.AreEqual(new[] { NodeType.Boss }, steps[7].choices.Select(c => c.type));
                // The single merchant reaches either elite, and either elite reaches the rest site.
                Assert.IsTrue(Run.Connected(0, 1, 0, 2) && Run.Connected(0, 1, 1, 2));
                Assert.IsTrue(Run.Connected(0, 2, 0, 1) && Run.Connected(1, 2, 0, 1));
            }
        }

        [Test]
        public void Acts2And3HideTheirThirdEliteAmongTheNormalFights()
        {
            Assert.IsTrue(Enemies.Get("mounted_bandit").Tier == EnemyTier.Elite && Enemies.Get("mounted_bandit").Acts.Contains(2));
            Assert.IsTrue(Enemies.Get("siege_crew").Tier == EnemyTier.Elite && Enemies.Get("siege_crew").Acts.Contains(3));
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 30; seed++)
            {
                var map = Run.New(seed).map;
                for (int act = 1; act <= Run.Acts; act++)
                {
                    var steps = map.Skip((act - 1) * Run.StepsPerAct).Take(Run.StepsPerAct).ToList();
                    var optional = steps.Take(4).SelectMany(s => s.choices).Where(c => c.type == NodeType.Elite).ToList();
                    if (act == 1) { Assert.IsEmpty(optional, "Act 1 has only its two elites"); continue; }
                    Assert.AreEqual(1, optional.Count, $"seed {seed} act {act}: one optional elite");
                    int row = steps.FindIndex(s => s.choices.Contains(optional[0]));
                    Assert.That(row, Is.InRange(1, 3));
                    Assert.That(steps[row].choices.Count, Is.GreaterThanOrEqualTo(2), "it is an option, not forced");
                    // The forced elite row offers the other two.
                    var forced = steps[5].choices.Select(c => c.enemyId).ToList();
                    CollectionAssert.DoesNotContain(forced, optional[0].enemyId);
                    Assert.AreEqual(2, forced.Distinct().Count());
                    seen.Add(optional[0].enemyId);
                }
            }
            Assert.That(seen, Has.Member("mounted_bandit").And.Member("siege_crew"), "any of the three can be the optional one");
        }

        [Test]
        public void EnemiesStartAtFullHpIncludingItemBonusesButThePlayerDoesNot()
        {
            var grid = new ItemGrid(3, 3, new[] { new PlacedItem("amulet_of_vigor", 0, 0) });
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
        public void GoldPerWinIsCutByAboutAThird()
        {
            Assert.AreEqual(3, Run.GoldForWin(EnemyTier.Normal, 1));
            Assert.AreEqual(5, Run.GoldForWin(EnemyTier.Elite, 1));
            Assert.AreEqual(7, Run.GoldForWin(EnemyTier.Boss, 1));
            Assert.AreEqual(5, Run.GoldForWin(EnemyTier.Normal, 3));
            Assert.AreEqual(9, Run.GoldForWin(EnemyTier.Boss, 3));
        }

        [Test]
        public void WinCarriesHpHealsAdvancesAndOffersLoot()
        {
            var run = Winnable(out var node);
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(0, r.Result.Winner);
            Assert.AreEqual(RunPhase.Loot, r.Run.phase);
            Assert.AreEqual(Loot.Offers, r.Run.loot.Count);
            Assert.AreEqual(2, Loot.Offers, "two rewards to choose from");
            Assert.AreEqual(1, r.Run.step);
            Assert.AreEqual(1, r.Run.stats.fightsWon);
            int taken = 1000 - Math.Max(1, r.Result.Final[0].Hp);
            Assert.AreEqual(1000 - taken, r.Run.hp, "no heal after a win without Field Medic");
            Assert.AreEqual(1000, run.hp, "input state must not be mutated");

            // With Field Medic's post-win heal (10% here) the win heals.
            var medic = run.Clone();
            medic.mods.postWinHeal = 0.1;
            var healed = Run.ResolveFight(medic, node, Items.Lookup, Items.All, false);
            Assert.AreEqual(Math.Min(1000, 1000 - taken + 100), healed.Run.hp);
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
            after.loot[0] = new LootOffer { defId = "lucky_charm" };
            after.board.grid.items.RemoveAll(p => p.defId == "healing_potion");
            var t = Run.TakeLoot(after, 0, Items.Lookup).Value;
            Assert.AreEqual(RunPhase.Map, t.run.phase);
            Assert.AreEqual(ContainerId.Grid, t.where.Container);
            Assert.AreEqual("lucky_charm", t.run.board.grid.items[t.where.Index].defId);
        }

        [Test]
        public void TakingLootFallsBackToBenchWhenGridIsFull()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            after.loot[0] = new LootOffer { defId = "dagger" };
            var t = Run.TakeLoot(after, 0, Items.Lookup).Value;
            Assert.AreEqual(ContainerId.Bench, t.where.Container);
            Assert.AreEqual("dagger", t.run.board.bench.items[t.where.Index].defId);
        }

        [Test]
        public void DroppingLootPlacesItWhereDropped()
        {
            var run = Winnable(out var node);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            after.loot[0] = new LootOffer { defId = "dagger" };
            Assert.IsNull(Run.TakeLootAt(after, 0, ContainerId.Grid, 0, 0, Items.Lookup), "occupied by the greataxe");
            var t = Run.TakeLootAt(after, 0, ContainerId.Bench, 2, 1, Items.Lookup).Value;
            var placed = t.run.board.bench.items[t.where.Index];
            Assert.AreEqual(("dagger", 2, 1), (placed.defId, placed.x, placed.y));
        }

        [Test]
        public void BeatingAnEnemyThatCarriesMaterialsAddsThemToTheRun()
        {
            var run = Winnable(out var node);
            node.enemyId = "old_tree";
            run.materials = Materials.Of(2, 0);
            var after = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
            Assert.AreEqual(RunPhase.Loot, after.phase);
            var rolled = Materials.Roll(Seeds.Derive(run.seed, node.id, "materials"), "old_tree", EnemyTier.Normal, 1);
            CollectionAssert.AreEqual(rolled, after.lastMaterials);
            CollectionAssert.AreEqual(Materials.Add(Materials.Of(2, 0), rolled), after.materials);
            Assert.AreEqual(0, Materials.Get(after.lastMaterials, Material.Metal), "trees never drop metal");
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
        public void WinningAct1EliteGrowsGrid()
        {
            var run = Winnable(out _);
            run.step = 5;
            var node = Run.CurrentStep(run).choices[0];
            Assert.AreEqual(NodeType.Elite, node.type);
            var r = Run.ResolveFight(run, node, Items.Lookup, Items.All, false);
            Assert.IsTrue(r.Grew);
            Assert.AreEqual(RunPhase.Loot, r.Run.phase);
            Assert.AreEqual(4, r.Run.board.grid.width);
            Assert.AreEqual(run.baseMaxHp + Run.GrowthMaxHp, r.Run.baseMaxHp);
            // Grows to the right: existing items keep their columns.
            Assert.AreEqual(run.board.grid.items[0].x, r.Run.board.grid.items[0].x);
        }

        [Test]
        public void RestHealsThirtyPercentCapped()
        {
            var run = Run.New(1);
            run.hp = 50;
            run.step = 2;
            Assert.AreEqual(88, Run.Rest(run, Items.Lookup).hp, "30% of 125 Max HP, rounded");
            Assert.AreEqual(3, Run.Rest(run, Items.Lookup).step);
            run.hp = Run.BaseMaxHp - 5;
            Assert.AreEqual(Run.BaseMaxHp, Run.Rest(run, Items.Lookup).hp);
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
            run.step = 4; // guaranteed shop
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
            Assert.AreEqual(5, left.step);
        }

        [Test]
        public void LaterFightsArePreviewedAtTheGridWidthYoullHaveThen()
        {
            var run = Run.New(5);
            Assert.AreEqual(3, Run.AsOf(run, 1, 5).board.grid.width, "Act 1 elite: not grown yet");
            Assert.AreEqual(4, Run.AsOf(run, 1, 7).board.grid.width, "Act 1 boss: after the elite");
            Assert.AreEqual(5, Run.AsOf(run, 2, 0).board.grid.width);
            Assert.AreEqual(6, Run.AsOf(run, 3, 3).board.grid.width);
            var node = run.map[Run.StepsPerAct].choices[0];
            var enemy = Run.EnemyFor(Run.AsOf(run, 2, 0), node, Items.Lookup);
            CollectionAssert.AreEqual(Enemies.Get(node.enemyId).Loadouts[5].Select(p => p.defId), enemy.Grid.items.Select(p => p.defId), "handcrafted loadout");
        }

        [Test]
        public void EnemiesUseTheirHandcraftedLoadoutWhateverThePlayersGrid()
        {
            var run = Run.New(5);
            var node = run.map[0].choices[0];
            var normal = Run.EnemyFor(run, node, Items.Lookup);
            run.board = Board.Grow(Board.Grow(run.board, false), false); // e.g. Broad Shoulders, then a growth
            var wide = Run.EnemyFor(run, node, Items.Lookup);
            Assert.AreEqual(3, wide.Grid.width);
            CollectionAssert.AreEqual(normal.Grid.items.Select(p => p.defId), wide.Grid.items.Select(p => p.defId));
            CollectionAssert.AreEqual(Enemies.Get(node.enemyId).Loadouts[3].Select(p => p.defId), wide.Grid.items.Select(p => p.defId));
            Assert.AreEqual(4, Run.EnemyWidth(1, EnemyTier.Boss));
            Assert.AreEqual(5, Run.EnemyWidth(2, EnemyTier.Elite));
            Assert.AreEqual(6, Run.EnemyWidth(3, EnemyTier.Normal));
        }
    }
}
