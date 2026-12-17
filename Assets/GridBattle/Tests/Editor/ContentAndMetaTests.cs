using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class ContentTests
    {
        /// <summary>The crafting list from before starting items were stripped: the crafting tests run against it.</summary>
        internal static readonly UnlockDef[] TestUnlocks =
        {
            new UnlockDef("spear", Materials.Of(3, 2, 1)),
            new UnlockDef("shortbow", Materials.Of(4, 0, 2)),
            new UnlockDef("blood_blade", Materials.Of(2, 5, 2, 1), poolLocked: true),
            new UnlockDef("aegis", Materials.Of(0, 6, 2, 1), poolLocked: true),
            new UnlockDef("whetstone", Materials.Of(0, 2)),
            new UnlockDef("fire_bomb", Materials.Of(2, 2), poolLocked: true),
        };

        [NUnit.Framework.SetUp] public void UseTestUnlocks() => MetaData.LoadUnlocks(TestUnlocks);
        [NUnit.Framework.TearDown] public void RestoreUnlocks() => MetaData.ResetUnlocks();

        [Test]
        public void OnlyTheBasicSwordAndShieldAreOwnedAndNothingIsCraftable()
        {
            MetaData.ResetUnlocks();
            CollectionAssert.IsEmpty(MetaData.Unlocks);
            var m = Meta.New();
            m.gearUnlocks.Add("spear"); // crafted before the strip: no longer shows up
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Owned(m));
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Layout(m).grid.items.Concat(Meta.Layout(m).bench.items).Select(p => p.defId));
            Assert.AreEqual(Items.All.Length, Meta.ItemPool(m, Items.All).Count, "nothing is held out of the loot pool");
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
        public void TheDefaultStartingGridIsValidAndEveryUnlockFitsTheBackpack()
        {
            Assert.IsTrue(GridMath.IsValid(new ItemGrid(3, 3, MetaData.DefaultStartGrid), Items.Lookup));
            var pack = new ItemGrid(MetaData.BackpackWidth, MetaData.BackpackHeight);
            foreach (var u in MetaData.Unlocks)
            {
                Assert.IsNotNull(Board.FindFreeSpot(pack, u.ItemId, Items.Lookup), $"{u.ItemId} fits an empty backpack");
                Assert.IsFalse(Materials.IsEmpty(u.Cost), $"{u.ItemId} has a cost");
            }
            Assert.AreEqual(MetaData.Unlocks.Length, MetaData.Unlocks.Select(u => u.ItemId).Distinct().Count(), "no duplicate unlocks");
        }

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
        [NUnit.Framework.SetUp] public void UseTestUnlocks() => MetaData.LoadUnlocks(ContentTests.TestUnlocks);
        [NUnit.Framework.TearDown] public void RestoreUnlocks() => MetaData.ResetUnlocks();

        [Test]
        public void UpgradesCostRenownAndMaxOut()
        {
            var m = Meta.New();
            m.renown = 1000;
            var (m1, e1) = Meta.BuyUpgrade(m, UpgradeId.BroadShoulders);
            Assert.AreEqual(MetaFailure.None, e1);
            Assert.AreEqual(883, m1.renown);
            Assert.AreEqual(MetaFailure.Maxed, Meta.BuyUpgrade(m1, UpgradeId.BroadShoulders).error);
            Assert.AreEqual(4, Meta.RunSetup(m1, Items.All).GridWidth);
            Assert.AreEqual(MetaFailure.Renown, Meta.BuyUpgrade(Meta.New(), UpgradeId.Vigor).error);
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
        }

        [Test]
        public void CraftingCostsMaterialsAndPutsTheItemWhereItWasDropped()
        {
            var m = Meta.New();
            m.renown = 100;
            Assert.AreEqual(MetaFailure.Materials, Meta.Craft(m, "spear").error, "Renown can't craft");
            Assert.AreEqual(MetaFailure.Locked, Meta.Craft(m, "not_an_item").error);
            Assert.AreEqual(MetaFailure.Locked, Meta.Craft(m, "iron_sword").error, "free items aren't crafted");
            m.materials = Materials.Of(5, 5, 3);

            // Dropped on an empty starting-grid cell: it goes there.
            var (m1, e1) = Meta.Craft(m, "whetstone", ContainerId.Grid, 2, 2);
            Assert.AreEqual(MetaFailure.None, e1);
            Assert.IsTrue(Meta.Kit(m1).Any(p => p.defId == "whetstone" && p.x == 2 && p.y == 2));
            CollectionAssert.AreEqual(Materials.Of(5, 3, 3), m1.materials);
            Assert.AreEqual(100, m1.renown);
            Assert.AreEqual(MetaFailure.Owned, Meta.Craft(m1, "whetstone").error);

            // Dropped on an occupied cell: refused, nothing paid.
            var (same, eRoom) = Meta.Craft(m1, "spear", ContainerId.Grid, 0, 0);
            Assert.AreEqual(MetaFailure.NoRoom, eRoom);
            Assert.AreSame(m1, same);

            // No spot given: the first free backpack spot.
            var (m2, e2) = Meta.Craft(m1, "spear");
            Assert.AreEqual(MetaFailure.None, e2);
            Assert.IsTrue(Meta.Layout(m2).bench.items.Any(p => p.defId == "spear"));
            Assert.IsFalse(Meta.Kit(m2).Any(p => p.defId == "spear"), "backpack items don't start runs");
            Assert.IsTrue(Meta.IsOwned(m2, "spear"));
            CollectionAssert.DoesNotContain(Meta.Craftable(m2).Select(u => u.ItemId), "spear");
        }

        [Test]
        public void RearrangingMovesItemsBetweenBackpackAndStartingGrid()
        {
            var m = Meta.New();
            m.materials = Materials.Of(9, 9, 9, 1);
            m = Meta.Craft(m, "spear").meta;
            var layout = Meta.Layout(m);
            int spear = layout.bench.items.FindIndex(p => p.defId == "spear");
            int sword = layout.grid.items.FindIndex(p => p.defId == "iron_sword");
            // Sword to the backpack, spear into its old spot.
            var moved = Board.TryMove(layout, new ItemRef(ContainerId.Grid, sword), ContainerId.Bench, 5, 0, Items.Lookup);
            var mi = Meta.SetLayout(m, moved.State);
            var l2 = Meta.Layout(mi);
            spear = l2.bench.items.FindIndex(p => p.defId == "spear");
            var moved2 = Board.TryMove(l2, new ItemRef(ContainerId.Bench, spear), ContainerId.Grid, 0, 0, Items.Lookup);
            var m3 = Meta.SetLayout(mi, moved2.State);
            CollectionAssert.AreEquivalent(new[] { "spear", "buckler" }, Meta.Kit(m3).Select(p => p.defId));
            Assert.AreEqual("spear", Meta.RunSetup(m3, Items.All).Kit.First(p => p.x == 0 && p.y == 0).defId);

            // A broken save (duplicates, unowned items, overlaps) is cleaned up: each owned item once.
            var broken = m3.Clone();
            broken.startGrid.Add(new PlacedItem("spear", 2, 0));
            broken.startGrid.Add(new PlacedItem("aegis", 1, 1));
            broken.backpack.Clear();
            var fixedLayout = Meta.Layout(broken);
            var all = fixedLayout.grid.items.Concat(fixedLayout.bench.items).Select(p => p.defId).ToList();
            CollectionAssert.AreEquivalent(new[] { "spear", "buckler", "iron_sword" }, all);
        }

        [Test]
        public void UpgradingAWeaponStartsRunsWithItAtThatLevel()
        {
            var m = Meta.New();
            Assert.AreEqual(MetaFailure.Materials, Meta.UpgradeGear(m, "iron_sword").error);
            Assert.AreEqual(MetaFailure.Locked, Meta.UpgradeGear(m, "buckler").error, "only weapons upgrade");
            Assert.AreEqual(MetaFailure.Locked, Meta.UpgradeGear(m, "spear").error, "must own it first");
            // Level 2: 2 Wood, 2 Metal, 1 Leather + 5 Renown. Level 3: 3 Wood, 3 Metal, 2 Leather, 1 Gem + 12 Renown.
            m.materials = Materials.Of(5, 5, 3, 0);
            m.renown = 4;
            Assert.AreEqual(MetaFailure.Renown, Meta.UpgradeGear(m, "iron_sword").error, "materials alone aren't enough");
            Assert.IsFalse(Meta.CanAffordGearUpgrade(m, "iron_sword"));
            m.renown = 17;
            Assert.IsTrue(Meta.CanAffordGearUpgrade(m, "iron_sword"));
            var (m1, e1) = Meta.UpgradeGear(m, "iron_sword");
            Assert.AreEqual(MetaFailure.None, e1);
            Assert.AreEqual(12, m1.renown);
            Assert.AreEqual(2, Meta.GearLevel(m1, "iron_sword"));
            Assert.AreEqual(2, Meta.RunSetup(m1, Items.All).Kit.First(p => p.defId == "iron_sword").Level);
            Assert.AreEqual(MetaFailure.Materials, Meta.UpgradeGear(m1, "iron_sword").error, "level 3 needs a gem");
            m1.materials = Materials.Add(m1.materials, Materials.Of(0, 0, 0, 1));
            var (m2, e2) = Meta.UpgradeGear(m1, "iron_sword");
            Assert.AreEqual(MetaFailure.None, e2);
            CollectionAssert.AreEqual(Materials.Of(0, 0, 0, 0), m2.materials);
            Assert.AreEqual(0, m2.renown);
            Assert.IsNull(Meta.NextGearUpgradeRenown(m2, "iron_sword"));
            Assert.AreEqual(3, Run.New(1, Meta.RunSetup(m2, Items.All)).board.grid.items.First(p => p.defId == "iron_sword").Level);
            Assert.AreEqual(MetaFailure.Maxed, Meta.UpgradeGear(m2, "iron_sword").error);
        }

        [Test]
        public void OldProfilesMoveTheirChosenGearIntoTheStartingGrid()
        {
            var old = new MetaState { version = 2, renown = 7 };
            old.gear = new System.Collections.Generic.List<string> { "spear", "buckler", "whetstone" };
            old.gearUnlocks = new System.Collections.Generic.List<string> { "spear", "whetstone" };
            old.items = new System.Collections.Generic.List<string> { "fire_bomb" };
            old.materials = null;
            var m = Meta.Migrate(old);
            Assert.AreEqual(Meta.Version, m.version);
            Assert.AreEqual(7, m.renown);
            var kit = Meta.Kit(m);
            Assert.IsTrue(kit.Any(p => p.defId == "spear" && p.x == 0 && p.y == 0));
            Assert.IsTrue(kit.Any(p => p.defId == "buckler" && p.x == 1 && p.y == 0));
            Assert.IsTrue(kit.Any(p => p.defId == "whetstone" && p.x == 1 && p.y == 2));
            var pack = Meta.Layout(m).bench.items.Select(p => p.defId).ToList();
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "fire_bomb" }, pack, "other owned items go in the backpack");
            CollectionAssert.AreEqual(Materials.Empty(), m.materials);
            Assert.IsNull(Meta.Migrate(new MetaState { version = 1 }), "too old to read");
            // An old pick that isn't owned falls back to the default.
            var stale = new MetaState { version = 2, gear = new System.Collections.Generic.List<string> { "blood_blade" } };
            Assert.AreEqual("iron_sword", Meta.Kit(Meta.Migrate(stale)).First(p => p.x == 0 && p.y == 0).defId);
        }

        [Test]
        public void SomeFightsDropMaterialsAndTheyAreKeptAfterTheRun()
        {
            Assert.IsTrue(Materials.IsEmpty(Materials.Possible("giant_spider", EnemyTier.Normal, 1)), "spiders drop nothing");
            CollectionAssert.AreEqual(Materials.Of(0, 0, 1), Materials.Possible("wolf", EnemyTier.Normal, 1));
            CollectionAssert.AreEqual(Materials.Of(0, 0, 2), Materials.Possible("alpha_wolf", EnemyTier.Elite, 1));
            CollectionAssert.AreEqual(Materials.Of(1, 0), Materials.Possible("old_tree", EnemyTier.Normal, 1));
            CollectionAssert.AreEqual(Materials.Of(0, 1), Materials.Possible("outlaw", EnemyTier.Normal, 1));
            CollectionAssert.AreEqual(Materials.Of(3, 0, 0, 1), Materials.Possible("tree_ent", EnemyTier.Boss, 1));
            Assert.AreEqual(0, Materials.GemChance(EnemyTier.Normal, 3), "normal fights never drop gems");
            Assert.AreEqual(0, Materials.GemChance(EnemyTier.Elite, 1), "act 1 elites don't drop gems");
            int with = Enemies.All.Count(e => !Materials.IsEmpty(Materials.Possible(e.Id, e.Tier, e.Acts.Length > 0 ? e.Acts[0] : 1)));
            Assert.That(with, Is.GreaterThan(0).And.LessThan(Enemies.All.Count()), "some enemies, not all");

            // Drops are a chance, rising with act and tier.
            foreach (var tier in new[] { EnemyTier.Normal, EnemyTier.Elite, EnemyTier.Boss })
                for (int act = 1; act < 3; act++)
                {
                    Assert.That(Materials.DropChance(tier, act + 1), Is.GreaterThanOrEqualTo(Materials.DropChance(tier, act)));
                    Assert.That(Materials.GemChance(tier, act + 1), Is.GreaterThanOrEqualTo(Materials.GemChance(tier, act)));
                }
            Assert.That(Materials.DropChance(EnemyTier.Normal, 1), Is.LessThan(100));
            Assert.That(Materials.DropChance(EnemyTier.Normal, 3), Is.GreaterThan(Materials.DropChance(EnemyTier.Normal, 1)));
            Assert.That(Materials.DropChance(EnemyTier.Elite, 1), Is.GreaterThan(Materials.DropChance(EnemyTier.Normal, 1)));

            // Rolls are deterministic and land near the stated chance.
            CollectionAssert.AreEqual(Materials.Roll(42, "old_tree", EnemyTier.Normal, 1), Materials.Roll(42, "old_tree", EnemyTier.Normal, 1));
            int hits1 = 0, hits3 = 0;
            for (uint s = 0; s < 2000; s++)
            {
                if (!Materials.IsEmpty(Materials.Roll(s, "old_tree", EnemyTier.Normal, 1))) hits1++;
                if (!Materials.IsEmpty(Materials.Roll(s, "old_tree", EnemyTier.Normal, 3))) hits3++;
            }
            Assert.That(hits1 / 20.0, Is.EqualTo(Materials.DropChance(EnemyTier.Normal, 1)).Within(5));
            Assert.That(hits3 / 20.0, Is.EqualTo(Materials.DropChance(EnemyTier.Normal, 3)).Within(5));
            Assert.IsTrue(Materials.IsEmpty(Materials.Roll(7, "giant_spider", EnemyTier.Normal, 3)));

            var run = Run.New(1);
            run.materials = Materials.Of(2, 1, 1, 1);
            run.phase = RunPhase.Dead;
            var meta = Meta.New();
            meta.materials = Materials.Of(1, 1);
            var (paid, _) = Meta.SettleRun(meta, run);
            CollectionAssert.AreEqual(Materials.Of(3, 2, 1, 1), paid.materials);
        }

        [Test]
        public void LockedItemsStayOutOfThePoolUntilUnlocked()
        {
            var m = Meta.New();
            Assert.IsFalse(Meta.ItemPool(m, Items.All).Contains("aegis"));
            m.materials = Materials.Of(0, 6, 2, 1);
            var (m1, err) = Meta.Craft(m, "aegis");
            Assert.AreEqual(MetaFailure.None, err);
            Assert.IsTrue(Meta.ItemPool(m1, Items.All).Contains("aegis"));
        }

        [Test]
        public void SettleRunPaysOnce()
        {
            var run = Run.New(1);
            run.stats.fightsWon = 5;
            run.stats.elitesWon = 1;
            run.phase = RunPhase.Dead;
            var (meta, settled) = Meta.SettleRun(Meta.New(), run);
            Assert.AreEqual(5 * 1 + 2, meta.renown);
            Assert.IsTrue(settled.settled);
            var (again, _) = Meta.SettleRun(meta, settled);
            Assert.AreEqual(meta.renown, again.renown);
            Assert.AreEqual(1, again.stats.runs);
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
