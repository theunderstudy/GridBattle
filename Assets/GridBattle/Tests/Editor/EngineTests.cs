using System;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    public class EngineTests
    {
        [Test]
        public void SwordFiresEvery4sAndKillsOnThirdHit()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0)), Dummy(20));
            CollectionAssert.AreEqual(new[] { 4000, 8000, 12000 }, FireTimes(r, 0, "iron_sword"));
            Assert.AreEqual(0, r.Winner);
            Assert.AreEqual(12000, r.DurationMs);
            Assert.AreEqual(-4, r.Final[1].Hp);
        }

        [Test]
        public void DeterministicForSameSeed()
        {
            var a = Fighter("A", 100, ("shortbow", 0, 0), ("dagger", 1, 0));
            var b = Fighter("B", 100, ("shortbow", 0, 0), ("wooden_shield", 1, 0));
            var r1 = Fight(a, b, 7);
            var r2 = Fight(a, b, 7);
            Assert.AreEqual(r1.Winner, r2.Winner);
            Assert.AreEqual(r1.DurationMs, r2.DurationMs);
            CollectionAssert.AreEqual(r1.Events.Select(e => (e.T, e.Type, e.Side, e.Amount, e.Crit)), r2.Events.Select(e => (e.T, e.Type, e.Side, e.Amount, e.Crit)));
        }

        [Test]
        public void MirrorMatchWithoutRandomnessIsDraw()
        {
            var a = Fighter("A", 50, ("iron_sword", 0, 0), ("wooden_shield", 1, 0));
            var b = Fighter("B", 50, ("iron_sword", 0, 0), ("wooden_shield", 1, 0));
            Assert.AreEqual(Sides.Draw, Fight(a, b).Winner);
        }

        [Test]
        public void ShieldAbsorbsHitsBeforeHp()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0)), Fighter("B", 100, ("iron_helm", 0, 0)));
            var hits = Damage(r, 1).Where(e => e.Kind == DamageKind.Hit).ToList();
            Assert.AreEqual((8, 5), (hits[0].Amount, hits[0].Blocked)); // Iron Helm's 5 Shield soaks part of the first hit
            Assert.AreEqual((8, 0), (hits[1].Amount, hits[1].Blocked));
        }

        [Test]
        public void WhetstoneBuffsOnlyAdjacentBlades()
        {
            Assert.AreEqual(11, Damage(Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("whetstone", 1, 0)), Dummy()), 1)[0].Amount);
            // Whetstone no longer boosts Wolf Fang (not a Blade); Hunter's Trophy boosts Natural weapons only.
            Assert.AreEqual(2, Damage(Fight(Fighter("A", 100, ("wolf_fang", 0, 0), ("whetstone", 1, 0)), Dummy()), 1)[0].Amount);
            Assert.AreEqual(5, Damage(Fight(Fighter("A", 100, ("wolf_fang", 0, 0), ("hunters_trophy", 1, 0)), Dummy()), 1)[0].Amount);
            Assert.AreEqual(8, Damage(Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("hunters_trophy", 1, 0)), Dummy()), 1)[0].Amount, "not Natural");
            Assert.AreEqual(4, Damage(Fight(Fighter("A", 100, ("root_snare", 0, 0), ("hunters_trophy", 1, 0)), Dummy()), 1)[0].Amount, "Natural but not a weapon");
            Assert.AreEqual(8, Damage(Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("whetstone", 2, 0)), Dummy()), 1)[0].Amount);
        }

        [Test]
        public void QuiverSpeedsAdjacentRanged()
        {
            var r = Fight(Fighter("A", 100, ("shortbow", 0, 0), ("quiver", 1, 0)), Dummy());
            Assert.AreEqual(2200, FireTimes(r, 0, "shortbow")[0]);
        }

        [Test]
        public void SpearBonusOnlyNextToShield()
        {
            Assert.AreEqual(15, Damage(Fight(Fighter("A", 100, ("spear", 0, 0), ("wooden_shield", 1, 0)), Dummy()), 1)[0].Amount);
            Assert.AreEqual(11, Damage(Fight(Fighter("A", 100, ("spear", 0, 0)), Dummy()), 1)[0].Amount);
        }

        [Test]
        public void AmuletRaisesMaxHpAndCarriedHpIsClamped()
        {
            var r = Fight(Fighter("A", 100, ("amulet_of_vigor", 0, 0)), Fighter("B", 10, ("dagger", 0, 0)));
            Assert.AreEqual(120, r.Final[0].MaxHp);
            var a = Fighter("A", 100);
            a.Hp = 500;
            var over = Fight(a, Fighter("B", 10, ("dagger", 0, 0)));
            Assert.AreEqual(100, over.Final[0].MaxHp);
            Assert.LessOrEqual(over.Final[0].Hp, 100);
        }

        [Test]
        public void EmberGemMakesAdjacentWeaponsBurn()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("ember_gem", 1, 0)), Dummy());
            var applied = r.Events.First(e => e.Type == SimEventType.DotApplied);
            Assert.AreEqual((4000, false, 2, 1), (applied.T, applied.DotIsPoison, applied.Amount, applied.Side));
        }

        [Test]
        public void RingOfHasteSpeedsAdjacentSword()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("ring_of_haste", 1, 0)), Dummy());
            CollectionAssert.AreEqual(new[] { 4000, 7000 }, FireTimes(r, 0, "iron_sword").Take(2)); // hasted for 1s from 5s
        }

        [Test]
        public void FrostRingFreezesEnemyWeapon()
        {
            var r = Fight(Fighter("A", 1000, ("frost_ring", 0, 0)), Fighter("B", 1000, ("iron_sword", 0, 0)));
            CollectionAssert.AreEqual(new[] { 4000, 10000 }, FireTimes(r, 1, "iron_sword").Take(2));
        }

        [Test]
        public void TarFlaskSlowsEnemyWeapon()
        {
            var r = Fight(Fighter("A", 1000, ("tar_flask", 0, 0)), Fighter("B", 1000, ("iron_sword", 0, 0)));
            CollectionAssert.AreEqual(new[] { 4000, 9500 }, FireTimes(r, 1, "iron_sword").Take(2));
        }

        [Test]
        public void HorseChargesAdjacentMeleeWeapon()
        {
            // Horse 1.5s every 4s: the sword fires at 4s, then 1.5s early at 6.5s.
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("horse", 1, 0)), Dummy());
            CollectionAssert.AreEqual(new[] { 4000, 6500 }, FireTimes(r, 0, "iron_sword").Take(2));
        }

        [Test]
        public void BattleStandardShieldsWhenAdjacentFires()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0), ("battle_standard", 1, 0)), Dummy());
            var s = r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0);
            Assert.AreEqual((4000, 2), (s.T, s.Amount));
        }

        [Test]
        public void BurnTicksAndDecays()
        {
            var r = Fight(Fighter("A", 100, ("fire_staff", 0, 0)), Dummy());
            var burns = Damage(r, 1).Where(e => e.Kind == DamageKind.Burn && e.T < 10000).Select(e => (e.T, e.Amount));
            CollectionAssert.AreEqual(new[] { (5500, 3), (6000, 2), (6500, 1) }, burns);
        }

        [Test]
        public void PoisonIgnoresShieldAndNeverDecays()
        {
            var r = Fight(Fighter("A", 100, ("venom_blade", 0, 0)), Fighter("B", 1000, ("iron_helm", 0, 0)));
            var p = Damage(r, 1).Where(e => e.Kind == DamageKind.Poison && e.T < 9000).Select(e => (e.T, e.Amount, e.Blocked));
            CollectionAssert.AreEqual(new[] { (6000, 1, 0), (7000, 1, 0), (8000, 1, 0) }, p);
        }

        [Test]
        public void HealingPotionFiresOnceBelowThreshold()
        {
            var r = Fight(Fighter("A", 1000, ("greataxe", 0, 0)), Fighter("B", 50, ("healing_potion", 0, 0)));
            var heals = r.Events.Where(e => e.Type == SimEventType.Heal && e.Side == 1).ToList();
            Assert.AreEqual(1, heals.Count);
            Assert.AreEqual((8000, 25), (heals[0].T, heals[0].Amount));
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
            // The helm's 5 battle-start shield soaks the first sudden death hit before any HP is lost.
            var r = Fight(Fighter("A", 50, ("iron_helm", 0, 0)), Fighter("B", 50));
            var first = r.Events.First(e => e.Type == SimEventType.Damage && e.Kind == DamageKind.SuddenDeath && e.Side == 0);
            Assert.AreEqual(Math.Min(5, first.Amount), first.Blocked);
            Assert.Greater(first.Blocked, 0);
        }

        [Test]
        public void RecordsOneFramePerTick()
        {
            var r = Fight(Fighter("A", 100, ("iron_sword", 0, 0)), Dummy(20), 1, true);
            Assert.AreEqual(12000 / 100 + 1, r.Frames.Count);
            Assert.AreEqual(1000, r.Frames[10].Fighters[0].Items[0].Progress);
        }

        [Test]
        public void BuffsApplyForOneBattle()
        {
            var a = Fighter("A", 100, ("iron_sword", 0, 0), ("wooden_shield", 1, 0));
            a.Buffs = new FighterBuffs { weaponDamage = 3, startShield = 25, chargeSpeedPct = 25 };
            var r = Fight(a, Dummy());
            var first = Damage(r, 1)[0];
            Assert.AreEqual((11, 3200), (first.Amount, first.T));
            var s = r.Events.First(e => e.Type == SimEventType.Shield && e.T == 0);
            Assert.AreEqual((0, 25), (s.Side, s.Amount));
            Assert.AreEqual(4300, FireTimes(r, 0, "wooden_shield")[0]); // 5.3s at +25% speed, rounded up to the 0.1s tick
        }

        [Test]
        public void PreviewShowsEffectiveStats()
        {
            var p = Battle.Preview(Fighter("A", 100, ("shortbow", 0, 0), ("quiver", 1, 0), ("lucky_charm", 1, 2)), Items.Lookup);
            Assert.AreEqual(2143, p.Items[0].EffectiveCooldown);
            Assert.AreEqual(35, p.Items[0].CritPct);
            CollectionAssert.AreEquivalent(new[] { 1, 2 }, p.Items[0].Adjacent);
        }
    }
}
