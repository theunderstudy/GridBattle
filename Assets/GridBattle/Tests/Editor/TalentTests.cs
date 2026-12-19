using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    public class TalentTests
    {
        private static ItemGrid G(int w, params (string id, int x, int y)[] items) =>
            new ItemGrid(w, 3, items.Select(i => new PlacedItem(i.id, i.x, i.y)));

        private static TalentStatus S(ItemGrid g, int level, string id) =>
            Talents.Status(g, level, Items.Lookup).First(s => s.Def.Id == id);

        private static string[] Active(ItemGrid g, int level) =>
            Talents.Status(g, level, Items.Lookup).Where(s => s.Active).Select(s => s.Def.Id).OrderBy(x => x).ToArray();

        [Test]
        public void TheChartMatchesTheSketch()
        {
            Assert.AreEqual(12, Talents.All.Length);
            Assert.AreEqual(3, Talents.All.Count(t => t.Level == 1));
            CollectionAssert.AreEquivalent(new[] { "has_shield", "has_sword" }, Talents.Get("sword_and_board").Parents);
            Assert.AreEqual("has_sword", Talents.Get("lone_blade").Parents.Single());
            foreach (var t in Talents.All)
                foreach (var p in t.Parents) Assert.Less(Talents.Get(p).Level, t.Level, $"{t.Id} comes after {p}");
            Assert.AreEqual(Talents.All.Length, Talents.All.Select(t => (t.Row, t.Col)).Distinct().Count(), "one card per chart cell");
        }

        [Test]
        public void TheStartingKitHasTheLevelOneShieldAndBladeTalents()
        {
            var kit = new ItemGrid(3, 3, MetaData.DefaultStartGrid);
            CollectionAssert.AreEqual(new[] { "has_shield", "has_sword" }, Active(kit, 1));
            // At level 2, Sword and Board turns on: one Blade, one Shield, nothing else.
            CollectionAssert.AreEqual(new[] { "has_shield", "has_sword", "sword_and_board" }, Active(kit, 2));
            var locked = S(kit, 1, "sword_and_board");
            Assert.IsFalse(locked.Unlocked);
            StringAssert.Contains("Camp Level 2", locked.Reason);
        }

        [Test]
        public void SwappingItemsSwitchesTalents()
        {
            // Sword and Board stops once a second Weapon goes in; Versatile starts (two weapon types).
            var g = G(3, ("iron_sword", 0, 0), ("buckler", 1, 0), ("shortbow", 2, 0));
            CollectionAssert.AreEqual(new[] { "has_shield", "has_sword", "two_types" }, Active(g, 2));
            StringAssert.Contains("exactly one Weapon", S(g, 2, "sword_and_board").Reason);
            // Lone Blade: just the sword, no shield.
            CollectionAssert.AreEqual(new[] { "has_sword", "lone_blade" }, Active(G(3, ("iron_sword", 0, 0)), 3));
            // No weapons with a shield, then three shields.
            CollectionAssert.AreEqual(new[] { "has_shield", "no_weapons" }, Active(G(3, ("buckler", 0, 0)), 3));
            var three = G(3, ("buckler", 0, 0), ("buckler", 1, 0), ("buckler", 2, 0));
            CollectionAssert.AreEqual(new[] { "has_shield", "no_weapons", "three_shields" }, Active(three, 3));
            Assert.IsFalse(S(three, 2, "three_shields").Active, "level 3 talent");
        }

        [Test]
        public void ParentsMustHoldToo()
        {
            // Three shields plus a sword: Three Shields needs No Weapons.
            var g = G(4, ("buckler", 0, 0), ("buckler", 1, 0), ("buckler", 2, 0), ("iron_sword", 3, 0));
            var s = S(g, 3, "three_shields");
            Assert.IsFalse(s.Active);
            StringAssert.Contains("No Weapons", s.Reason);
            // Wide Blade needs Lone Blade: a Greataxe with a shield isn't enough.
            Assert.IsTrue(S(G(3, ("greataxe", 0, 0)), 3, "wide_blade").Active);
            Assert.IsFalse(S(G(3, ("greataxe", 0, 0), ("buckler", 2, 0)), 3, "wide_blade").Active);
        }

        [Test]
        public void AdjacentBladesAndWeaponTypes()
        {
            Assert.IsTrue(S(G(3, ("dagger", 0, 0), ("dagger", 1, 0)), 2, "two_blades").Active);
            Assert.IsFalse(S(G(3, ("dagger", 0, 0), ("dagger", 2, 0)), 2, "two_blades").Active, "a gap between them");
            Assert.IsTrue(S(G(3, ("dagger", 0, 0), ("dagger", 1, 0), ("dagger", 2, 0)), 3, "three_blades").Active);
            // Blade, Ranged and a Spear (Melee) touching: Arsenal.
            var mix = G(3, ("dagger", 0, 0), ("shortbow", 1, 0), ("spear", 2, 0));
            Assert.AreEqual(new[] { "Blade", "Ranged", "Melee", "Natural" },
                new[] { "dagger", "shortbow", "spear", "oaken_club" }.Select(id => Loadout.WeaponType(Items.Lookup(id))).ToArray());
            Assert.IsTrue(S(mix, 2, "three_types").Active);
            Assert.IsFalse(S(G(3, ("dagger", 0, 0), ("shortbow", 2, 0)), 2, "three_types").Active, "only two types");
        }

        [Test]
        public void ActiveTalentsChangeTheBattle()
        {
            // Starting kit at Camp Level 2: sword 8 + 1 (Has a Blade) + 2 (Sword and Board); buckler 4 + 1 shield and 2 bash damage.
            var a = Fighter("A", 100, ("iron_sword", 0, 0), ("buckler", 1, 0));
            var none = Battle.Preview(a, Items.Lookup);
            a.TalentLevel = 2;
            var p = Battle.Preview(a, Items.Lookup);
            Assert.AreEqual(none.Items[0].BonusDamage + 3, p.Items[0].BonusDamage);
            var r = Fight(a, Dummy(), 1);
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Damage && e.Side == 1 && e.Amount == 2), "the buckler bashes for 2");
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Shield && e.Side == 0 && e.Amount == 5), "the buckler gives 4 + 1 shield");
            // Enemies never get talents.
            Assert.IsFalse(Talents.ForBattle(a.Grid, 0, Items.Lookup).Any);
        }

        [Test]
        public void PairedBladesBleed()
        {
            var a = FighterW("A", 100, 3, ("dagger", 0, 0), ("dagger", 1, 0));
            a.TalentLevel = 2;
            var r = Fight(a, Dummy(), 1);
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Damage && e.Side == 1 && e.Kind == DamageKind.Bleed));
        }
    }
}
