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
        public void CodeReferencedContentExists()
        {
            Assert.IsTrue(Enemies.All.Any(e => e.Id == Enemies.FirstFight), "the opening fight is missing");
            foreach (var slot in MetaData.GearSlots)
                foreach (var id in slot.Options.Where(o => o != "")) Assert.IsTrue(Items.Exists(id), $"gear option {id}");
            foreach (var (id, _) in MetaData.ItemUnlocks) Assert.IsTrue(Items.Exists(id), $"unlock {id}");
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
