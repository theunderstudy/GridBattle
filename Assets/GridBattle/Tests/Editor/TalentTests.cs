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
        public void ThePilgrimsKitHasAShieldButNoBlade()
        {
            // The staff is Blunt: a weapon, but not a Blade.
            var kit = new ItemGrid(3, 3, MetaData.DefaultStartGrid);
            CollectionAssert.AreEqual(new[] { "has_shield" }, Active(kit, 1));
            CollectionAssert.AreEqual(new[] { "has_shield" }, Active(kit, 3));
            // A gladius and buckler: the level-one Shield and Blade talents, then Sword and Board at level 2.
            var sword = G(3, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0));
            CollectionAssert.AreEqual(new[] { "has_shield", "has_sword" }, Active(sword, 1));
            CollectionAssert.AreEqual(new[] { "has_shield", "has_sword", "sword_and_board" }, Active(sword, 2));
            var locked = S(sword, 1, "sword_and_board");
            Assert.IsFalse(locked.Unlocked);
            StringAssert.Contains("Camp Level 2", locked.Reason);
        }

        [Test]
        public void SwappingItemsSwitchesTalents()
        {
            // Sword and Board stops once a second weapon goes in; Versatile starts (two weapon types).
            var g = G(3, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0), ("hunters_bow", 2, 0));
            CollectionAssert.AreEqual(new[] { "has_shield", "has_sword", "two_types" }, Active(g, 2));
            StringAssert.Contains("exactly one Weapon", S(g, 2, "sword_and_board").Reason);
            // Lone Blade: just the gladius, no shield.
            CollectionAssert.AreEqual(new[] { "has_sword", "lone_blade" }, Active(G(3, ("legion_gladius", 0, 0)), 3));
            // No weapons with a shield, then three shields.
            CollectionAssert.AreEqual(new[] { "has_shield", "no_weapons" }, Active(G(3, ("pilgrims_buckler", 0, 0)), 3));
            var three = G(3, ("pilgrims_buckler", 0, 0), ("pilgrims_buckler", 1, 0), ("pilgrims_buckler", 2, 0));
            CollectionAssert.AreEqual(new[] { "has_shield", "no_weapons", "three_shields" }, Active(three, 3));
            Assert.IsFalse(S(three, 2, "three_shields").Active, "level 3 talent");
        }

        [Test]
        public void ParentsMustHoldToo()
        {
            // Three shields plus a gladius: Three Shields needs No Weapons.
            var g = G(4, ("pilgrims_buckler", 0, 0), ("pilgrims_buckler", 1, 0), ("pilgrims_buckler", 2, 0), ("legion_gladius", 3, 0));
            var s = S(g, 3, "three_shields");
            Assert.IsFalse(s.Active);
            StringAssert.Contains("No Weapons", s.Reason);
            // Wide Blade needs a Blade two tiles wide: no Inferno blade is, so it stays off for a lone gladius.
            var wide = S(G(3, ("legion_gladius", 0, 0)), 3, "wide_blade");
            Assert.IsFalse(wide.Active);
            StringAssert.Contains("2 tiles wide", wide.Reason);
            Assert.IsTrue(S(G(3, ("legion_gladius", 0, 0)), 3, "lone_blade").Active);
            Assert.IsFalse(S(G(3, ("legion_gladius", 0, 0), ("pilgrims_buckler", 2, 0)), 3, "lone_blade").Active);
        }

        [Test]
        public void AdjacentBladesAndWeaponTypes()
        {
            Assert.IsTrue(S(G(3, ("leopard_claw", 0, 0), ("leopard_claw", 1, 0)), 2, "two_blades").Active);
            Assert.IsFalse(S(G(3, ("leopard_claw", 0, 0), ("leopard_claw", 2, 0)), 2, "two_blades").Active, "a gap between them");
            Assert.IsTrue(S(G(3, ("leopard_claw", 0, 0), ("leopard_claw", 1, 0), ("leopard_claw", 2, 0)), 3, "three_blades").Active);
            // Slashing, Ranged and Piercing touching: Arsenal.
            var mix = G(3, ("leopard_claw", 0, 0), ("hunters_bow", 1, 0), ("lions_fang", 2, 0));
            Assert.AreEqual(new[] { "Slashing", "Ranged", "Piercing", "Blunt", "Elemental", "Divine" },
                new[] { "leopard_claw", "hunters_bow", "lions_fang", "pilgrims_staff", "pitch_of_malebolge", "ray_of_the_empyrean" }.Select(id => Loadout.WeaponType(Items.Lookup(id))).ToArray());
            Assert.IsTrue(S(mix, 2, "three_types").Active);
            Assert.IsFalse(S(G(3, ("leopard_claw", 0, 0), ("hunters_bow", 2, 0)), 2, "three_types").Active, "only two types");
        }

        [Test]
        public void ActiveTalentsChangeTheBattle()
        {
            // Gladius and buckler at Camp Level 2: gladius 8 + 1 (Has a Blade) + 2 (Sword and Board); buckler 10 + 1 shield and 2 bash damage.
            var a = Fighter("A", 100, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0));
            var none = Battle.Preview(a, Items.Lookup);
            a.TalentLevel = 2;
            var p = Battle.Preview(a, Items.Lookup);
            Assert.AreEqual(none.Items[0].BonusDamage + 3, p.Items[0].BonusDamage);
            var r = Fight(a, Dummy(), 1);
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Damage && e.Side == 1 && e.Amount == 2), "the buckler bashes for 2");
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Shield && e.Side == 0 && e.Amount == 11), "the buckler gives 10 + 1 shield");
            // Enemies never get talents.
            Assert.IsFalse(Talents.ForBattle(a.Grid, 0, Items.Lookup).Any);
        }

        [Test]
        public void PairedBladesBleed()
        {
            var a = FighterW("A", 100, 3, ("leopard_claw", 0, 0), ("leopard_claw", 1, 0));
            a.TalentLevel = 2;
            var r = Fight(a, Dummy(), 1);
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Damage && e.Side == 1 && e.Kind == DamageKind.Bleed));
        }
    }
}
