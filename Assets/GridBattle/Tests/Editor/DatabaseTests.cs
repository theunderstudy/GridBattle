using System.Linq;
using GridBattle.Content;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>
    /// Checks the content the game actually ships: the GameDatabase asset (edited in GridBattle ▸ Encounter Editor).
    /// The other tests use the built-in content in Items.cs / Enemies.cs.
    /// </summary>
    public class DatabaseTests
    {
        private GameDatabase _db;

        [SetUp]
        public void Load()
        {
            _db = GameDatabase.Load();
            Assert.IsNotNull(_db, "Resources/GameDatabase.asset is missing");
            _db.Apply();
        }

        [TearDown]
        public void Reset()
        {
            Items.ResetToDefaults();
            Enemies.ResetToDefaults();
            Skills.ResetToDefaults();
        }

        [Test]
        public void NoMissingReferences()
        {
            Assert.IsFalse(_db.items.Any(i => i == null), "the database lists a deleted item");
            Assert.IsFalse(_db.enemies.Any(e => e == null), "the database lists a deleted encounter");
            foreach (var e in _db.enemies)
            {
                Assert.IsFalse(e.pool.Any(p => p == null), $"{e.id}: empty pool slot");
                foreach (var l in e.loadouts) Assert.IsFalse(l.items.Any(p => p.item == null), $"{e.id} {l.width}-wide: empty item slot");
            }
        }

        [Test]
        public void IdsAreUnique()
        {
            CollectionAssert.AllItemsAreUnique(Items.All.Select(i => i.Id));
            CollectionAssert.AllItemsAreUnique(Enemies.All.Select(e => e.Id));
        }

        [Test]
        public void ItemsAreValid() => CollectionAssert.IsEmpty(GridMath.ValidateItemDefs(Items.All));

        [Test]
        public void EncounterGridsAreValidAndArmed()
        {
            foreach (var e in Enemies.All)
            {
                Assert.IsNotEmpty(e.Acts, $"{e.Id} has no acts");
                foreach (var kv in e.Loadouts)
                {
                    CollectionAssert.IsEmpty(GridMath.ValidateGrid(new ItemGrid(kv.Key, 3, kv.Value), Items.Lookup), $"{e.Id} {kv.Key}-wide");
                    Assert.IsTrue(kv.Value.Any(p => Items.Get(p.defId).HasTag(Tag.Weapon)), $"{e.Id} {kv.Key}-wide has no weapon");
                }
            }
        }

        [Test]
        public void DatabaseItemsMatchTheBuiltInTagsAndTuning()
        {
            // The game plays the database, so tag and tuning changes must reach the assets, not just Items.cs.
            foreach (var d in Items.Defaults)
            {
                var a = Items.Get(d.Id);
                CollectionAssert.AreEquivalent(d.Tags, a.Tags, $"{d.Id} tags");
                Assert.AreEqual(d.Consumable, a.Consumable, $"{d.Id} consumable");
            }
            Assert.AreEqual(15, Items.Get("wolf_tail").Effects[0].Action.Pct);
            Assert.AreEqual(1000, Items.Get("ring_of_haste").Effects[0].Action.Ms);
            var trophy = Items.Get("hunters_trophy").Effects[0];
            Assert.AreEqual((Tag?)Tag.Weapon, trophy.TargetTag);
            Assert.AreEqual((Tag?)Tag.Natural, trophy.TargetTag2);
        }

        [Test]
        public void CodeReferencedContentExists()
        {
            foreach (var id in Enemies.OpeningFights) Assert.IsTrue(Enemies.All.Any(e => e.Id == id), $"opening fight {id} is missing");
            foreach (var id in MetaData.FreeItems) Assert.IsTrue(Items.Exists(id), $"free item {id}");
            foreach (var u in MetaData.Unlocks) Assert.IsTrue(Items.Exists(u.ItemId), $"unlock {u.ItemId}");
        }

        [Test]
        public void EveryActHasEnoughEncountersToBuildAMap()
        {
            for (int act = 1; act <= 3; act++)
            {
                Assert.GreaterOrEqual(Enemies.All.Count(e => e.Tier == EnemyTier.Normal && e.Acts.Contains(act)), 1, $"act {act} normals");
                Assert.GreaterOrEqual(Enemies.All.Count(e => e.Tier == EnemyTier.Elite && e.Acts.Contains(act)), 1, $"act {act} elites");
                Assert.GreaterOrEqual(Enemies.All.Count(e => e.Tier == EnemyTier.Boss && e.Acts.Contains(act)), 1, $"act {act} boss");
            }
            Assert.DoesNotThrow(() => Run.New(1));
        }
    }
}
