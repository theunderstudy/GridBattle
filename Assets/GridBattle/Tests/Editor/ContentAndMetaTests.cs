using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class ContentTests
    {
        private static readonly string[] Kit = { "pilgrims_staff", "pilgrims_buckler", "rags" };

        [Test]
        public void OnlyThePilgrimsKitIsOwned()
        {
            var m = Meta.New();
            CollectionAssert.AreEquivalent(Kit, Meta.Owned(m));
            CollectionAssert.AreEquivalent(Kit, Meta.Layout(m).grid.items.Concat(Meta.Layout(m).bench.items).Select(p => p.defId));
            Assert.AreEqual(Items.All.Length, Meta.RunSetup(m, Items.All).ItemPool.Count, "nothing is held out of the loot pool");
        }

        [Test]
        public void ItemDefinitionsAreValid() => CollectionAssert.IsEmpty(GridMath.ValidateItemDefs(Items.All));

        [Test]
        public void ThereAreFiftyNineInfernoItemsWithUniqueIds()
        {
            Assert.AreEqual(59, Items.All.Length);
            CollectionAssert.AllItemsAreUnique(Items.All.Select(i => i.Id));
            Assert.AreEqual(0, Items.All.Count(d => d.Consumable), "no consumables in the Inferno set yet");
        }

        [Test]
        public void EnemyLoadoutsAreValidAndUseRealItems()
        {
            foreach (var e in Enemies.All)
            {
                foreach (var id in e.Pool) Assert.IsTrue(Items.Exists(id), $"{e.Id} pool: {id}");
                foreach (var id in e.ExtraLoot) Assert.IsTrue(Items.Exists(id), $"{e.Id} extra loot: {id}");
                if (e.IsGroup)
                {
                    // A group is made of single enemies; their own loadouts are checked on their own.
                    foreach (var m in e.Members) Assert.IsFalse(Enemies.Get(m).IsGroup, $"{e.Id}: member {m} is itself a group");
                    continue;
                }
                Assert.IsNotEmpty(e.Loadouts, $"{e.Id} is not handcrafted");
                foreach (var kv in e.Loadouts)
                {
                    var g = new ItemGrid(kv.Key, 3, kv.Value);
                    CollectionAssert.IsEmpty(GridMath.ValidateGrid(g, Items.Lookup), e.Id);
                    Assert.IsTrue(kv.Value.Any(p => Items.Get(p.defId).DealsDamage), $"{e.Id} has nothing that deals damage");
                }
            }
        }

        [Test]
        public void TheInfernoIsHandcraftedAtTheWidthEachCircleIsFoughtAt()
        {
            Assert.AreEqual(43, Enemies.All.Count(e => !e.IsGroup));
            foreach (var e in Enemies.All.Where(e => !e.IsGroup))
                Assert.IsTrue(e.Loadouts.ContainsKey(Run.EnemyWidth(1, e.Circle)), $"{e.Id} has no {Run.EnemyWidth(1, e.Circle)}-wide loadout");
        }

        [Test]
        public void ExclusiveItemsCanBeFoundOnABoardAsAnEventRewardOrAsATeaser()
        {
            foreach (var d in Items.All.Where(d => d.IsExclusive))
            {
                switch (d.Exclusive)
                {
                    case Exclusivity.Elite:
                    case Exclusivity.Boss:
                        var tier = d.Exclusive == Exclusivity.Elite ? EnemyTier.Elite : EnemyTier.Boss;
                        Assert.IsTrue(Enemies.All.Any(e => e.Tier == tier && e.Loadouts.Values.Any(l => l.Any(p => p.defId == d.Id))), $"{d.Id} is on no {tier} board");
                        break;
                    case Exclusivity.Event:
                        Assert.IsTrue(Enemies.All.Any(e => e.ExtraLoot.Contains(d.Id)), $"{d.Id} is nobody's event reward");
                        break;
                    case Exclusivity.Signature:
                        Assert.IsTrue(Enemies.All.Any(e => e.Loadouts.Values.Any(l => l.Any(p => p.defId == d.Id))), $"{d.Id} is on no board");
                        break;
                    case Exclusivity.Teaser:
                        Assert.GreaterOrEqual(d.MinCircle, Loot.TeaserMinCircle, $"{d.Id} teases too early");
                        Assert.AreNotEqual(Rarity.Common, d.Rarity, $"{d.Id}: teasers are never Common");
                        break;
                }
            }
            CollectionAssert.AreEquivalent(new[] { "lucias_light", "beatrices_veil", "ray_of_the_empyrean" },
                Items.All.Where(d => d.Exclusive == Exclusivity.Teaser).Select(d => d.Id));
        }

        [Test]
        public void EliteAndBossOnlyItemsSitOnlyOnBoardsOfThatTier()
        {
            foreach (var e in Enemies.All)
                foreach (var p in e.Loadouts.Values.SelectMany(l => l))
                {
                    var d = Items.Get(p.defId);
                    if (d.Exclusive == Exclusivity.Elite) Assert.AreEqual(EnemyTier.Elite, e.Tier, $"{d.Id} on {e.Id}");
                    if (d.Exclusive == Exclusivity.Boss) Assert.AreEqual(EnemyTier.Boss, e.Tier, $"{d.Id} on {e.Id}");
                    Assert.AreNotEqual(Exclusivity.Teaser, d.Exclusive, $"{d.Id} on {e.Id}: teasers stay beyond the Inferno");
                    Assert.AreNotEqual(Exclusivity.Event, d.Exclusive, $"{d.Id} on {e.Id}: event rewards aren't worn");
                }
        }

        [Test]
        public void TheGeneralTableOpensUpAsThePlayerDescends()
        {
            var wood = Loot.EligibleGeneral(Items.All, 1, 0).Select(d => d.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "pilgrims_staff", "thorn_of_the_dark_wood", "hunters_bow", "hunters_quiver", "pilgrims_buckler", "virgils_laurel",
                "legion_gladius", "roman_scutum", "centurion_helm", "whetstone", "infernal_gale", "rags" }, wood);
            CollectionAssert.AreEqual(wood, Loot.EligibleGeneral(Items.All, 1, 2).Select(d => d.Id).ToList(), "the dark wood, Limbo and Lust share a band");
            CollectionAssert.DoesNotContain(wood, "light_of_the_noble_castle");
            CollectionAssert.DoesNotContain(wood, "leopard_claw", "the beasts' parts drop from the beasts");
            var lust = Loot.EligibleGeneral(Items.All, 1, 3).Select(d => d.Id).ToList();
            CollectionAssert.IsSubsetOf(wood, lust);
            CollectionAssert.Contains(lust, "flail_of_the_wrathful");
            var cocytus = Loot.EligibleGeneral(Items.All, 1, 9);
            Assert.IsTrue(cocytus.All(d => !d.IsExclusive && d.ShopCircle < 0));
            CollectionAssert.DoesNotContain(cocytus.Select(d => d.Id), "pilgrims_staff");
            CollectionAssert.Contains(cocytus.Select(d => d.Id), "frozen_tears_of_ptolomea");
            CollectionAssert.AreEqual(new[] { 80, 20, 0, 0 }, Loot.RarityWeights(1, 0));
            CollectionAssert.AreEqual(new[] { 25, 55, 20, 0 }, Loot.RarityWeights(1, 9));
        }

        [Test]
        public void PilgrimsKitFitsTheStartingGrid() =>
            Assert.IsTrue(GridMath.IsValid(new ItemGrid(3, 3, MetaData.Pilgrim.Items), Items.Lookup));

        [Test]
        public void TheDefaultStartingGridIsValid() =>
            Assert.IsTrue(GridMath.IsValid(new ItemGrid(3, 3, MetaData.DefaultStartGrid), Items.Lookup));

        [Test]
        public void MapPathsOnlyLinkNearbyNodes()
        {
            // 2 → 2: always free to change lanes.
            for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++) Assert.IsTrue(Run.Connected(a, 2, b, 2));
            // 2 → 3: left reaches left+middle, right reaches middle+right.
            Assert.IsTrue(Run.Connected(0, 2, 0, 3)); Assert.IsTrue(Run.Connected(0, 2, 1, 3)); Assert.IsFalse(Run.Connected(0, 2, 2, 3));
            Assert.IsFalse(Run.Connected(1, 2, 0, 3)); Assert.IsTrue(Run.Connected(1, 2, 2, 3));
            // 3 → 2: the middle reaches both, the sides only their own side.
            Assert.IsTrue(Run.Connected(1, 3, 0, 2)); Assert.IsTrue(Run.Connected(1, 3, 1, 2));
            Assert.IsTrue(Run.Connected(0, 3, 0, 2)); Assert.IsFalse(Run.Connected(0, 3, 1, 2));
            // 3 → 3: straight up or one step to the side, never across.
            Assert.IsTrue(Run.Connected(0, 3, 1, 3)); Assert.IsFalse(Run.Connected(0, 3, 2, 3)); Assert.IsTrue(Run.Connected(1, 3, 2, 3));
            // Single nodes link to everything; every node has a way in and out.
            for (int n = 1; n <= 4; n++)
                for (int m = 1; m <= 4; m++)
                {
                    for (int a = 0; a < n; a++) Assert.IsTrue(Enumerable.Range(0, m).Any(b => Run.Connected(a, n, b, m)), $"{a}/{n} → {m}");
                    for (int b = 0; b < m; b++) Assert.IsTrue(Enumerable.Range(0, n).Any(a => Run.Connected(a, n, b, m)), $"{n} → {b}/{m}");
                }
        }

        [Test]
        public void TakingANodeLimitsTheNextStep()
        {
            var run = Run.New(11);
            Assert.IsTrue(Run.CanReach(run, 0) && Run.CanReach(run, 1));
            run.hp = 1000; run.baseMaxHp = 1000;
            run.board.grid = new ItemGrid(3, 3, new[] { new PlacedItem("chirons_longbow", 0, 0) });
            var r = Run.ResolveFight(run, run.map[0].choices[1], Items.Lookup, Items.All, false).Run;
            Assert.AreEqual(1, r.lastChoice);
            r.phase = RunPhase.Map;
            int n = Run.CurrentStep(r).choices.Count;
            for (int i = 0; i < n; i++) Assert.AreEqual(Run.Connected(1, 2, i, n), Run.CanReach(r, i));
        }

        [Test]
        public void TheGateOfDisGiftsTheMessengersWand()
        {
            var phlegyas = Enemies.Get("phlegyas");
            CollectionAssert.AreEqual(new[] { "messengers_wand" }, phlegyas.ExtraLoot);
            var offers = Loot.Roll(123, 1, 5, phlegyas.Tier, phlegyas.Name, phlegyas.Loadouts[3].Select(p => p.defId), Items.All, phlegyas.ExtraLoot);
            Assert.AreEqual(Loot.Offers, offers.Count);
            Assert.AreEqual(("messengers_wand", Loot.EventNote), (offers[0].defId, offers[0].note));
            CollectionAssert.AllItemsAreUnique(offers.Select(o => o.defId));
        }

        [Test]
        public void DeepInHellALootSlotSometimesTeasesTheDivine()
        {
            int teased = 0, early = 0;
            for (uint seed = 1; seed <= 300; seed++)
            {
                var deep = Loot.Roll(seed, 1, 7, EnemyTier.Elite, "Geryon", new[] { "geryons_sting" }, Items.All);
                var t = deep.Where(o => o.note == Loot.TeaserNote).ToList();
                Assert.LessOrEqual(t.Count, 1);
                if (t.Count == 1) { teased++; Assert.AreEqual(Exclusivity.Teaser, Items.Get(t[0].defId).Exclusive); }
                Assert.IsTrue(deep.Where(o => !o.IsDrop && !o.HasNote).All(o => !Items.Get(o.defId).IsExclusive), $"seed {seed}: general slots stay general");
                var shallow = Loot.Roll(seed, 1, 3, EnemyTier.Normal, "Cerberus", new[] { "cerberus_collar" }, Items.All);
                if (shallow.Any(o => o.HasNote)) early++;
                Assert.IsTrue(shallow.All(o => o.IsDrop || Items.Get(o.defId).MinCircle <= 5), $"seed {seed}: nothing deeper than Wrath (the band)");
            }
            Assert.That(teased, Is.InRange(30, 130), "about a quarter of elite wins in circle 7");
            Assert.AreEqual(0, early, "never before circle 6");
        }

        [Test]
        public void BossesAlwaysOfferTheirOwnGear()
        {
            var lucifer = Enemies.Get("lucifer");
            for (uint seed = 1; seed <= 50; seed++)
            {
                var offers = Loot.Roll(seed, 1, 9, EnemyTier.Boss, lucifer.Name, lucifer.Loadouts[5].Select(p => p.defId), Items.All);
                Assert.IsTrue(offers.Any(o => o.IsDrop && o.droppedBy == "Lucifer"), $"seed {seed}");
            }
        }
    }

    public class BoardTests
    {
        [Test]
        public void RepairMovesItemsThatNoLongerFitAfterASizeChange()
        {
            // A 1x3 Lion's Fang saved at (2,1) runs off the bottom of a 3-high grid.
            var state = new BoardState
            {
                grid = new ItemGrid(3, 3, new[] { new PlacedItem("legion_gladius", 0, 0), new PlacedItem("pilgrims_buckler", 1, 0), new PlacedItem("lions_fang", 2, 1, 2) }),
                bench = new ItemGrid(4, 3),
            };
            Assert.IsFalse(GridMath.IsValid(state.grid, Items.Lookup));
            var lost = Board.Repair(state, Items.Lookup);
            Assert.IsEmpty(lost);
            Assert.IsTrue(GridMath.IsValid(state.grid, Items.Lookup));
            Assert.IsTrue(GridMath.IsValid(state.bench, Items.Lookup));
            Assert.AreEqual(2, state.grid.items.Count, "gladius and buckler stay put");
            var fang = state.bench.items.Single();
            Assert.AreEqual(("lions_fang", 0, 0, 2), (fang.defId, fang.x, fang.y, fang.level), "moved to the bench, level kept");
        }

        [Test]
        public void MoveSwapsWithASingleOverlappedItem()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("whetstone", 0, 0));
            b.grid.items.Add(new PlacedItem("centurion_helm", 2, 0));
            var r = Board.TryMove(b, new ItemRef(ContainerId.Grid, 0), ContainerId.Grid, 2, 0, Items.Lookup);
            Assert.IsNotNull(r);
            var at = r.State.grid.items.ToDictionary(i => i.defId, i => (i.x, i.y));
            Assert.AreEqual((2, 0), at["whetstone"]);
            Assert.AreEqual((0, 0), at["centurion_helm"]);
            Assert.AreEqual(2, b.grid.items[1].x, "input board must not be mutated");
        }

        [Test]
        public void IllegalMoveReturnsNull()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("legion_gladius", 0, 0));
            Assert.IsNull(Board.TryMove(b, new ItemRef(ContainerId.Grid, 0), ContainerId.Grid, 0, 1, Items.Lookup));
        }

        [Test]
        public void GrowLeftShiftsItems()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("centurion_helm", 0, 0));
            var g = Board.Grow(b, true);
            Assert.AreEqual(4, g.grid.width);
            Assert.AreEqual(1, g.grid.items[0].x);
        }
    }

    public class MetaTests
    {
        private static readonly string[] Kit = { "pilgrims_staff", "pilgrims_buckler" };
        private static readonly string[] Free = { "pilgrims_staff", "pilgrims_buckler", "rags" };

        [Test]
        public void EveryRunStartsFromTheSameBaseStats()
        {
            var s = Meta.RunSetup(Meta.New(), Items.All);
            Assert.AreEqual((Run.BaseMaxHp, Run.StartGold, Run.BenchWidth, 3, Run.PostWinHeal, 0),
                (s.BaseMaxHp, s.StartGold, s.BenchWidth, s.GridWidth, s.PostWinHeal, s.GoldPerWinBonus));
            Assert.AreEqual(Adventures.Inferno, Run.New(1, s).adventure);
        }

        [Test]
        public void ANewProfileStartsWithThePilgrimsKitAndRagsInTheBackpack()
        {
            var m = Meta.New();
            CollectionAssert.AreEquivalent(Kit, Meta.Kit(m).Select(p => p.defId));
            var layout = Meta.Layout(m);
            CollectionAssert.AreEqual(new[] { "rags" }, layout.bench.items.Select(p => p.defId));
            Assert.AreEqual((3, 3), (layout.grid.width, layout.grid.height));
            Assert.AreEqual((MetaData.BackpackWidth, MetaData.BackpackHeight), (layout.bench.width, layout.bench.height));
        }

        [Test]
        public void RearrangingMovesItemsBetweenBackpackAndStartingGrid()
        {
            var m = Meta.New();
            var layout = Meta.Layout(m);
            var moved = Meta.TryMove(layout, new ItemRef(ContainerId.Bench, 0), ContainerId.Grid, 2, 2, Items.Lookup);
            var m1 = Meta.SetLayout(m, moved.State);
            CollectionAssert.AreEquivalent(new[] { "pilgrims_staff", "rags" }, Meta.Kit(m1).Select(p => p.defId), "Rags replaced the Buckler");
            CollectionAssert.AreEqual(new[] { "pilgrims_buckler" }, Meta.Layout(m1).bench.items.Select(p => p.defId), "backpack items don't start runs");

            // A broken save (duplicates, unowned items, overlaps) is cleaned up: each owned item once.
            var broken = m.Clone();
            broken.startGrid.Add(new PlacedItem("pilgrims_staff", 2, 0));
            broken.startGrid.Add(new PlacedItem("lions_fang", 2, 0));
            var fixedLayout = Meta.Layout(broken);
            var all = fixedLayout.grid.items.Concat(fixedLayout.bench.items).Select(p => p.defId).ToList();
            CollectionAssert.AreEquivalent(Free, all);
        }

        [Test]
        public void OldProfilesKeepTheirLayoutAndStatsAndDropTheOldUpgrades()
        {
            // A version 3 save, with fields that no longer exist (materials, crafted items, weapon levels, tree nodes).
            const string json = "{\"version\":3,\"items\":[\"fire_bomb\"],\"stats\":{\"runs\":4,\"wins\":1,\"bestAct\":2}," +
                "\"gearUnlocks\":[\"lions_fang\"],\"startGrid\":[{\"defId\":\"pilgrims_buckler\",\"x\":0,\"y\":0,\"level\":1},{\"defId\":\"pilgrims_staff\",\"x\":2,\"y\":0,\"level\":1}]," +
                "\"backpack\":[{\"defId\":\"lions_fang\",\"x\":0,\"y\":0,\"level\":1}],\"materials\":[5,4,3,2]," +
                "\"gearLevels\":[{\"id\":\"lions_fang\",\"level\":3}],\"gearNodes\":[{\"id\":\"sword_damage\",\"rank\":2}]}";
            var m = Meta.Migrate(UnityEngine.JsonUtility.FromJson<MetaState>(json));
            Assert.AreEqual(Meta.Version, m.version);
            Assert.AreEqual((4, 1, 2), (m.stats.runs, m.stats.wins, m.stats.bestAct));
            var kit = Meta.Kit(m);
            Assert.IsTrue(kit.Any(p => p.defId == "pilgrims_buckler" && p.x == 0 && p.y == 0), "layout kept");
            Assert.IsTrue(kit.Any(p => p.defId == "pilgrims_staff" && p.x == 2 && p.y == 0));
            Assert.IsTrue(kit.All(p => p.Level == 1), "no weapon levels");
            CollectionAssert.AreEquivalent(Free, Meta.Layout(m).grid.items.Concat(Meta.Layout(m).bench.items).Select(p => p.defId),
                "crafted and unowned items are gone, the free items are added");
            var saved = UnityEngine.JsonUtility.ToJson(m);
            foreach (var gone in new[] { "materials", "gearNodes", "gearLevels", "gearUnlocks", "lifetimeXp" }) StringAssert.DoesNotContain(gone, saved);
            var v4 = Meta.Migrate(UnityEngine.JsonUtility.FromJson<MetaState>("{\"version\":4,\"lifetimeXp\":30,\"stats\":{\"runs\":2,\"wins\":0,\"bestAct\":1}}"));
            Assert.AreEqual((Meta.Version, 2), (v4.version, v4.stats.runs), "a Camp Level profile keeps its stats; its XP is dropped");

            Assert.IsNull(Meta.Migrate(new MetaState { version = 1 }), "too old to read");
            Assert.AreEqual("pilgrims_staff", Meta.Kit(Meta.Migrate(new MetaState { version = 2 })).First(p => p.x == 0 && p.y == 0).defId,
                "an empty old layout gets the default starting grid");
        }

        [Test]
        public void AStartingGridFullOfRetiredItemsFallsBackToTheDefaultKit()
        {
            // A profile saved with the old Forest kit on its grid: nothing on it exists any more.
            var m = Meta.New();
            m.startGrid = new List<PlacedItem> { new PlacedItem("iron_sword", 0, 0), new PlacedItem("buckler", 1, 0) };
            m.backpack = new List<PlacedItem>();
            var layout = Meta.Layout(m);
            CollectionAssert.AreEquivalent(Kit, layout.grid.items.Select(p => p.defId), "the Pilgrim's kit is on the grid, not in the backpack");
            CollectionAssert.AreEqual(new[] { "rags" }, layout.bench.items.Select(p => p.defId));
            Assert.AreEqual(Kit.Length, Meta.Kit(m).Length);
        }

        [Test]
        public void FinishedRunsBankStatsAndRenownOnceAndUnlockNothingByThemselves()
        {
            var run = Run.New(1);
            run.stats.fightsWon = 5;
            run.phase = RunPhase.Dead;
            var before = Meta.New();
            var (meta, settled) = Meta.SettleRun(before, run);
            Assert.IsTrue(settled.settled);
            var (again, _) = Meta.SettleRun(meta, settled);
            Assert.AreEqual(1, again.stats.runs, "banked once");
            Assert.AreEqual((5, 5, 5), (again.renown, again.renownEarned, settled.renownEarned), "1 Renown for each fight won, even in a lost run");
            var setupA = Meta.RunSetup(before, Items.All);
            var setupB = Meta.RunSetup(again, Items.All);
            Assert.AreEqual((setupA.BaseMaxHp, setupA.StartGold, setupA.GridWidth), (setupB.BaseMaxHp, setupB.StartGold, setupB.GridWidth), "Renown does nothing until it is spent");
        }

        [Test]
        public void RunStateSurvivesJsonRoundTrip()
        {
            var run = H.PlayBot(2);
            var json = UnityEngine.JsonUtility.ToJson(run);
            var back = UnityEngine.JsonUtility.FromJson<RunState>(json);
            Assert.AreEqual(UnityEngine.JsonUtility.ToJson(back), json);
        }
    }
}
