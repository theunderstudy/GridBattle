using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class ContentTests
    {
        [Test]
        public void OnlyTheBasicSwordAndShieldAreOwned()
        {
            var m = Meta.New();
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Owned(m));
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Layout(m).grid.items.Concat(Meta.Layout(m).bench.items).Select(p => p.defId));
            Assert.AreEqual(Items.All.Length, Meta.RunSetup(m, Items.All).ItemPool.Count, "nothing is held out of the loot pool");
        }

        [Test]
        public void NaturalItemsAreTagged()
        {
            string[] natural = { "wolf_fang", "wolf_tail", "boar_tusk", "bear_claw", "gnarled_branch", "oaken_club", "thick_bark", "tree_sap",
                "venom_sac", "root_snare", "heartwood", "phoenix_feather", "hunters_trophy", "vampire_tooth", "horse" };
            CollectionAssert.AreEquivalent(natural, Items.All.Where(d => d.HasTag(Tag.Natural)).Select(d => d.Id));
            Assert.IsFalse(Items.Get("wolf_fang").HasTag(Tag.Blade));
            Assert.IsTrue(Items.Get("healing_potion").Consumable);
            Assert.AreEqual(1, Items.All.Count(d => d.Consumable), "only the Healing Potion is consumable");
        }

        [Test]
        public void ItemDefinitionsAreValid() => CollectionAssert.IsEmpty(GridMath.ValidateItemDefs(Items.All));

        [Test]
        public void EnemyLoadoutsAreValidAndUseRealItems()
        {
            foreach (var e in Enemies.All)
            {
                foreach (var id in e.Pool) Assert.IsTrue(Items.Exists(id), $"{e.Id} pool: {id}");
                foreach (var kv in e.Loadouts)
                {
                    var g = new ItemGrid(kv.Key, 3, kv.Value);
                    CollectionAssert.IsEmpty(GridMath.ValidateGrid(g, Items.Lookup), e.Id);
                    Assert.IsTrue(kv.Value.Any(p => Items.Get(p.defId).HasTag(Tag.Weapon)), $"{e.Id} has no weapon");
                }
            }
        }

        [Test]
        public void WarriorKitFitsTheStartingGrid() =>
            Assert.IsTrue(GridMath.IsValid(new ItemGrid(3, 3, MetaData.Warrior.Items), Items.Lookup));

        [Test]
        public void TheDefaultStartingGridIsValid() =>
            Assert.IsTrue(GridMath.IsValid(new ItemGrid(3, 3, MetaData.DefaultStartGrid), Items.Lookup));

        [Test]
        public void EveryWeaponDealsTheSameDamagePerSecondPerTile()
        {
            foreach (var i in Items.All.Where(i => i.HasTag(Tag.Weapon) && i.Cooldown > 0))
            {
                int dmg = i.Effects.Where(e => e.Trigger == Trigger.OnFire && e.Action.Type == ActionType.Damage).Sum(e => e.Action.Amount);
                Assert.AreEqual(2.0 / 3.0, dmg / (i.Cooldown / 1000.0) / (i.W * i.H), 1e-9, i.Id);
            }
        }

        [Test]
        public void ShieldValuesFollowTheBucklerRateRule()
        {
            // The rate: shield per second per cell, set by the Buckler (3 every 4s on 2x2); shields bigger than the
            // Buckler get 20% more. Design note 7 adds 15% to that, rounded to the nearest whole amount; note 8 adds 1 more.
            var buckler = Items.Get("buckler");
            double Rate(ItemDef i) => i.Effects.Where(e => e.Trigger == Trigger.OnFire && e.Action.Type == ActionType.Shield).Sum(e => e.Action.Amount)
                                      / (i.Cooldown / 1000.0) / (i.W * i.H);
            double baseRate = 3 / 4.0 / 4;
            foreach (var i in Items.All.Where(i => i.Cooldown > 0 && i.Effects.Any(e => e.Trigger == Trigger.OnFire && e.Action.Type == ActionType.Shield)))
            {
                double target = i.W * i.H > buckler.W * buckler.H ? baseRate * 1.2 : baseRate;
                int amount = i.Effects.Where(e => e.Trigger == Trigger.OnFire && e.Action.Type == ActionType.Shield).Sum(e => e.Action.Amount);
                Assert.AreEqual(System.Math.Round(target * 1.15 * i.Cooldown / 1000.0 * i.W * i.H, System.MidpointRounding.AwayFromZero) + 1, amount, i.Id);
            }
            // Start-of-battle shields are worth 20s of shield at that rate, +1 (note 8).
            foreach (var i in Items.All.Where(i => i.Effects.Any(e => e.Trigger == Trigger.OnBattleStart && e.Action.Type == ActionType.Shield)))
            {
                int amount = i.Effects.Where(e => e.Trigger == Trigger.OnBattleStart && e.Action.Type == ActionType.Shield).Sum(e => e.Action.Amount);
                Assert.AreEqual(System.Math.Round(baseRate * i.W * i.H * 20, System.MidpointRounding.AwayFromZero) + 1, amount, i.Id);
            }
        }

        [Test]
        public void MapPathsOnlyLinkNearbyNodes()
        {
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
            Assert.IsTrue(Run.CanReach(run, 0));
            var r = Run.ResolveFight(run, run.map[0].choices[0], Items.Lookup, Items.All, false).Run;
            Assert.AreEqual(0, r.lastChoice);
            r.phase = RunPhase.Map;
            int n = Run.CurrentStep(r).choices.Count;
            for (int i = 0; i < n; i++) Assert.AreEqual(Run.Connected(0, 1, i, n), Run.CanReach(r, i));
        }

        [Test]
        public void ForestRunsOpenWithOneEasyFightThatVaries()
        {
            var openers = new HashSet<string>();
            for (uint seed = 1; seed <= 40; seed++)
            {
                var first = Run.New(seed).map[0];
                Assert.AreEqual(1, first.choices.Count);
                CollectionAssert.Contains(Enemies.OpeningFights, first.choices[0].enemyId);
                openers.Add(first.choices[0].enemyId);
            }
            Assert.Greater(openers.Count, 1, "not always the same opener");
            var wolf = Enemies.Get("wolf").Loadouts[3].Select(p => p.defId).ToList();
            CollectionAssert.AreEquivalent(new[] { "wolf_fang", "wolf_fang", "wolf_tail" }, wolf);
        }
    }

    public class BoardTests
    {
        [Test]
        public void RepairMovesItemsThatNoLongerFitAfterASizeChange()
        {
            // A 1x2 Wolf Tail saved under the sword's neighbour; as 2x1 at (2,1) it would run off a 3-wide grid.
            var state = new BoardState
            {
                grid = new ItemGrid(3, 3, new[] { new PlacedItem("iron_sword", 0, 0), new PlacedItem("buckler", 1, 0), new PlacedItem("wolf_tail", 2, 2, 2) }),
                bench = new ItemGrid(4, 3),
            };
            Assert.IsFalse(GridMath.IsValid(state.grid, Items.Lookup));
            var lost = Board.Repair(state, Items.Lookup);
            Assert.IsEmpty(lost);
            Assert.IsTrue(GridMath.IsValid(state.grid, Items.Lookup));
            Assert.IsTrue(GridMath.IsValid(state.bench, Items.Lookup));
            Assert.AreEqual(2, state.grid.items.Count, "sword and buckler stay put");
            var tail = state.bench.items.Single();
            Assert.AreEqual(("wolf_tail", 0, 0, 2), (tail.defId, tail.x, tail.y, tail.level), "moved to the bench, level kept");
        }


        [Test]
        public void MoveSwapsWithASingleOverlappedItem()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("whetstone", 0, 0));
            b.grid.items.Add(new PlacedItem("iron_helm", 2, 0));
            var r = Board.TryMove(b, new ItemRef(ContainerId.Grid, 0), ContainerId.Grid, 2, 0, Items.Lookup);
            Assert.IsNotNull(r);
            var at = r.State.grid.items.ToDictionary(i => i.defId, i => (i.x, i.y));
            Assert.AreEqual((2, 0), at["whetstone"]);
            Assert.AreEqual((0, 0), at["iron_helm"]);
            Assert.AreEqual(2, b.grid.items[1].x, "input board must not be mutated");
        }

        [Test]
        public void IllegalMoveReturnsNull()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("iron_sword", 0, 0));
            Assert.IsNull(Board.TryMove(b, new ItemRef(ContainerId.Grid, 0), ContainerId.Grid, 0, 1, Items.Lookup));
        }

        [Test]
        public void GrowLeftShiftsItems()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("iron_helm", 0, 0));
            var g = Board.Grow(b, true);
            Assert.AreEqual(4, g.grid.width);
            Assert.AreEqual(1, g.grid.items[0].x);
        }
    }

    public class MetaTests
    {
        [Test]
        public void EveryRunStartsFromTheSameBaseStats()
        {
            var s = Meta.RunSetup(Meta.New(), Items.All);
            Assert.AreEqual((Run.BaseMaxHp, Run.StartGold, Run.BenchWidth, 3, Run.PostWinHeal, 0),
                (s.BaseMaxHp, s.StartGold, s.BenchWidth, s.GridWidth, s.PostWinHeal, s.GoldPerWinBonus));
        }

        [Test]
        public void ANewProfileStartsWithTheSwordAndShieldAndAnEmptyBackpack()
        {
            var m = Meta.New();
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Kit(m).Select(p => p.defId));
            var layout = Meta.Layout(m);
            Assert.IsEmpty(layout.bench.items);
            Assert.AreEqual((3, 3), (layout.grid.width, layout.grid.height));
            Assert.AreEqual((MetaData.BackpackWidth, MetaData.BackpackHeight), (layout.bench.width, layout.bench.height));
            Assert.AreEqual(0, m.lifetimeXp);
            Assert.AreEqual(1, Meta.CampLevel(m));
        }

        [Test]
        public void RearrangingMovesItemsBetweenBackpackAndStartingGrid()
        {
            var m = Meta.New();
            var layout = Meta.Layout(m);
            int sword = layout.grid.items.FindIndex(p => p.defId == "iron_sword");
            var moved = Board.TryMove(layout, new ItemRef(ContainerId.Grid, sword), ContainerId.Bench, 5, 0, Items.Lookup);
            var m1 = Meta.SetLayout(m, moved.State);
            CollectionAssert.AreEquivalent(new[] { "buckler" }, Meta.Kit(m1).Select(p => p.defId), "backpack items don't start runs");
            Assert.IsTrue(Meta.Layout(m1).bench.items.Any(p => p.defId == "iron_sword"));

            // A broken save (duplicates, unowned items, overlaps) is cleaned up: each owned item once.
            var broken = m.Clone();
            broken.startGrid.Add(new PlacedItem("iron_sword", 2, 0));
            broken.startGrid.Add(new PlacedItem("spear", 2, 0));
            var fixedLayout = Meta.Layout(broken);
            var all = fixedLayout.grid.items.Concat(fixedLayout.bench.items).Select(p => p.defId).ToList();
            CollectionAssert.AreEquivalent(new[] { "buckler", "iron_sword" }, all);
        }

        [Test]
        public void OldProfilesKeepTheirLayoutAndStatsAndDropTheOldUpgrades()
        {
            // A version 3 save, with fields that no longer exist (materials, crafted items, weapon levels, tree nodes).
            const string json = "{\"version\":3,\"items\":[\"fire_bomb\"],\"stats\":{\"runs\":4,\"wins\":1,\"bestAct\":2}," +
                "\"gearUnlocks\":[\"spear\"],\"startGrid\":[{\"defId\":\"buckler\",\"x\":0,\"y\":0,\"level\":1},{\"defId\":\"iron_sword\",\"x\":2,\"y\":0,\"level\":1}]," +
                "\"backpack\":[{\"defId\":\"spear\",\"x\":0,\"y\":0,\"level\":1}],\"materials\":[5,4,3,2]," +
                "\"gearLevels\":[{\"id\":\"spear\",\"level\":3}],\"gearNodes\":[{\"id\":\"sword_damage\",\"rank\":2}]}";
            var m = Meta.Migrate(UnityEngine.JsonUtility.FromJson<MetaState>(json));
            Assert.AreEqual(Meta.Version, m.version);
            Assert.AreEqual((4, 1, 2), (m.stats.runs, m.stats.wins, m.stats.bestAct));
            Assert.AreEqual(0, m.lifetimeXp);
            var kit = Meta.Kit(m);
            Assert.IsTrue(kit.Any(p => p.defId == "buckler" && p.x == 0 && p.y == 0), "layout kept");
            Assert.IsTrue(kit.Any(p => p.defId == "iron_sword" && p.x == 2 && p.y == 0));
            Assert.IsTrue(kit.All(p => p.Level == 1), "no weapon levels");
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Layout(m).grid.items.Concat(Meta.Layout(m).bench.items).Select(p => p.defId),
                "crafted items are gone");
            var saved = UnityEngine.JsonUtility.ToJson(m);
            foreach (var gone in new[] { "materials", "gearNodes", "gearLevels", "gearUnlocks" }) StringAssert.DoesNotContain(gone, saved);

            Assert.IsNull(Meta.Migrate(new MetaState { version = 1 }), "too old to read");
            Assert.AreEqual("iron_sword", Meta.Kit(Meta.Migrate(new MetaState { version = 2 })).First(p => p.x == 0 && p.y == 0).defId,
                "an empty old layout gets the default starting grid");
        }

        [Test]
        public void CampLevelComesFromLifetimeXpBankedOncePerRun()
        {
            Assert.AreEqual(new[] { 1, 1, 2, 2, 3, 3 }, new[] { 0, 14, 15, 39, 40, 999 }.Select(Talents.LevelFor).ToArray());
            Assert.AreEqual(15, Talents.NextLevelXp(0));
            Assert.IsNull(Talents.NextLevelXp(40));

            var run = Run.New(1);
            run.stats.fightsWon = 5;
            run.xpEarned = 9;
            run.xp = 2; // unspent XP doesn't matter: everything earned counts
            run.phase = RunPhase.Dead;
            var (meta, settled) = Meta.SettleRun(Meta.New(), run);
            Assert.AreEqual(9, meta.lifetimeXp);
            Assert.IsTrue(settled.settled);
            var (again, _) = Meta.SettleRun(meta, settled);
            Assert.AreEqual(9, again.lifetimeXp, "banked once");
            Assert.AreEqual(1, again.stats.runs);

            again.lifetimeXp = 20;
            Assert.AreEqual(2, Meta.RunSetup(again, Items.All).TalentLevel);
            Assert.AreEqual(2, Run.New(3, Meta.RunSetup(again, Items.All)).talentLevel, "a run keeps the level it started with");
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
