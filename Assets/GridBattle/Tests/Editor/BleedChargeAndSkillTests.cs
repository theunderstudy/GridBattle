using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>Bleed and the charge queue.</summary>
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
        public void BleedTicksEveryThreeSecondsThroughShieldAndHealingDoesNotRemoveIt()
        {
            var r = FightT(Fighter("A", 100, ("bleeder", 0, 0)), Fighter("B", 1000, ("healer", 0, 0), ("wall", 1, 0)));
            var ticks = Damage(r, 1).Where(e => e.Kind == DamageKind.Bleed && e.T <= 3000).Select(e => (e.T, e.Amount, e.Blocked)).ToList();
            // 10 at 1s, 20 at 2s; the heal at 2.5s leaves it alone (only the Elemental 2 synergy lets heals reduce Bleed).
            CollectionAssert.AreEqual(new[] { (3000, 20, 0) }, ticks);
            Assert.IsFalse(r.Events.Any(e => e.Type == SimEventType.BleedReduced));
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
    }
}
