using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>The Iron Sword's camp upgrade tree: buying rules, costs, and what each node does in battle.</summary>
    public class GearTreeTests
    {
        private static MetaState Rich()
        {
            var m = Meta.New();
            m.materials = Materials.Of(99, 99, 99, 99);
            return m;
        }

        private static MetaState Buy(MetaState m, params string[] ids)
        {
            foreach (var id in ids)
            {
                var (next, err) = Meta.BuyGearNode(m, id);
                Assert.AreEqual(MetaFailure.None, err, id);
                m = next;
            }
            return m;
        }

        private static FighterInput Sword(MetaState m, params (string id, int x, int y)[] extra)
        {
            var f = Fighter("A", 1000, new[] { ("iron_sword", 0, 0) }.Concat(extra).ToArray());
            f.Gear = Meta.Gear(m);
            f.Grid.items[0].starter = true; // the starting item
            return f;
        }

        [Test]
        public void TheSwordTreeMatchesTheSketch()
        {
            var tree = GearTrees.For("iron_sword");
            Assert.AreEqual(7, tree.Count);
            string[] P(string id) => GearTrees.Get(id).Parents;
            CollectionAssert.IsEmpty(P("sword_bleed"));
            CollectionAssert.IsEmpty(P("sword_speed"));
            CollectionAssert.IsEmpty(P("sword_damage"));
            CollectionAssert.AreEqual(new[] { "sword_speed" }, P("sword_stun"));
            CollectionAssert.AreEqual(new[] { "sword_damage" }, P("sword_crit"));
            CollectionAssert.AreEqual(new[] { "sword_bleed" }, P("sword_double_charge"));
            CollectionAssert.AreEquivalent(new[] { "sword_stun", "sword_double_charge" }, P("sword_twin"));
            foreach (var id in new[] { "sword_bleed", "sword_speed", "sword_damage", "sword_crit" })
                Assert.AreEqual(3, GearTrees.Get(id).MaxRank, id + " is tiered");
        }

        [Test]
        public void CostsStartCheapAndRiseTowardsTheEnd()
        {
            int Total(int[] c) => c.Sum();
            foreach (var n in GearTrees.For("iron_sword"))
                for (int r = 1; r < n.MaxRank; r++)
                    Assert.Greater(Total(n.Costs[r]), Total(n.Costs[r - 1]), $"{n.Id} tier {r + 1} costs more");
            Assert.AreEqual(1, Total(GearTrees.Get("sword_damage").Costs[0]), "first tier is one material");
            int firstRow = GearTrees.For("iron_sword").Where(n => n.Row == 0).Max(n => Total(n.Costs[0]));
            int deeper = GearTrees.For("iron_sword").Where(n => n.Row > 0).Min(n => Total(n.Costs[0]));
            Assert.Greater(deeper, firstRow, "deeper nodes cost more than the top row");
            Assert.AreEqual(15, Total(GearTrees.Get("sword_twin").Costs[0]));
            Assert.AreEqual(2, GearTrees.Get("sword_twin").Costs[0][(int)Material.Gem], "the last node needs gems");
        }

        [Test]
        public void EachMaterialHasAOneMaterialUpgrade()
        {
            // Any single drop buys something: a root whose first tier costs exactly 1 of that material.
            foreach (var mat in Materials.All)
            {
                var cost = Materials.Empty(); cost[(int)mat] = 1;
                Assert.IsTrue(GearTrees.All.Any(n => n.Parents.Length == 0 && n.Costs[0].SequenceEqual(cost)), mat + " has no 1-cost upgrade");
            }
            var m = Meta.New();
            m.materials = Materials.Of(0, 0, 0, 1);
            Assert.AreEqual(MetaFailure.None, Meta.CanBuyGearNode(m, "sword_speed"), "1 Gem buys Balanced Grip");
            Assert.IsTrue(Meta.CanUpgradeAnything(m));
            Assert.IsTrue(Meta.CanUpgradeTree(m, "iron_sword"));
            Assert.IsFalse(Meta.CanUpgradeTree(m, "buckler"));
            Assert.IsFalse(Meta.CanUpgradeAnything(Meta.New()), "nothing to spend");
        }

        [Test]
        public void NodesNeedEveryParentMaterialsAndStopAtMax()
        {
            var m = Meta.New();
            Assert.AreEqual(MetaFailure.Materials, Meta.CanBuyGearNode(m, "sword_damage"));
            Assert.AreEqual(MetaFailure.Locked, Meta.CanBuyGearNode(m, "sword_crit"));
            m.materials = Materials.Of(0, 1);
            var (m1, e1) = Meta.BuyGearNode(m, "sword_damage");
            Assert.AreEqual(MetaFailure.None, e1);
            CollectionAssert.AreEqual(Materials.Of(0, 0), m1.materials);
            Assert.AreEqual(1, Meta.GearRank(m1, "sword_damage"));

            var rich = Buy(Rich(), "sword_speed", "sword_stun");
            Assert.AreEqual(MetaFailure.Locked, Meta.CanBuyGearNode(rich, "sword_twin"), "needs Bloodthirst too");
            rich = Buy(rich, "sword_bleed", "sword_double_charge", "sword_twin");
            Assert.AreEqual(MetaFailure.Maxed, Meta.CanBuyGearNode(rich, "sword_twin"));
            rich = Buy(rich, "sword_damage", "sword_damage", "sword_damage");
            Assert.AreEqual(MetaFailure.Maxed, Meta.BuyGearNode(rich, "sword_damage").error);
        }

        [Test]
        public void RunsStartWithTheUpgradesBoughtAndKeepThem()
        {
            var m = Buy(Rich(), "sword_damage", "sword_damage");
            var run = Run.New(1, Meta.RunSetup(m, Items.All));
            Assert.AreEqual(4, run.gear.Single(g => g.itemId == "iron_sword").bonusDamage);
            // Buying more at camp doesn't change a live run.
            Buy(m, "sword_damage");
            Assert.AreEqual(4, run.Clone().gear[0].bonusDamage);
            var p = Battle.Preview(Run.PlayerFighter(run), Items.Lookup);
            Assert.AreEqual(4, p.Items.Single(i => run.board.grid.items[i.Index].defId == "iron_sword").BonusDamage);
            Assert.AreEqual(0, Run.New(1).gear.Count, "a run with no setup has no upgrades");
        }

        [Test]
        public void DamageBleedAndCritApplyToTheSword()
        {
            var m = Buy(Rich(), "sword_damage", "sword_damage", "sword_damage", "sword_bleed", "sword_bleed");
            var r = Fight(Sword(m), Dummy());
            var first = Damage(r, 1).First(e => e.Kind == DamageKind.Hit);
            Assert.AreEqual((4000, 14), (first.T, first.Amount), "8 + 6");
            Assert.AreEqual(2, r.Events.First(e => e.Type == SimEventType.DotApplied && e.DotIsBleed).Amount);

            var crit = Buy(Rich(), "sword_damage", "sword_crit", "sword_crit", "sword_crit");
            var p = Battle.Preview(Sword(crit), Items.Lookup);
            Assert.AreEqual(35, p.Items[0].CritPct);
        }

        [Test]
        public void ChargeSpeedShortensTheCooldown()
        {
            var m = Buy(Rich(), "sword_speed", "sword_speed", "sword_speed");
            Assert.AreEqual(3077, Battle.Preview(Sword(m), Items.Lookup).Items[0].EffectiveCooldown);
            Assert.Less(FireTimes(Fight(Sword(m), Dummy()), 0, "iron_sword")[0], 4000);
        }

        [Test]
        public void PommelStrikeStunsAnEnemyItemOnEveryHit()
        {
            var m = Buy(Rich(), "sword_speed", "sword_stun");
            var r = Fight(Sword(m), Fighter("B", 1000, ("iron_sword", 0, 0)));
            var stun = r.Events.First(e => e.Type == SimEventType.ItemStatus && e.Side == 1);
            Assert.AreEqual((ItemStatus.Freeze, 500), (stun.Status, stun.Ms));
            Assert.AreEqual(FireTimes(r, 0, "iron_sword")[0], stun.T);
        }

        [Test]
        public void BloodthirstDoublesChargeReceived()
        {
            // The Horse charges adjacent melee weapons 1.5s every 4s.
            var plain = Fight(Sword(Meta.New(), ("horse", 1, 0)), Dummy());
            var m = Buy(Rich(), "sword_bleed", "sword_double_charge");
            var doubled = Fight(Sword(m, ("horse", 1, 0)), Dummy());
            int ChargeMs(BattleResult r) => r.Events.First(e => e.Type == SimEventType.Charge && r.ItemIndex[e.Uid].DefId == "iron_sword").Ms;
            Assert.AreEqual(1500, ChargeMs(plain));
            Assert.AreEqual(3000, ChargeMs(doubled));
        }

        [Test]
        public void TwinStrikeAddsCooldownButTriggersTwice()
        {
            var m = Buy(Rich(), "sword_speed", "sword_stun", "sword_bleed", "sword_double_charge", "sword_twin");
            var f = Sword(m);
            f.Gear.Single().speedPct = 0; // isolate Twin Strike's cooldown
            var r = Fight(f, Dummy());
            var fires = FireTimes(r, 0, "iron_sword");
            Assert.AreEqual(4750, Battle.Preview(f, Items.Lookup).Items[0].EffectiveCooldown, "4s + 0.75s");
            Assert.AreEqual(4800, fires[0], "first 100 ms tick at or after 4.75s");
            Assert.AreEqual(4800, fires[1], "triggers twice");
            Assert.AreEqual(2, Damage(r, 1).Count(e => e.Kind == DamageKind.Hit && e.T == 4800));
            Assert.AreEqual(2, Battle.Preview(f, Items.Lookup).Items[0].Repeats);
        }

        [Test]
        public void UpgradesOnlyTouchTheSwordAndOnlyThePlayersSide()
        {
            var m = Buy(Rich(), "sword_damage");
            var r = Fight(Sword(m, ("spear", 2, 0)), Fighter("B", 1000, ("iron_sword", 0, 0)));
            Assert.AreEqual(11, Damage(r, 1).First(e => e.Kind == DamageKind.Hit && e.T == 5500).Amount, "spear unchanged");
            Assert.AreEqual(8, Damage(r, 0).First(e => e.Kind == DamageKind.Hit).Amount, "enemy sword unchanged");
            Assert.IsFalse(Meta.Upgradable("iron_sword", Items.Lookup), "the sword uses its tree, not Level 2/3");
        }

        [Test]
        public void TheBucklerNoLongerCharges()
        {
            Assert.IsFalse(Items.Get("buckler").Effects.Any(e => e.Action.Type == ActionType.Charge));
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("buckler", 1, 0)), Dummy());
            Assert.IsFalse(r.Events.Any(e => e.Type == SimEventType.Charge));
            Assert.AreEqual(4000, FireTimes(r, 0, "iron_sword")[0]);
        }

        // ---------------- Buckler ----------------

        private static FighterInput Buckler(MetaState m, params (string id, int x, int y)[] extra)
        {
            var f = Fighter("A", 1000, new[] { ("buckler", 0, 0) }.Concat(extra).ToArray());
            f.Gear = Meta.Gear(m);
            f.Grid.items[0].starter = true; // the starting item
            return f;
        }

        [Test]
        public void TheBucklerTreeMatchesThePlan()
        {
            var tree = GearTrees.For("buckler");
            Assert.AreEqual(7, tree.Count);
            string[] P(string id) => GearTrees.Get(id).Parents;
            CollectionAssert.IsEmpty(P("buckler_bash"));
            CollectionAssert.IsEmpty(P("buckler_speed"));
            CollectionAssert.IsEmpty(P("buckler_rim"));
            CollectionAssert.AreEqual(new[] { "buckler_bash" }, P("buckler_slow"));
            CollectionAssert.AreEqual(new[] { "buckler_speed" }, P("buckler_rally"));
            CollectionAssert.AreEqual(new[] { "buckler_rim" }, P("buckler_bulwark"));
            CollectionAssert.AreEquivalent(new[] { "buckler_rally", "buckler_slow" }, P("buckler_aegis"));
            Assert.AreEqual(87, tree.Sum(n => n.Costs.Sum(c => c.Sum())));
        }

        [Test]
        public void ThickRimBulwarkAndBashApplyToTheBuckler()
        {
            var m = Buy(Rich(), "buckler_rim", "buckler_rim", "buckler_bulwark", "buckler_bash");
            var r = Fight(Buckler(m), Dummy());
            var shields = r.Events.Where(e => e.Type == SimEventType.Shield && e.Side == 0).Select(e => (e.T, e.Amount)).Take(2);
            CollectionAssert.AreEqual(new[] { (0, 3), (4000, 6) }, shields, "Bulwark 3 at the start; 4 + 2 per fire");
            Assert.AreEqual(2, Damage(r, 1).First(e => e.Kind == DamageKind.Hit).Amount);
        }

        [Test]
        public void RallyChargesAdjacentWeaponsAgain()
        {
            var m = Buy(Rich(), "buckler_speed", "buckler_rally");
            var f = Buckler(m, ("iron_sword", 2, 0));
            f.Gear.Single().speedPct = 0;
            var r = Fight(f, Dummy());
            // The sword (4s) gets 1s from each Buckler fire: 4s, then 7s.
            CollectionAssert.AreEqual(new[] { 4000, 7000 }, FireTimes(r, 0, "iron_sword").Take(2));
        }

        [Test]
        public void OffBalanceSlowsAndAegisTriggersTwice()
        {
            var m = Buy(Rich(), "buckler_bash", "buckler_slow", "buckler_speed", "buckler_rally", "buckler_aegis");
            var f = Buckler(m);
            f.Gear.Single().speedPct = 0;
            var r = Fight(f, Fighter("B", 1000, ("iron_sword", 0, 0)));
            var fires = FireTimes(r, 0, "buckler");
            Assert.AreEqual((5000, 5000), (fires[0], fires[1]), "4s + 1s, twice");
            var slows = r.Events.Where(e => e.Type == SimEventType.ItemStatus && e.Side == 1 && e.T == 5000).ToList();
            Assert.AreEqual(2, slows.Count);
            Assert.IsTrue(slows.All(e => e.Status == ItemStatus.Slow && e.Ms == 1000));
            Assert.AreEqual(2, r.Events.Count(e => e.Type == SimEventType.Shield && e.Side == 0 && e.T == 5000));
        }

        // ---------------- only starting items ----------------

        [Test]
        public void UpgradesGoOnStartingItemsOnlyAndMergesKeepThem()
        {
            var m = Buy(Rich(), "sword_damage", "sword_damage");
            var run = Run.New(1, Meta.RunSetup(m, Items.All));
            Assert.IsTrue(run.board.grid.items.All(p => p.starter), "kit items are starting items");

            // A found Iron Sword next to the starting one: not a starting item, no upgrades.
            var grid = new ItemGrid(3, 3, new[] { new PlacedItem("iron_sword", 0, 0) { starter = true }, new PlacedItem("iron_sword", 1, 0) });
            var p = Battle.Preview(new FighterInput { Name = "P", Hp = 100, BaseMaxHp = 100, Grid = grid, Gear = run.gear }, Items.Lookup);
            Assert.AreEqual(4, p.Items[0].BonusDamage);
            Assert.IsTrue(p.Items[0].Forged);
            Assert.AreEqual(0, p.Items[1].BonusDamage, "a found copy isn't upgraded");
            Assert.IsFalse(p.Items[1].Forged);

            // Taking a found copy as loot merges it into the starting sword, which keeps its upgrades at Level 2.
            var taken = Board.AddAndMerge(run.board, "iron_sword", Items.Lookup);
            var lv2 = taken.State.grid.items.Single(it => it.defId == "iron_sword");
            Assert.AreEqual((2, true), (lv2.Level, lv2.starter));
            // And whichever copy survives the merge, the result is a starting item.
            var b = new BoardState { grid = new ItemGrid(3, 3, new[] { new PlacedItem("iron_sword", 0, 0) }), bench = new ItemGrid(4, 3, new[] { new PlacedItem("iron_sword", 0, 0) { starter = true } }) };
            var m2 = Board.AutoMerge(b).State;
            Assert.IsTrue(m2.grid.items.Single().starter, "grid copy survived, starter mark carried over");
            Assert.IsTrue(m2.Clone().grid.items[0].At(1, 0).starter, "clone and move keep the mark");
        }

        [Test]
        public void EnemyItemsNeverGetForgeUpgrades()
        {
            var m = Buy(Rich(), "sword_damage");
            var enemy = Fighter("B", 1000, ("iron_sword", 0, 0));
            enemy.Grid.items[0].starter = true;
            var r = Fight(Sword(m), enemy);
            Assert.AreEqual(8, Damage(r, 0).First(e => e.Kind == DamageKind.Hit).Amount);
            Assert.AreEqual(10, Damage(r, 1).First(e => e.Kind == DamageKind.Hit).Amount);
        }
    }
}
