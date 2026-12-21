using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>Tag synergies (design note 23): counting tags on the grid and the bonuses in battle.</summary>
    public class SynergyTests
    {
        private static ItemDef D(string id, Tag[] tags, int cd, params Effect[] fx) =>
            new ItemDef { Id = id, Name = id, W = 1, H = 1, Tags = tags, Cooldown = cd, Price = 1, Description = "", Effects = fx };

        private static Effect OnFire(GameAction a, Target t = Target.Default) => new Effect { Trigger = Trigger.OnFire, Action = a, Target = t };

        private static readonly Dictionary<string, ItemDef> Test = new Dictionary<string, ItemDef>
        {
            { "slash", D("slash", new[] { Tag.Physical, Tag.Slashing }, 1000, OnFire(GameAction.Damage(5))) },
            { "fire", D("fire", new[] { Tag.Fire }, 1000, OnFire(GameAction.Burn(1))) },
            { "spark", D("spark", new[] { Tag.Lightning }, 1000, OnFire(GameAction.Damage(1))) },
            { "shield", D("shield", new[] { Tag.Shield }, 0) },
            { "plate", D("plate", new[] { Tag.Armour }, 0) },
            { "healer", D("healer", new[] { Tag.Elemental }, 2500, OnFire(GameAction.Heal(1))) },
            { "elem", D("elem", new[] { Tag.Elemental }, 0) },
            { "bleeder", D("bleeder", new[] { Tag.Physical }, 1000, OnFire(GameAction.Bleed(10))) },
            { "demon", D("demon", new[] { Tag.Demonic }, 1000, OnFire(GameAction.Damage(3))) },
            { "hitter", D("hitter", new[] { Tag.Physical }, 1000, OnFire(GameAction.Damage(10))) },
        };

        private static ItemDef Get(string id) => Test.TryGetValue(id, out var d) ? d : Items.Get(id);

        private static FighterInput P(params (string id, int x, int y)[] items)
        {
            var f = Fighter("P", 1000, items);
            f.Synergies = true;
            return f;
        }

        private static BattleResult FightT(FighterInput a, FighterInput b) => Battle.Simulate(a, b, new BattleOptions { Seed = 1, GetDef = Get });

        private static ItemGrid Grid(params string[] ids) => new ItemGrid(6, 3, ids.Select((id, i) => new PlacedItem(id, i % 6, i / 6)));

        [Test]
        public void OnlyListedTagsCountOncePerItem()
        {
            var c = Synergies.Counts(Grid("slash", "slash", "fire", "spark"), Get);
            Assert.AreEqual(2, c[Tag.Slashing]);
            Assert.AreEqual(2, c[Tag.Physical]);
            Assert.AreEqual(0, c[Tag.Elemental], "Fire and Lightning don't imply Elemental");
            Assert.AreEqual(1, c[Tag.Fire]);
            var active = Synergies.Active(Grid("slash", "slash"), Get).Select(s => s.Id).ToList();
            CollectionAssert.AreEquivalent(new[] { "slashing_2", "physical_2" }, active);
        }

        [Test]
        public void EveryChartTagHasARowAndCountsAreOneToSix()
        {
            foreach (var s in Synergies.All)
            {
                Assert.IsTrue(TagRules.IsValid(s.Tag), s.Id);
                Assert.That(s.Count, Is.InRange(1, Synergies.MaxCount), s.Id);
            }
            Assert.AreEqual(Synergies.All.Length, Synergies.All.Select(s => (s.Tag, s.Count)).Distinct().Count());
        }

        [Test]
        public void EnemiesAndPlainFightersGetNoSynergies()
        {
            var plain = FightT(Fighter("A", 100, ("slash", 0, 0), ("slash", 1, 0)), Dummy());
            Assert.IsFalse(plain.Events.Any(e => e.Type == SimEventType.DotApplied), "no Slashing 2 bleed without Synergies");
        }

        [Test]
        public void Slashing2AddsBleed()
        {
            var r = FightT(P(("slash", 0, 0), ("slash", 1, 0)), Dummy());
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.DotApplied && e.DotIsBleed && e.Side == 1 && e.Amount == 1));
        }

        [Test]
        public void Shield2GivesStartingBlockPerShield()
        {
            var r = FightT(P(("shield", 0, 0), ("shield", 1, 0)), Dummy());
            Assert.AreEqual(6, r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0 && e.T == 0).Amount);
        }

        [Test]
        public void Armour2ReducesPhysicalHits()
        {
            var r = FightT(P(("plate", 0, 0), ("plate", 1, 0)), Fighter("E", 1000, ("hitter", 0, 0)));
            Assert.AreEqual(8, Damage(r, 0).First(e => e.Kind == DamageKind.Hit).Amount);
        }

        [Test]
        public void HealingOnlyReducesBleedWithElemental2()
        {
            var without = FightT(Fighter("A", 100, ("bleeder", 0, 0)), P(("healer", 0, 0)));
            Assert.IsFalse(without.Events.Any(e => e.Type == SimEventType.BleedReduced));
            var with = FightT(Fighter("A", 100, ("bleeder", 0, 0)), P(("healer", 0, 0), ("elem", 1, 0)));
            Assert.IsTrue(with.Events.Any(e => e.Type == SimEventType.BleedReduced && e.Side == 1));
        }

        [Test]
        public void Demonic4DoublesDemonicDamage()
        {
            var r = FightT(P(("demon", 0, 0), ("demon", 1, 0), ("demon", 2, 0), ("demon", 3, 0)), Dummy());
            Assert.AreEqual(6, Damage(r, 1).First(e => e.Kind == DamageKind.Hit).Amount);
        }

        [Test]
        public void Lightning2ChargesFaster()
        {
            var p = Battle.Preview(P(("spark", 0, 0), ("spark", 1, 0)), Get);
            Assert.AreEqual(15, p.Items[0].SpeedPct);
        }

        [Test]
        public void Fire4AddsBurn()
        {
            var r = FightT(P(("fire", 0, 0), ("fire", 1, 0), ("fire", 2, 0), ("fire", 3, 0)), Dummy());
            Assert.AreEqual(3, r.Events.First(e => e.Type == SimEventType.DotApplied && e.Side == 1).Amount);
        }

        [Test]
        public void Ranged5MakesPhysicalWeaponsFireTwice()
        {
            var grid = P(("hunters_bow", 0, 0), ("hunters_bow", 1, 0), ("hunters_quiver", 2, 0), ("hunters_quiver", 3, 0), ("chirons_longbow", 4, 0), ("hitter", 5, 0));
            var r = FightT(grid, Dummy());
            int hitter = r.ItemIndex.First(kv => kv.Value.Side == 0 && kv.Value.DefId == "hitter").Key;
            Assert.AreEqual(2, r.Events.Count(e => e.Type == SimEventType.Fire && e.Uid == hitter && e.T == 1000));
        }

        [Test]
        public void Physical4AddsAnotherTenPercentCrit()
        {
            var id = Items.All.First(d => d.Tags.Contains(Tag.Physical)).Id;
            ItemGrid Grid(int n) => new ItemGrid(9, 3, Enumerable.Range(0, n).Select(x => new PlacedItem(id, x * 2, 0)));
            Assert.AreEqual(0, Synergies.ForBattle(Grid(1), Items.Lookup).PhysicalCritPct);
            Assert.AreEqual(10, Synergies.ForBattle(Grid(3), Items.Lookup).PhysicalCritPct);
            Assert.AreEqual(20, Synergies.ForBattle(Grid(4), Items.Lookup).PhysicalCritPct);
        }
    }
}
