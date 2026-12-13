using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class ContentTests
    {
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
        public void EveryGearCombinationFitsTheStartingGrid()
        {
            var slots = MetaData.GearSlots;
            foreach (var a in slots[0].Options)
                foreach (var b in slots[1].Options)
                    foreach (var c in slots[2].Options)
                    {
                        var items = new[] { new PlacedItem(a, slots[0].X, slots[0].Y), new PlacedItem(b, slots[1].X, slots[1].Y),
                                            new PlacedItem(c, slots[2].X, slots[2].Y) }.Where(p => p.defId != "");
                        Assert.IsTrue(GridMath.IsValid(new ItemGrid(3, 3, items), Items.Lookup), $"{a}/{b}/{c}");
                    }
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
        public void MapPathsOnlyLinkNearbyNodes()
        {
            // 2 → 3: left reaches left+middle, right reaches middle+right.
            Assert.IsTrue(Run.Connected(0, 2, 0, 3)); Assert.IsTrue(Run.Connected(0, 2, 1, 3)); Assert.IsFalse(Run.Connected(0, 2, 2, 3));
            Assert.IsFalse(Run.Connected(1, 2, 0, 3)); Assert.IsTrue(Run.Connected(1, 2, 2, 3));
            // 3 → 2: the middle reaches both, the sides only their own side.
            Assert.IsTrue(Run.Connected(1, 3, 0, 2)); Assert.IsTrue(Run.Connected(1, 3, 1, 2));
            Assert.IsTrue(Run.Connected(0, 3, 0, 2)); Assert.IsFalse(Run.Connected(0, 3, 1, 2));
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
        public void ForestRunsOpenWithTheWolf()
        {
            var first = Run.New(11).map[0];
            Assert.AreEqual(1, first.choices.Count);
            Assert.AreEqual("wolf", first.choices[0].enemyId);
            var wolf = Enemies.Get("wolf").Loadouts[3].Select(p => p.defId).ToList();
            CollectionAssert.AreEquivalent(new[] { "wolf_fang", "wolf_tail" }, wolf);
        }
    }

    public class BoardTests
    {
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
        public void UpgradesCostRenownAndMaxOut()
        {
            var m = Meta.New();
            m.renown = 1000;
            var (m1, e1) = Meta.BuyUpgrade(m, UpgradeId.BroadShoulders);
            Assert.AreEqual(MetaFailure.None, e1);
            Assert.AreEqual(880, m1.renown);
            Assert.AreEqual(MetaFailure.Maxed, Meta.BuyUpgrade(m1, UpgradeId.BroadShoulders).error);
            Assert.AreEqual(4, Meta.RunSetup(m1, Items.All).GridWidth);
            Assert.AreEqual(MetaFailure.Renown, Meta.BuyUpgrade(Meta.New(), UpgradeId.Vigor).error);
        }

        [Test]
        public void OnlyTheSwordAndShieldAreFreeAndGearUnlocksCostRenown()
        {
            var m = Meta.New();
            CollectionAssert.AreEquivalent(new[] { "iron_sword", "buckler" }, Meta.Kit(m).Select(p => p.defId));
            Assert.AreEqual(MetaFailure.Locked, Meta.SelectGear(m, 0, "spear").error);
            Assert.AreEqual(MetaFailure.Renown, Meta.UnlockGear(m, 0, "spear").error);
            m.renown = 50;
            var (m1, err) = Meta.UnlockGear(m, 0, "spear");
            Assert.AreEqual(MetaFailure.None, err);
            Assert.AreEqual(40, m1.renown);
            Assert.AreEqual("spear", Meta.RunSetup(m1, Items.All).Kit[0].defId);
            Assert.AreEqual("iron_sword", Meta.Kit(Meta.SelectGear(m1, 0, "iron_sword").meta)[0].defId);
            Assert.AreEqual(MetaFailure.Owned, Meta.UnlockGear(m1, 0, "spear").error);
        }

        [Test]
        public void LockedItemsStayOutOfThePoolUntilUnlocked()
        {
            var m = Meta.New();
            Assert.IsFalse(Meta.ItemPool(m, Items.All).Contains("aegis"));
            m.renown = 30;
            var (m1, err) = Meta.UnlockItem(m, "aegis");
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
            Assert.AreEqual(5 * 2 + 4, meta.renown);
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
