using System;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    public class EngineTests
    {
        [Test]
        public void GladiusFiresEvery4sAndKillsOnThirdHit()
        {
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0)), Dummy(20));
            CollectionAssert.AreEqual(new[] { 4000, 8000, 12000 }, FireTimes(r, 0, "legion_gladius"));
            Assert.AreEqual(0, r.Winner);
            Assert.AreEqual(12000, r.DurationMs);
            Assert.AreEqual(-4, r.Final[1].Hp);
        }

        [Test]
        public void DeterministicForSameSeed()
        {
            var a = Fighter("A", 100, ("hunters_bow", 0, 0), ("leopard_claw", 1, 0));
            var b = Fighter("B", 100, ("hunters_bow", 0, 0), ("pilgrims_buckler", 1, 0));
            var r1 = Fight(a, b, 7);
            var r2 = Fight(a, b, 7);
            Assert.AreEqual(r1.Winner, r2.Winner);
            Assert.AreEqual(r1.DurationMs, r2.DurationMs);
            CollectionAssert.AreEqual(r1.Events.Select(e => (e.T, e.Type, e.Side, e.Amount, e.Crit)), r2.Events.Select(e => (e.T, e.Type, e.Side, e.Amount, e.Crit)));
        }

        [Test]
        public void MirrorMatchWithoutRandomnessIsDraw()
        {
            var a = Fighter("A", 50, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0));
            var b = Fighter("B", 50, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0));
            Assert.AreEqual(Sides.Draw, Fight(a, b).Winner);
        }

        [Test]
        public void ShieldAbsorbsHitsBeforeHp()
        {
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0)), Fighter("B", 100, ("centurion_helm", 0, 0)));
            var hits = Damage(r, 1).Where(e => e.Kind == DamageKind.Hit).ToList();
            Assert.AreEqual((8, 8), (hits[0].Amount, hits[0].Blocked)); // the helm's 15 Shield soaks the whole first hit
            Assert.AreEqual((8, 7), (hits[1].Amount, hits[1].Blocked)); // and most of the second
        }

        [Test]
        public void WhetstoneBuffsOnlyAdjacentSlashingItems()
        {
            Assert.AreEqual(11, Damage(Fight(Fighter("A", 100, ("legion_gladius", 0, 0), ("whetstone", 1, 0)), Dummy()), 1)[0].Amount);
            Assert.AreEqual(10, Damage(Fight(Fighter("A", 100, ("lions_fang", 0, 0), ("whetstone", 1, 0)), Dummy()), 1)[0].Amount, "Piercing, not Slashing");
            Assert.AreEqual(8, Damage(Fight(Fighter("A", 100, ("legion_gladius", 0, 0), ("whetstone", 2, 0)), Dummy()), 1)[0].Amount, "not adjacent");
        }

        [Test]
        public void QuiverSpeedsAdjacentRanged()
        {
            var r = Fight(Fighter("A", 100, ("hunters_bow", 0, 0), ("hunters_quiver", 1, 0)), Dummy());
            Assert.AreEqual(2200, FireTimes(r, 0, "hunters_bow")[0]);
        }

        [Test]
        public void LionsFangBonusOnlyNextToADefensiveItem()
        {
            Assert.AreEqual(14, Damage(Fight(Fighter("A", 100, ("lions_fang", 0, 0), ("pilgrims_buckler", 1, 0)), Dummy()), 1)[0].Amount);
            Assert.AreEqual(14, Damage(Fight(Fighter("A", 100, ("lions_fang", 0, 0), ("centurion_helm", 1, 0)), Dummy()), 1)[0].Amount, "Armour is Defensive too");
            Assert.AreEqual(10, Damage(Fight(Fighter("A", 100, ("lions_fang", 0, 0)), Dummy()), 1)[0].Amount);
        }

        [Test]
        public void SheWolfHideRaisesMaxHpAndCarriedHpIsClamped()
        {
            var r = Fight(Fighter("A", 100, ("she_wolf_hide", 0, 0)), Fighter("B", 10, ("leopard_claw", 0, 0)));
            Assert.AreEqual(120, r.Final[0].MaxHp);
            var a = Fighter("A", 100);
            a.Hp = 500;
            var over = Fight(a, Fighter("B", 10, ("leopard_claw", 0, 0)));
            Assert.AreEqual(100, over.Final[0].MaxHp);
            Assert.LessOrEqual(over.Final[0].Hp, 100);
        }

        [Test]
        public void EmberOfTheTombsMakesAdjacentPhysicalItemsBurn()
        {
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0), ("ember_of_the_tombs", 1, 0)), Dummy());
            var applied = r.Events.First(e => e.Type == SimEventType.DotApplied);
            Assert.AreEqual((4000, false, 1, 1), (applied.T, applied.DotIsPoison, applied.Amount, applied.Side));
            var none = Fight(Fighter("A", 100, ("virgils_laurel", 0, 0), ("ember_of_the_tombs", 1, 0)), Dummy());
            Assert.IsFalse(none.Events.Any(e => e.Type == SimEventType.DotApplied), "the laurel isn't Physical");
        }

        [Test]
        public void InfernalGaleHastesTheAdjacentGladius()
        {
            // The gladius fires at 4s; the gale (5s) hastes it for 0.5s from 5s, saving 0.5s → the second hit lands at 7.5s.
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0), ("infernal_gale", 1, 0)), Dummy());
            CollectionAssert.AreEqual(new[] { 4000, 7500 }, FireTimes(r, 0, "legion_gladius").Take(2));
        }

        [Test]
        public void FrozenTearsFreezeTheEnemyWeapon()
        {
            var r = Fight(Fighter("A", 1000, ("frozen_tears_of_ptolomea", 0, 0)), Fighter("B", 1000, ("legion_gladius", 0, 0)));
            CollectionAssert.AreEqual(new[] { 4000, 9500 }, FireTimes(r, 1, "legion_gladius").Take(2));
        }

        [Test]
        public void RainOfFilthSlowsAndPoisonsFromTheStart()
        {
            var r = Fight(Fighter("A", 1000, ("rain_of_filth", 0, 0)), Fighter("B", 1000, ("legion_gladius", 0, 0)));
            var slow = r.Events.First(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Slow);
            Assert.AreEqual((0, 1, 2000), (slow.T, slow.Side, slow.Ms));
            Assert.Greater(FireTimes(r, 1, "legion_gladius")[0], 4000);
            var poison = r.Events.First(e => e.Type == SimEventType.DotApplied);
            Assert.AreEqual((0, true, 2, 1), (poison.T, poison.DotIsPoison, poison.Amount, poison.Side));
        }

        [Test]
        public void RomanScutumChargesAdjacentPhysicalItemsWhenItFires()
        {
            var r = Fight(FighterW("A", 100, 3, ("roman_scutum", 0, 0), ("legion_gladius", 2, 0)), Dummy());
            int gladius = r.ItemIndex.First(kv => kv.Value.Side == 0 && kv.Value.DefId == "legion_gladius").Key;
            var charge = r.Events.First(e => e.Type == SimEventType.Charge && e.Uid == gladius);
            Assert.AreEqual(1000, charge.Ms);
            Assert.Less(FireTimes(r, 0, "legion_gladius")[1], 8000, "the second hit comes early");
        }

        [Test]
        public void IronDoorOfDisShieldsWhenANeighbourFires()
        {
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0), ("iron_door_of_dis", 1, 0)), Dummy());
            var s = r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0);
            Assert.AreEqual((4000, 4), (s.T, s.Amount));
        }

        [Test]
        public void BurnTicksAndDecays()
        {
            var r = Fight(Fighter("A", 100, ("tomb_brand", 0, 0)), Dummy());
            var burns = Damage(r, 1).Where(e => e.Kind == DamageKind.Burn && e.T < 10000).Select(e => (e.T, e.Amount));
            CollectionAssert.AreEqual(new[] { (5500, 3), (6000, 2), (6500, 1) }, burns);
        }

        [Test]
        public void PoisonIgnoresShieldAndNeverDecays()
        {
            var r = Fight(Fighter("A", 100, ("thorn_of_the_dark_wood", 0, 0)), Fighter("B", 1000, ("centurion_helm", 0, 0)));
            var p = Damage(r, 1).Where(e => e.Kind == DamageKind.Poison && e.T < 9000).Select(e => (e.T, e.Amount, e.Blocked));
            CollectionAssert.AreEqual(new[] { (6000, 1, 0), (7000, 1, 0), (8000, 1, 0) }, p);
        }

        [Test]
        public void BeatricesVeilShieldsOnceBelowTheThreshold()
        {
            // 8 per hit: 50 → 42 → 34 → 26 → 18 (36%): the veil fires on the fourth hit and is spent.
            var r = Fight(Fighter("A", 1000, ("legion_gladius", 0, 0)), Fighter("B", 50, ("beatrices_veil", 0, 0)));
            var shields = r.Events.Where(e => e.Type == SimEventType.Shield && e.Side == 1).ToList();
            Assert.AreEqual(1, shields.Count);
            Assert.AreEqual((16000, 25), (shields[0].T, shields[0].Amount));
            Assert.AreEqual(0, r.Final[1].Items[0].UsesLeft);
        }

        [Test]
        public void SuddenDeathFavoursHealthierSide()
        {
            var r = Fight(Fighter("A", 50), Fighter("B", 40));
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.SuddenDeath && e.T == SimConstants.SuddenDeathMs));
            Assert.AreEqual(0, r.Winner);
            Assert.AreEqual(Sides.Draw, Fight(Fighter("A", 40), Fighter("B", 40)).Winner);
        }

        [Test]
        public void SuddenDeathHitsShieldFirst()
        {
            var r = Fight(Fighter("A", 50, ("centurion_helm", 0, 0)), Fighter("B", 50));
            var first = r.Events.First(e => e.Type == SimEventType.Damage && e.Kind == DamageKind.SuddenDeath && e.Side == 0);
            Assert.AreEqual(Math.Min(15, first.Amount), first.Blocked);
            Assert.Greater(first.Blocked, 0);
        }

        [Test]
        public void RecordsOneFramePerTick()
        {
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0)), Dummy(20), 1, true);
            Assert.AreEqual(12000 / 100 + 1, r.Frames.Count);
            Assert.AreEqual(1000, r.Frames[10].Fighters[0].Items[0].Progress);
        }

        [Test]
        public void BuffsApplyForOneBattle()
        {
            var a = Fighter("A", 100, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0));
            a.Buffs = new FighterBuffs { weaponDamage = 3, startShield = 25, chargeSpeedPct = 25 };
            var r = Fight(a, Dummy());
            var first = Damage(r, 1)[0];
            Assert.AreEqual((11, 3200), (first.Amount, first.T));
            var s = r.Events.First(e => e.Type == SimEventType.Shield && e.T == 0);
            Assert.AreEqual((0, 25), (s.Side, s.Amount));
            Assert.AreEqual(4000, FireTimes(r, 0, "pilgrims_buckler")[0]); // 5s at +25% speed
        }

        [Test]
        public void PreviewShowsEffectiveStats()
        {
            var p = Battle.Preview(Fighter("A", 100, ("hunters_bow", 0, 0), ("hunters_quiver", 1, 0), ("leopard_claw", 1, 1)), Items.Lookup);
            Assert.AreEqual(2143, p.Items[0].EffectiveCooldown);
            Assert.AreEqual(20, p.Items[0].CritPct);
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, p.Items[0].Adjacent);
        }
    }
}
