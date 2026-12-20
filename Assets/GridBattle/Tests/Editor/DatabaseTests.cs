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
            DropTables.ResetToDefaults();
        }

        [Test]
        public void NoMissingReferences()
        {
            Assert.IsFalse(_db.items.Any(i => i == null), "the database lists a deleted item");
            Assert.IsFalse(_db.enemies.Any(e => e == null), "the database lists a deleted encounter");
            Assert.IsNotNull(_db.dropTable, "the database has no drop table");
            foreach (var b in _db.dropTable.bands) Assert.IsFalse(b.items.Any(i => i == null), $"drop band {b.label}: empty item slot");
            foreach (var e in _db.enemies)
            {
                Assert.IsFalse(e.pool.Any(p => p == null), $"{e.id}: empty pool slot");
                Assert.IsFalse(e.extraLoot.Any(p => p == null), $"{e.id}: empty extra loot slot");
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
                Assert.That(e.Circle, Is.InRange(0, 9), $"{e.Id} circle");
                foreach (var kv in e.Loadouts)
                {
                    CollectionAssert.IsEmpty(GridMath.ValidateGrid(new ItemGrid(kv.Key, 3, kv.Value), Items.Lookup), $"{e.Id} {kv.Key}-wide");
                    Assert.IsTrue(kv.Value.Any(p => Items.Get(p.defId).DealsDamage), $"{e.Id} {kv.Key}-wide has nothing that deals damage");
                }
            }
        }

        [Test]
        public void DatabaseContentMatchesTheBuiltInTagsAndTuning()
        {
            // The game plays the database, so tag and tuning changes must reach the assets, not just Items.cs.
            foreach (var d in Items.Defaults)
            {
                var a = Items.Get(d.Id);
                CollectionAssert.AreEquivalent(d.Tags, a.Tags, $"{d.Id} tags");
                Assert.AreEqual((d.MinCircle, d.Exclusive, d.ShopCircle, d.UsesPerBattle, d.Consumable),
                    (a.MinCircle, a.Exclusive, a.ShopCircle, a.UsesPerBattle, a.Consumable), $"{d.Id} gating");
            }
            Assert.IsTrue(Items.Get("minotaur_horn").Effects[0].Action.Pierce, "pierce reaches the asset");
            Assert.AreEqual(ActionType.Shatter, Items.Get("giants_cudgel").Effects[0].Action.Type);
            Assert.AreEqual((Trigger.OnEnemyFire, Target.TriggerItem), (Items.Get("desert_sands").Effects[0].Trigger, Items.Get("desert_sands").Effects[0].Target));
            var quiver = Items.Get("hunters_quiver").Effects[0];
            Assert.AreEqual((Tag?)Tag.Ranged, quiver.TargetTag);
            foreach (var d in Enemies.Defaults)
            {
                var a = Enemies.Get(d.Id);
                Assert.AreEqual((d.Tier, d.Circle), (a.Tier, a.Circle), d.Id);
                CollectionAssert.AreEqual(d.ExtraLoot, a.ExtraLoot, $"{d.Id} extra loot");
            }
            Assert.AreEqual(DropTables.Defaults.Length, DropTables.Player.Length, "drop bands");
            for (int i = 0; i < DropTables.Defaults.Length; i++)
            {
                var d = DropTables.Defaults[i]; var a = DropTables.Player[i];
                Assert.AreEqual((d.Label, d.MinCircle, d.MaxCircle), (a.Label, a.MinCircle, a.MaxCircle), $"band {i}");
                CollectionAssert.AreEqual(d.Weights, a.Weights, $"band {d.Label} weights");
                CollectionAssert.AreEqual(d.Items, a.Items, $"band {d.Label} items");
            }
        }

        [Test]
        public void TheDropTableAssetIsValid() => CollectionAssert.IsEmpty(DropTables.Validate(DropTables.Player, Items.Lookup));

        [Test]
        public void CodeReferencedContentExists()
        {
            foreach (var id in MetaData.FreeItems) Assert.IsTrue(Items.Exists(id), $"free item {id}");
            foreach (var e in Enemies.All) foreach (var id in e.ExtraLoot) Assert.IsTrue(Items.Exists(id), $"{e.Id} extra loot {id}");
        }

        [Test]
        public void EveryCircleHasEnoughEncountersToBuildAMap()
        {
            foreach (var t in Run.Act1Steps)
            {
                int fights = t.Types.Count(n => n == NodeType.Fight), elites = t.Types.Count(n => n == NodeType.Elite), bosses = t.Types.Count(n => n == NodeType.Boss);
                Assert.GreaterOrEqual(Enemies.All.Count(e => e.Tier == EnemyTier.Normal && e.Circle == t.Circle), fights, $"{t.Label} normals");
                Assert.GreaterOrEqual(Enemies.All.Count(e => e.Tier == EnemyTier.Elite && e.Circle == t.Circle), elites, $"{t.Label} elites");
                Assert.GreaterOrEqual(Enemies.All.Count(e => e.Tier == EnemyTier.Boss && e.Circle == t.Circle), bosses, $"{t.Label} boss");
            }
            Assert.DoesNotThrow(() => Run.New(1));
        }
    }
}
