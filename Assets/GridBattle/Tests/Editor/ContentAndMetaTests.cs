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
