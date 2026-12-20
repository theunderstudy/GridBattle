using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>Note 17: the Bows branch, and item-condition nodes as entry points into the tree.</summary>
    public class BowSkillTests
    {
        private static FighterInput With(FighterInput f, FighterSkills s) { f.Skills = s; return f; }
        private static SkillNodeDef N(string id, string[] requires, SkillCondition c = SkillCondition.None) =>
            new SkillNodeDef { Id = id, Name = id, Costs = new[] { 1 }, Values = new[] { 1 }, Requires = requires, Condition = c, ConditionCount = 1 };

        // ---------------- entry points ----------------

        [Test]
        public void AConditionNodeIsAnEntryPointAndTheTreeOpensBackUpFromIt()
        {
            var a = N("a", new string[0]);
            var b = N("b", new[] { "a" });
            var c = N("c", new[] { "b" }, SkillCondition.ShieldItems);
            var tree = new List<SkillNodeDef> { a, b, c };
            var ranks = new Dictionary<string, int>();
            Assert.AreEqual(SkillTree.Failure.Locked, SkillTree.CanBuy(c, ranks, 10, false, tree), "no items, no parents");
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(c, ranks, 10, true, tree), "items met: an entry point");
            Assert.AreEqual(SkillTree.Failure.Locked, SkillTree.CanBuy(b, ranks, 10, true, tree));
            ranks["c"] = 1;
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(b, ranks, 10, true, tree), "the node above opens from the entry point");
            ranks["b"] = 1;
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(a, ranks, 10, true, tree));
        }

        [Test]
        public void ShieldWallAndDancingBladesCanBeEnteredWithTheirItems()
        {
            var ranks = new Dictionary<string, int>();
            var wall = Skills.Get("shield_wall");
            var dancing = Skills.Get("dancing_blades");
            Assert.AreEqual(SkillTree.Failure.Locked, SkillTree.CanBuy(wall, ranks, 10, false));
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(wall, ranks, 10, true));
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(dancing, ranks, 10, true));
            // From Shield Wall, Thorns (above it) opens even though Bonus Shield Gain and Natural Damage aren't owned.
            ranks["shield_wall"] = 1;
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(Skills.Get("thorns"), ranks, 10));
            Assert.AreEqual(SkillTree.Failure.Locked, SkillTree.CanBuy(Skills.Get("natural_damage"), ranks, 10));
            ranks["thorns"] = 1;
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(Skills.Get("natural_damage"), ranks, 10));
            // From Dancing Blades, Martial Law.
            ranks["dancing_blades"] = 1;
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(Skills.Get("martial_law"), ranks, 10));
        }

        [Test]
        public void QuickDrawNeedsARangedWeapon()
        {
            var run = Run.New(1);
            run.xp = 10;
            Assert.AreEqual(SkillTree.Failure.Condition, Run.CanBuySkill(run, "quick_draw", Items.Lookup));
            run.board = Board.AddItem(run.board, ContainerId.Bench, "hunters_quiver", Items.Lookup).State;
            Assert.AreEqual(SkillTree.Failure.Condition, Run.CanBuySkill(run, "quick_draw", Items.Lookup), "the quiver is Ranged but no weapon");
            run.board = Board.AddItem(run.board, ContainerId.Bench, "hunters_bow", Items.Lookup).State;
            Assert.AreEqual(SkillTree.Failure.None, Run.CanBuySkill(run, "quick_draw", Items.Lookup));
        }

        [Test]
        public void TheBowsBranchIsInTheTreeAndTheAsset()
        {
            string[] bows = { "quick_draw", "eagle_eye", "heavy_draw", "pinning_shot", "volley", "steady_aim", "deadeye", "covering_fire" };
            CollectionAssert.IsEmpty(SkillTree.Validate(Skills.Defaults));
            var asset = GridBattle.Content.GameDatabase.Load().skillTree.ToDefs();
            foreach (var id in bows)
            {
                var d = Skills.Defaults.First(n => n.Id == id);
                var a = asset.FirstOrDefault(n => n.Id == id);
                Assert.IsNotNull(a, id + " missing from the asset");
                Assert.AreEqual(SkillBranch.Bows, d.Branch);
                Assert.AreEqual((d.Effect, string.Join(",", d.Costs), string.Join(",", d.Values), string.Join(",", d.Requires), d.Condition, d.ConditionCount, d.Keystone),
                    (a.Effect, string.Join(",", a.Costs), string.Join(",", a.Values), string.Join(",", a.Requires), a.Condition, a.ConditionCount, a.Keystone), id);
            }
            Assert.AreEqual(24, Skills.Defaults.Count);
        }

        // ---------------- battle effects ----------------

        [Test]
        public void QuickDrawEagleEyeAndHeavyDrawOnlyTouchRangedWeapons()
        {
            var s = new FighterSkills { RangedSpeedPct = 30, RangedCritPct = 10, RangedDamage = 3 };
            var p = Battle.Preview(With(Fighter("A", 100, ("hunters_bow", 0, 0), ("legion_gladius", 1, 0)), s), Items.Lookup);
            Assert.AreEqual(2308, p.Items[0].EffectiveCooldown);
            Assert.AreEqual((3, 30), (p.Items[0].BonusDamage, p.Items[0].CritPct));
            Assert.AreEqual((4000, 0, 0), (p.Items[1].EffectiveCooldown, p.Items[1].BonusDamage, p.Items[1].CritPct));
            var r = Fight(With(FighterW("A", 100, 3, ("chirons_longbow", 0, 0)), new FighterSkills { RangedDamage = 3 }), Dummy());
            Assert.AreEqual(23, Damage(r, 1).First(e => e.Kind == DamageKind.Hit).Amount);
        }

        [Test]
        public void DeadeyeTriplesRangedCritsAndPinningShotSlows()
        {
            // 20% (Hunter's Bow) + 80% = every shot crits.
            var plain = Fight(With(Fighter("A", 100, ("hunters_bow", 0, 0)), new FighterSkills { RangedCritPct = 80 }), Fighter("B", 1000, ("legion_gladius", 0, 0)));
            Assert.AreEqual(10, Damage(plain, 1).First(e => e.Kind == DamageKind.Hit).Amount);
            var dead = Fight(With(Fighter("A", 100, ("hunters_bow", 0, 0)), new FighterSkills { RangedCritPct = 80, Deadeye = true, PinningSlowMs = 1000 }), Fighter("B", 1000, ("legion_gladius", 0, 0)));
            var hit = Damage(dead, 1).First(e => e.Kind == DamageKind.Hit);
            Assert.AreEqual(15, hit.Amount);
            Assert.IsTrue(dead.Events.Any(e => e.Type == SimEventType.ItemStatus && e.Side == 1 && e.T == hit.T), "the crit slows an enemy item");
            Assert.IsFalse(plain.Events.Any(e => e.Type == SimEventType.ItemStatus && e.Side == 1));
            // Deadeye doesn't touch a Blade's crit.
            var blade = Fight(With(Fighter("A", 100, ("leopard_claw", 0, 0)), new FighterSkills { Deadeye = true, BladeCritPct = 100 }), Dummy());
            var bh = Damage(blade, 1).First(e => e.Kind == DamageKind.Hit);
            Assert.IsTrue(bh.Crit);
            Assert.AreEqual(Items.Lookup("leopard_claw").Effects.First(e => e.Action.Type == ActionType.Damage).Action.Amount * 2, bh.Amount);
        }

        [Test]
        public void VolleyChargesAdjacentRangedWeapons()
        {
            var two = Fighter("A", 100, ("hunters_bow", 0, 0), ("hunters_bow", 1, 0));
            int Fires(FighterSkills s) => FireTimes(Fight(With(two, s), Dummy(), 1), 0, "hunters_bow").Count(t => t <= 12000);
            Assert.Greater(Fires(new FighterSkills { VolleyChargeMs = 1000 }), Fires(new FighterSkills()));
        }

        [Test]
        public void SteadyAimNeedsExactlyOneRangedWeapon()
        {
            var s = new FighterSkills { SteadyAimPct = 50 };
            Assert.AreEqual(2000, Battle.Preview(With(Fighter("A", 100, ("hunters_bow", 0, 0)), s), Items.Lookup).Items[0].EffectiveCooldown);
            var two = Battle.Preview(With(Fighter("A", 100, ("hunters_bow", 0, 0), ("hunters_bow", 1, 0)), s), Items.Lookup);
            Assert.AreEqual((3000, 3000), (two.Items[0].EffectiveCooldown, two.Items[1].EffectiveCooldown));
        }

        [Test]
        public void CoveringFireGivesShieldWhenARangedWeaponFires()
        {
            var r = Fight(With(Fighter("A", 100, ("hunters_bow", 0, 0)), new FighterSkills { CoveringFireShield = 2 }), Dummy());
            var shield = r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0);
            Assert.AreEqual((2, 3000), (shield.Amount, shield.T));
        }

        // ---------------- note 18: Shield and Armour ----------------

        private static List<SimEvent> Shields(BattleResult r) => r.Events.Where(e => e.Type == SimEventType.Shield && e.Side == 0).ToList();

        [Test]
        public void BonusShieldGainBoostsArmourShield()
        {
            var helm = Fight(With(Fighter("A", 100, ("centurion_helm", 0, 0)), new FighterSkills { ShieldGain = 2 }), Dummy());
            Assert.AreEqual((0, 17), (Shields(helm)[0].T, Shields(helm)[0].Amount), "15 + 2 at battle start");
            // The Iron Door of Dis is Armour too: 4 + 2 each time the adjacent gladius fires.
            var door = Fight(With(Fighter("A", 100, ("legion_gladius", 0, 0), ("iron_door_of_dis", 1, 0)), new FighterSkills { ShieldGain = 2 }), Dummy());
            Assert.AreEqual((4000, 6), (Shields(door)[0].T, Shields(door)[0].Amount));
        }

        [Test]
        public void ShieldWallCountsShieldAndArmourNeighbours()
        {
            var s = new FighterSkills { ShieldWallPct = 100 };
            // Buckler next to a Centurion Helm: both doubled.
            var r = Fight(With(Fighter("A", 100, ("pilgrims_buckler", 0, 0), ("centurion_helm", 1, 0)), s), Dummy());
            Assert.AreEqual(30, Shields(r).First(e => e.T == 0).Amount, "helm 15 → 30");
            Assert.AreEqual(20, Shields(r).First(e => e.T > 0).Amount, "buckler 10 → 20");
            // Not next to each other: no bonus.
            var apart = Fight(With(Fighter("A", 100, ("pilgrims_buckler", 0, 0), ("centurion_helm", 3, 0)), s), Dummy());
            Assert.AreEqual(15, Shields(apart).First(e => e.T == 0).Amount);
        }

        [Test]
        public void ShieldWallUnlocksWithAnyThreeShieldOrArmourItems()
        {
            var wall = Skills.Get("shield_wall");
            Assert.AreEqual("Own 3 Shield or Armour items", Skills.ConditionText(wall));
            var run = Run.New(1); // the Pilgrim's kit: one buckler
            run.board = Board.AddItem(run.board, ContainerId.Bench, "centurion_helm", Items.Lookup).State;
            Assert.IsFalse(Skills.ConditionMet(wall, run.board, Items.Lookup), "buckler + helm is 2");
            run.board = Board.AddItem(run.board, ContainerId.Bench, "she_wolf_hide", Items.Lookup).State;
            Assert.IsTrue(Skills.ConditionMet(wall, run.board, Items.Lookup), "buckler + helm + hide");
            var asset = GridBattle.Content.GameDatabase.Load().skillTree.ToDefs().First(n => n.Id == "shield_wall");
            Assert.AreEqual((SkillCondition.ShieldOrArmorItems, 3), (asset.Condition, asset.ConditionCount));
        }

        [Test]
        public void ConditionalSkillsReportWhetherTheyWorkWithTheGrid()
        {
            var ml = Skills.Get("martial_law");
            var grid = new ItemGrid(3, 3, new[] { new PlacedItem("legion_gladius", 0, 0), new PlacedItem("pilgrims_buckler", 1, 0) });
            Assert.AreEqual((true, true), Take(Skills.ActiveOn(ml, grid, Items.Lookup)));
            grid.items.Add(new PlacedItem("rain_of_filth", 1, 2));
            var off = Skills.ActiveOn(ml, grid, Items.Lookup);
            Assert.AreEqual((true, false), Take(off));
            StringAssert.Contains("Rain of Filth", off.reason);
            Assert.AreEqual((true, true), Take(Skills.ActiveOn(Skills.Get("duelist"), grid, Items.Lookup)), "one Blade");
            Assert.AreEqual((true, false), Take(Skills.ActiveOn(Skills.Get("steady_aim"), grid, Items.Lookup)), "no bows");
            Assert.AreEqual((false, true), Take(Skills.ActiveOn(Skills.Get("more_hp"), grid, Items.Lookup)), "not conditional");
        }

        private static (bool, bool) Take((bool conditional, bool active, string reason) r) => (r.conditional, r.active);
    }
}
