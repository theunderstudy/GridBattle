using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class MergeTests
    {
        private static DefLookup Get => Items.Lookup;

        [Test]
        public void LevelTwoDoublesNumbersButNotCooldown()
        {
            var baseDef = Items.Get("legion_gladius");
            var l2 = ItemLevels.ForLevel(baseDef, 2);
            var l3 = ItemLevels.ForLevel(baseDef, 3);
            Assert.AreEqual(baseDef.Effects[0].Action.Amount * 2, l2.Effects[0].Action.Amount);
            Assert.AreEqual(baseDef.Effects[0].Action.Amount * 4, l3.Effects[0].Action.Amount);
            Assert.AreEqual(baseDef.Cooldown, l3.Cooldown);
            Assert.AreEqual(baseDef.Price * 2, l2.Price);
            Assert.AreSame(baseDef, ItemLevels.ForLevel(baseDef, 1));
        }

        [Test]
        public void LevellingKeepsTheInfernoFields()
        {
            var horn = ItemLevels.ForLevel(Items.Get("minotaur_horn"), 2);
            Assert.IsTrue(horn.Effects[0].Action.Pierce, "pierce survives");
            Assert.AreEqual(7, horn.MinCircle);
            var cudgel = ItemLevels.ForLevel(Items.Get("giants_cudgel"), 2);
            Assert.AreEqual(Exclusivity.Elite, cudgel.Exclusive);
            Assert.AreEqual(30, cudgel.Effects[0].Action.Amount, "shatter doubles too");
            Assert.AreEqual(1, ItemLevels.ForLevel(Items.Get("light_of_the_noble_castle"), 3).ShopCircle);
        }

        [Test]
        public void LevelTwoGladiusHitsTwiceAsHard()
        {
            var me = H.Fighter("Me", 100, ("legion_gladius", 0, 0));
            me.Grid.items[0].level = 2;
            var r = H.Fight(me, H.Dummy());
            int baseHit = Items.Get("legion_gladius").Effects[0].Action.Amount;
            var hit = r.Events.First(e => e.Type == SimEventType.Damage && !e.Crit && r.ItemIndex.TryGetValue(e.SourceUid, out var src) && src.Side == 0);
            Assert.AreEqual(baseHit * 2, hit.Amount, "Amount is the whole hit, Block included");
        }

        [Test]
        public void TwoIdenticalItemsMergeIntoTheGridOne()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("whetstone", 0, 0));
            b.bench.items.Add(new PlacedItem("whetstone", 2, 1));
            var m = Board.AutoMerge(b, new ItemRef(ContainerId.Bench, 0));
            Assert.AreEqual(1, m.Merges);
            Assert.AreEqual(1, m.State.grid.items.Count);
            Assert.AreEqual(0, m.State.bench.items.Count);
            Assert.AreEqual(2, m.State.grid.items[0].Level);
            Assert.AreEqual(new ItemRef(ContainerId.Grid, 0), m.Ref);
            Assert.AreEqual(1, b.bench.items.Count, "input board must not be mutated");
        }

        [Test]
        public void DifferentLevelsDoNotMergeButChainsDo()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("whetstone", 0, 0, 2));
            b.bench.items.Add(new PlacedItem("whetstone", 0, 0));
            Assert.AreEqual(0, Board.AutoMerge(b).Merges);

            var added = Board.AddAndMerge(b, "whetstone", Get);
            Assert.IsNotNull(added);
            var all = added.State.grid.items.Concat(added.State.bench.items).ToList();
            Assert.AreEqual(1, all.Count, "1+1 makes a level 2, which merges with the existing level 2");
            Assert.AreEqual(3, all[0].Level);
        }

        [Test]
        public void MaxLevelItemsStayApart()
        {
            var b = Board.Create(3, 4);
            b.grid.items.Add(new PlacedItem("whetstone", 0, 0, ItemLevels.MaxLevel));
            b.grid.items.Add(new PlacedItem("whetstone", 1, 0, ItemLevels.MaxLevel));
            Assert.AreEqual(0, Board.AutoMerge(b).Merges);
        }

        [Test]
        public void AFullBoardStillTakesAnItemThatMerges()
        {
            var b = Board.Create(1, 1);
            b.grid.items.Add(new PlacedItem("legion_gladius", 0, 0)); // 1x3: fills the 1-wide grid
            b.bench.items.Add(new PlacedItem("lions_fang", 0, 0));    // 1x3: fills the 1-wide bench
            var r = Board.AddAndMerge(b, "legion_gladius", Get);
            Assert.IsNotNull(r);
            Assert.AreEqual(2, r.State.grid.items[0].Level);
            Assert.IsNull(Board.AddAndMerge(b, "pilgrims_buckler", Get));
        }

        [Test]
        public void MergedItemsSellForTheirLevelValue()
        {
            var def = Items.Get("legion_gladius");
            Assert.AreEqual(Run.SellPrice(def) * 2, Run.SellPrice(ItemLevels.ForLevel(def, 2)), 1);
        }

        [Test]
        public void LevelSurvivesSaveRoundTrip()
        {
            var p = new PlacedItem("whetstone", 1, 2, 3);
            var back = UnityEngine.JsonUtility.FromJson<PlacedItem>(UnityEngine.JsonUtility.ToJson(p));
            Assert.AreEqual(3, back.Level);
            Assert.AreEqual(1, UnityEngine.JsonUtility.FromJson<PlacedItem>("{\"defId\":\"whetstone\",\"x\":0,\"y\":0}").Level);
        }
    }
}
