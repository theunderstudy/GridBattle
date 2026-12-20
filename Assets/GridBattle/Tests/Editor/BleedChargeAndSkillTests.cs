using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>Bleed, the charge queue, skill effects in battle, and buying skills during a run.</summary>
    public class BleedChargeAndSkillTests
    {
        private static ItemDef D(string id, Tag[] tags, int cd, params Effect[] fx) =>
            new ItemDef { Id = id, Name = id, W = 1, H = 1, Tags = tags, Cooldown = cd, Price = 1, Description = "", Effects = fx };

        private static Effect OnFire(GameAction a, Target t = Target.Default, bool weaponsOnly = false) =>
            new Effect { Trigger = Trigger.OnFire, Action = a, Target = t, OnlyWeapons = weaponsOnly };

        private static readonly Dictionary<string, ItemDef> Test = new Dictionary<string, ItemDef>
        {
            { "charger", D("charger", new[] { Tag.Shield }, 1000, OnFire(GameAction.Charge(1500), Target.Adjacent, true)) },
            { "slowpoke", D("slowpoke", new[] { Tag.Physical }, 3000, OnFire(GameAction.Damage(1))) },
            { "bleeder", D("bleeder", new[] { Tag.Physical }, 1000, OnFire(GameAction.Bleed(10))) },
            { "healer", D("healer", new[] { Tag.Holy }, 2500, OnFire(GameAction.Heal(1))) },
            { "cleanser", D("cleanser", new[] { Tag.Holy }, 1500, new Effect { Trigger = Trigger.OnFire, Action = new GameAction { Type = ActionType.Cleanse } }) },
            { "wall", D("wall", new[] { Tag.Armour }, 0, new Effect { Trigger = Trigger.OnBattleStart, Action = GameAction.Shield(50) }) },
            { "cap", D("cap", new[] { Tag.Armour }, 0, new Effect { Trigger = Trigger.OnBattleStart, Action = GameAction.Shield(5) }) },
        };

        private static ItemDef Get(string id) => Test.TryGetValue(id, out var d) ? d : Items.Get(id);

        private static BattleResult FightT(FighterInput a, FighterInput b) =>
            Battle.Simulate(a, b, new BattleOptions { Seed = 1, GetDef = Get });

        // ---------------- bleed ----------------

        [Test]
        public void BleedTicksEveryThreeSecondsThroughShieldAndHealingRemoves15Percent()
        {
            var r = FightT(Fighter("A", 100, ("bleeder", 0, 0)), Fighter("B", 1000, ("healer", 0, 0), ("wall", 1, 0)));
            var ticks = Damage(r, 1).Where(e => e.Kind == DamageKind.Bleed && e.T <= 3000).Select(e => (e.T, e.Amount, e.Blocked)).ToList();
            // 10 at 1s, 20 at 2s (no tick yet); heal at 2.5s removes ceil(3) → 17; the first tick, at 3s, deals 17.
            CollectionAssert.AreEqual(new[] { (3000, 17, 0) }, ticks);
            var reduced = r.Events.First(e => e.Type == SimEventType.BleedReduced);
            Assert.AreEqual((2500, 3), (reduced.T, reduced.Amount));
        }

        [Test]
        public void CleanseDoesNotRemoveBleed()
        {
            var r = FightT(Fighter("A", 100, ("bleeder", 0, 0)), Fighter("B", 1000, ("cleanser", 0, 0)));
            Assert.AreEqual(20, Damage(r, 1).First(e => e.Kind == DamageKind.Bleed).Amount, "bleed from 1s and 2s survives the cleanse at 1.5s and ticks at 3s");
        }

        // ---------------- charge queue ----------------

        [Test]
        public void ChargesApplyOneEvery200msExcessIsLostAndQueuedChargesCountTowardsTheNextFire()
        {
            // Three chargers around the slow weapon all fire at 1s and queue 1.5s each.
            var a = FighterW("A", 100, 3, ("charger", 0, 0), ("slowpoke", 1, 0), ("charger", 2, 0), ("charger", 1, 1));
            var r = FightT(a, Dummy());
            var slowUid = r.ItemIndex.First(kv => kv.Value.DefId == "slowpoke" && kv.Value.Side == 0).Key;
            var charges = r.Events.Where(e => e.Type == SimEventType.Charge && e.Uid == slowUid && e.T < 2000).Select(e => e.T);
            CollectionAssert.AreEqual(new[] { 1100, 1300, 1500 }, charges);
            // 1.1s: 1000+1500+100 = 2600. 1.3s: full (the extra 1.4s is lost) → fires. 1.5s: the third charge starts the next
            // cycle at 1.7s, so the next round of charges fills it at 2.1s.
            CollectionAssert.AreEqual(new[] { 1300, 2100 }, FireTimes(r, 0, "slowpoke").Take(2));
        }

        // ---------------- skills in battle ----------------

        private static FighterInput WithSkills(FighterInput f, FighterSkills s) { f.Skills = s; return f; }

        [Test]
        public void DuelistOnlyWorksWithExactlyOneBlade()
        {
            var one = Fight(WithSkills(Fighter("A", 100, ("legion_gladius", 0, 0)), new FighterSkills { DuelistPct = 50 }), Dummy());
            Assert.AreEqual(12, Damage(one, 1).First(e => e.Kind == DamageKind.Hit).Amount);
            var two = Fight(WithSkills(Fighter("A", 100, ("legion_gladius", 0, 0), ("leopard_claw", 3, 0)), new FighterSkills { DuelistPct = 50 }), Dummy());
            Assert.AreEqual(8, Damage(two, 1).First(e => e.Kind == DamageKind.Hit && two.ItemIndex[e.SourceUid].DefId == "legion_gladius").Amount);
            // Whetstone is Slashing but deals no damage: it isn't a second Blade.
            var stone = Fight(WithSkills(Fighter("A", 100, ("legion_gladius", 0, 0), ("whetstone", 3, 0)), new FighterSkills { DuelistPct = 50 }), Dummy());
            Assert.AreEqual(12, Damage(stone, 1).First(e => e.Kind == DamageKind.Hit).Amount);
        }

        [Test]
        public void ShieldGainAndThorns()
        {
            var r = Fight(WithSkills(Fighter("A", 100, ("pilgrims_buckler", 0, 0)), new FighterSkills { ShieldGain = 1 }), Dummy());
            Assert.AreEqual(11, r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0).Amount);

            // The cap's 5 shield is up for the first enemy hit only.
            var t = FightT(WithSkills(Fighter("A", 1000, ("cap", 0, 0)), new FighterSkills { Thorns = 2 }), Fighter("B", 1000, ("legion_gladius", 0, 0)));
            var thorns = Damage(t, 1).Where(e => e.Kind == DamageKind.Thorns).ToList();
            Assert.AreEqual(1, thorns.Count);
            Assert.AreEqual((4000, 2), (thorns[0].T, thorns[0].Amount));
        }

        [Test]
        public void MoreHpRaisesMaxHpInBattle()
        {
            var p = Battle.Preview(WithSkills(Fighter("A", 100), new FighterSkills { MaxHp = 20 }), Items.Lookup);
            Assert.AreEqual(120, p.MaxHp);
        }

        // ---------------- the tree and buying ----------------

        [Test]
        public void DefaultTreeCostsRiseWithDistanceFromTheStart()
        {
            var nodes = Skills.Defaults.ToList();
            CollectionAssert.IsEmpty(SkillTree.Validate(nodes));
            var depth = SkillTree.Depths(nodes);
            CollectionAssert.AreEquivalent(new[] { "more_hp", "quick_draw" }, nodes.Where(n => n.Requires.Length == 0).Select(n => n.Id), "the starting nodes");
            // Keystones (Deadeye) cost 3 wherever they are.
            foreach (var n in nodes)
                Assert.IsTrue(n.Costs.All(c => c == (n.Keystone ? 3 : SkillTree.CostForDepth(depth[n.Id]))), n.Id);
        }

        [Test]
        public void BuyingSpendsXpAndMoreHpHealsTheExtra()
        {
            var run = Run.New(3);
            run.xp = 5;
            int max = Run.MaxHp(run, Items.Lookup);
            var (next, err) = Run.BuySkill(run, "more_hp", Items.Lookup);
            Assert.AreEqual(SkillTree.Failure.None, err);
            Assert.AreEqual(4, next.xp);
            Assert.AreEqual(max + 10, Run.MaxHp(next, Items.Lookup));
            Assert.AreEqual(run.hp + 10, next.hp);
            Assert.AreEqual(SkillTree.Failure.Locked, Run.CanBuySkill(next, "keen_edge", Items.Lookup));
        }

        [Test]
        public void CrossroadsNeedEveryParentAndConditionsOnlyGateTheFirstTier()
        {
            var run = Run.New(3);
            run.xp = 50;
            RunState Buy(RunState r, string id) { var (n, e) = Run.BuySkill(r, id, Items.Lookup); Assert.AreEqual(SkillTree.Failure.None, e, id); return n; }
            run = Buy(Buy(run, "more_hp"), "natural_damage");
            Assert.AreEqual(SkillTree.Failure.Locked, Run.CanBuySkill(run, "thorns", Items.Lookup));
            run = Buy(Buy(run, "shield_gain"), "thorns");

            run = Buy(run, "keen_edge");
            Assert.AreEqual(SkillTree.Failure.Condition, Run.CanBuySkill(run, "overrun", Items.Lookup), "needs 3 Nature weapons");
            run.board.bench.items = new List<PlacedItem> { new PlacedItem("thorn_of_the_dark_wood", 0, 0), new PlacedItem("harpy_talons", 1, 0), new PlacedItem("serpent_of_the_thieves", 2, 0) };
            run = Buy(run, "overrun");
            run.board.bench.items.Clear();
            run = Buy(run, "overrun"); // tier 2 without the condition
            Assert.AreEqual(2, run.SkillRanks()["overrun"]);
        }

        [Test]
        public void WinsGiveXpByTier()
        {
            var run = Run.New(3);
            Assert.AreEqual(1, Run.XpForWin(run, EnemyTier.Normal));
            Assert.AreEqual(2, Run.XpForWin(run, EnemyTier.Elite));
            Assert.AreEqual(3, Run.XpForWin(run, EnemyTier.Boss));
            run.skills.Add(new SkillRank { id = "bonus_xp", rank = 1 });
            Assert.AreEqual(2, Run.XpForWin(run, EnemyTier.Normal));
        }
    }
}
