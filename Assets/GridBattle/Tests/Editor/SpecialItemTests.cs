using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>Fire against shield, and the special items: Ballista, Metal Polish, Vampire Tooth, Horse, Scabbard, Iron Band.</summary>
    public class SpecialItemTests
    {
        private static readonly Dictionary<string, ItemDef> Test = new Dictionary<string, ItemDef>
        {
            { "torch", new ItemDef { Id = "torch", Name = "torch", W = 1, H = 1, Tags = new[] { Tag.Magic }, Cooldown = 1000, Description = "",
                Effects = new[] { new Effect { Trigger = Trigger.OnFire, Action = GameAction.Burn(3) } } } },
            { "plate", new ItemDef { Id = "plate", Name = "plate", W = 1, H = 1, Tags = new[] { Tag.Armor }, Cooldown = 0, Description = "",
                Effects = new[] { new Effect { Trigger = Trigger.OnBattleStart, Action = GameAction.Shield(5) } } } },
        };

        private static ItemDef Get(string id) => Test.TryGetValue(id, out var d) ? d : Items.Get(id);

        private static BattleResult FightT(FighterInput a, FighterInput b) => Battle.Simulate(a, b, new BattleOptions { Seed = 1, GetDef = Get });

        private static int Uid(BattleResult r, int side, string id) => r.ItemIndex.First(kv => kv.Value.Side == side && kv.Value.DefId == id).Key;

        [Test]
        public void BurnDealsDoubleDamageToShield()
        {
            var r = FightT(Fighter("A", 100, ("torch", 0, 0)), Fighter("B", 1000, ("plate", 0, 0)));
            var burns = Damage(r, 1).Where(e => e.Kind == DamageKind.Burn).Take(2).Select(e => (e.T, e.Amount, e.Blocked)).ToList();
            // 3 Burn against 5 Shield: 3 points blocked, using up 5 shield (it would take 6). Next tick has no shield left.
            CollectionAssert.AreEqual(new[] { (1500, 3, 3), (2000, 2, 0) }, burns);
        }

        [Test]
        public void BallistaChargesWhenArmourTriggers()
        {
            var alone = Fight(Fighter("A", 100, ("ballista", 0, 0)), Dummy());
            Assert.AreEqual(10000, FireTimes(alone, 0, "ballista")[0]);
            // The helm triggers at battle start: 1s of charge.
            var helm = Fight(Fighter("A", 100, ("ballista", 0, 0), ("iron_helm", 2, 0)), Dummy());
            Assert.AreEqual(9000, FireTimes(helm, 0, "ballista")[0]);
            Assert.AreEqual(40, Damage(helm, 1)[0].Amount);
        }

        [Test]
        public void MetalPolishSlowsAnEnemyItemWhenArmourTriggers()
        {
            var r = Fight(Fighter("A", 100, ("metal_polish", 0, 0), ("iron_helm", 2, 0)), Fighter("B", 100, ("iron_sword", 0, 0)));
            var slow = r.Events.First(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Slow);
            Assert.AreEqual((0, 1, 500), (slow.T, slow.Side, slow.Ms));
            var none = Fight(Fighter("A", 100, ("metal_polish", 0, 0), ("amulet_of_vigor", 2, 0)), Fighter("B", 100, ("iron_sword", 0, 0)));
            Assert.IsFalse(none.Events.Any(e => e.Type == SimEventType.ItemStatus), "jewelry isn't armour");
        }

        [Test]
        public void VampireToothHealsForTheEnemysBleed()
        {
            var a = Fighter("A", 100, ("wolf_fang", 0, 0), ("vampire_tooth", 1, 0));
            a.Hp = 50;
            var r = Fight(a, Dummy());
            int tooth = Uid(r, 0, "vampire_tooth");
            var heals = r.Events.Where(e => e.Type == SimEventType.Heal && e.SourceUid == tooth).Take(2).Select(e => (e.T, e.Amount));
            CollectionAssert.AreEqual(new[] { (3000, 1), (6000, 2) }, heals);
        }

        [Test]
        public void HorseChargesAdjacentMeleeWeaponsOnly()
        {
            var r = Fight(Fighter("A", 100, ("horse", 1, 0), ("oaken_club", 3, 0), ("shortbow", 0, 0)), Dummy());
            int horse = Uid(r, 0, "horse");
            var charged = r.Events.Where(e => e.Type == SimEventType.Charge && e.SourceUid == horse).Select(e => r.ItemIndex[e.Uid].DefId).Distinct();
            CollectionAssert.AreEqual(new[] { "oaken_club" }, charged);
        }

        [Test]
        public void ScabbardBonusFadesEachFire()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("scabbard", 1, 0)), Dummy());
            CollectionAssert.AreEqual(new[] { 14, 13, 12 }, Damage(r, 1).Take(3).Select(e => e.Amount));
            Assert.AreEqual(6, Battle.Preview(Fighter("A", 100, ("iron_sword", 0, 0), ("scabbard", 1, 0)), Items.Lookup).Items[0].BonusDamage);
        }

        [Test]
        public void IronBandMakesAdjacentMeleeWeaponsSlow()
        {
            var club = Fight(Fighter("A", 100, ("oaken_club", 0, 0), ("iron_band", 2, 0)), Fighter("B", 100, ("tower_shield", 0, 0)));
            var slow = club.Events.First(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Slow);
            Assert.AreEqual((6000, 1, 1000), (slow.T, slow.Side, slow.Ms));
            var sword = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("iron_band", 1, 0)), Fighter("B", 100, ("tower_shield", 0, 0)));
            var swordSlow = sword.Events.First(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Slow);
            Assert.AreEqual((4000, 1, 1000), (swordSlow.T, swordSlow.Side, swordSlow.Ms), "Blades count too (note 18)");
            var bow = Fight(Fighter("A", 100, ("shortbow", 0, 0), ("iron_band", 1, 0)), Fighter("B", 100, ("tower_shield", 0, 0)));
            Assert.IsFalse(bow.Events.Any(e => e.Type == SimEventType.ItemStatus), "Ranged doesn't count");
        }

        [Test]
        public void MeleeWeaponsAreTagged()
        {
            foreach (var d in Items.All.Where(d => d.HasTag(Tag.Melee))) Assert.IsTrue(d.HasTag(Tag.Weapon) && !d.HasTag(Tag.Ranged), d.Id);
            foreach (var id in new[] { "shortbow", "crossbow", "fire_staff", "throwing_axes", "longbow", "dragonbone_bow", "ballista" })
                Assert.IsFalse(Items.Get(id).HasTag(Tag.Melee), id);
            Assert.IsTrue(Items.Get("iron_sword").HasTag(Tag.Melee));
            Assert.IsTrue(Items.Get("vampire_tooth").HasTag(Tag.Melee));
        }
    }
}
