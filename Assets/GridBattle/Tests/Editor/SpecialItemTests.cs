using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using static GridBattle.Tests.H;

namespace GridBattle.Tests
{
    /// <summary>The Inferno's tag rules and its new mechanics: implied parents, pierce, shatter, enemy-fire triggers, uses per battle.</summary>
    public class InfernoItemTests
    {
        private static readonly Dictionary<string, ItemDef> Test = new Dictionary<string, ItemDef>
        {
            { "torch", new ItemDef { Id = "torch", Name = "torch", W = 1, H = 1, Tags = new[] { Tag.Fire }, Cooldown = 1000, Description = "",
                Effects = new[] { new Effect { Trigger = Trigger.OnFire, Action = GameAction.Burn(3) } } } },
            { "plate", new ItemDef { Id = "plate", Name = "plate", W = 1, H = 1, Tags = new[] { Tag.Armour }, Cooldown = 0, Description = "",
                Effects = new[] { new Effect { Trigger = Trigger.OnBattleStart, Action = GameAction.Shield(5) } } } },
        };

        private static ItemDef Get(string id) => Test.TryGetValue(id, out var d) ? d : Items.Get(id);

        private static BattleResult FightT(FighterInput a, FighterInput b) => Battle.Simulate(a, b, new BattleOptions { Seed = 1, GetDef = Get });

        private static int Uid(BattleResult r, int side, string id) => r.ItemIndex.First(kv => kv.Value.Side == side && kv.Value.DefId == id).Key;

        // ---------------- tags ----------------

        [Test]
        public void ItemsHaveOnlyTheTagsTheyList()
        {
            Assert.IsTrue(Items.Get("virgils_laurel").HasTag(Tag.Holy));
            Assert.IsFalse(Items.Get("sparking_dagger").HasTag(Tag.Elemental), "Lightning doesn't imply Elemental");
            Assert.IsTrue(Items.Get("hunters_bow").HasTag(Tag.Physical), "listed");
            Assert.IsFalse(Items.Get("hunters_bow").HasTag(Tag.Slashing));
            CollectionAssert.AreEqual(new[] { Tag.Holy }, Items.Get("light_of_the_noble_castle").Tags, "Pure items became Holy");
            CollectionAssert.AreEqual(new[] { Tag.Blunt, Tag.Holy }, Items.Get("pilgrims_staff").Tags, "Blunt and Holy (Holy added 2026-12-22)");
            Assert.IsTrue(Items.Get("legion_gladius").DealsDamage);
            Assert.IsFalse(Items.Get("whetstone").DealsDamage, "a passive isn't a weapon");
            Assert.IsFalse(Items.Get("mire_caked_mail").DealsDamage, "poison isn't damage");
        }

        [Test]
        public void EveryItemHasAtLeastOneTagAndOnlyChartTags()
        {
            foreach (var d in Items.All)
            {
                Assert.IsNotEmpty(d.Tags, d.Id);
                foreach (var t in d.Tags) Assert.IsTrue(TagRules.IsValid(t), d.Id + " " + t);
            }
        }

        [Test]
        public void PilgrimsStaffCountsAHolyLaurel()
        {
            Assert.AreEqual(10, Damage(Fight(Fighter("A", 100, ("pilgrims_staff", 0, 0), ("virgils_laurel", 1, 0)), Dummy()), 1)[0].Amount);
            Assert.AreEqual(7, Damage(Fight(Fighter("A", 100, ("pilgrims_staff", 0, 0)), Dummy()), 1)[0].Amount);
        }

        [Test]
        public void CerberusCollarStacksItsDemonicAndSulphurBonuses()
        {
            // The collar (1x2 at the top left) touches Charon's Oar (Demonic) beside it and Rain of Filth (Sulphur) below.
            var r = Fight(FighterW("A", 100, 3, ("cerberus_collar", 0, 0), ("charons_oar", 1, 0), ("rain_of_filth", 0, 2)), Dummy());
            int collar = Uid(r, 0, "cerberus_collar");
            Assert.AreEqual(12, Damage(r, 1).First(e => e.Kind == DamageKind.Hit && e.SourceUid == collar).Amount);
        }

        // ---------------- new mechanics ----------------

        [Test]
        public void PiercingDamageIgnoresShield()
        {
            var r = Fight(Fighter("A", 100, ("minotaur_horn", 0, 0)), Fighter("B", 1000, ("centurion_helm", 0, 0)));
            var hit = Damage(r, 1).First(e => e.Kind == DamageKind.Hit);
            Assert.AreEqual((4000, 11, 0), (hit.T, hit.Amount, hit.Blocked), "8, and +3 because the horn is Piercing itself");
            Assert.IsTrue(Items.Get("minotaur_horn").Effects[0].Action.Pierce);
        }

        [Test]
        public void TheGiantsCudgelShattersShieldBeforeItHits()
        {
            var r = Fight(FighterW("A", 100, 3, ("giants_cudgel", 0, 0)), Fighter("B", 1000, ("centurion_helm", 0, 0)));
            var shatter = r.Events.First(e => e.Type == SimEventType.Shatter);
            Assert.AreEqual((9000, 1, 15), (shatter.T, shatter.Side, shatter.Amount));
            var hit = Damage(r, 1).First(e => e.Kind == DamageKind.Hit);
            Assert.AreEqual((9000, 60, 0), (hit.T, hit.Amount, hit.Blocked), "nothing left to block the blow");
        }

        [Test]
        public void DemonicBladesHurtTheirWielder()
        {
            var r = Fight(Fighter("A", 100, ("furys_lash", 0, 0)), Dummy());
            int lash = Uid(r, 0, "furys_lash");
            var self = Damage(r, 0).First(e => e.Kind == DamageKind.Hit);
            Assert.AreEqual((4000, 3, lash), (self.T, self.Amount, self.SourceUid));
            Assert.AreEqual(10, Damage(r, 1)[0].Amount);
        }

        [Test]
        public void BarbricciasTrumpetHastesEverythingAndPoisonsItsOwner()
        {
            var r = Fight(FighterW("A", 100, 3, ("barbariccias_trumpet", 0, 0), ("legion_gladius", 1, 0), ("pilgrims_buckler", 2, 0)), Dummy());
            var hastes = r.Events.Where(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Haste && e.T == 6000 && e.Side == 0).ToList();
            Assert.AreEqual(3, hastes.Count, "all three items, the trumpet included");
            var poison = r.Events.First(e => e.Type == SimEventType.DotApplied && e.Side == 0);
            Assert.AreEqual((6000, true, 1), (poison.T, poison.DotIsPoison, poison.Amount));
        }

        [Test]
        public void DesertSandsFreezesEachEnemyItemAsItFires()
        {
            var r = Fight(Fighter("A", 1000, ("desert_sands", 0, 0)), Fighter("B", 1000, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0)));
            int gladius = Uid(r, 1, "legion_gladius"), buckler = Uid(r, 1, "pilgrims_buckler");
            var freezes = r.Events.Where(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Freeze).ToList();
            Assert.AreEqual((4000, 1, gladius, 500), (freezes[0].T, freezes[0].Side, freezes[0].Uid, freezes[0].Ms), "the gladius fires first and freezes");
            Assert.IsTrue(freezes.Any(e => e.Uid == buckler && e.T == 5000), "then the buckler");
            CollectionAssert.AreEqual(new[] { 4000, 8500 }, FireTimes(r, 1, "legion_gladius").Take(2), "half a second lost every time");
        }

        [Test]
        public void PitchOfMalebolgeFiresOnlyTwicePerBattle()
        {
            var r = Fight(Fighter("A", 1000, ("pitch_of_malebolge", 0, 0)), Fighter("B", 1000, ("centurion_helm", 0, 0)));
            CollectionAssert.AreEqual(new[] { 6000, 12000 }, FireTimes(r, 0, "pitch_of_malebolge"));
            Assert.AreEqual(0, r.Final[0].Items[0].UsesLeft);
        }

        [Test]
        public void TheLeadenCloakShieldsAtTheStartButSlowsEveryItem()
        {
            var r = Fight(Fighter("A", 100, ("legion_gladius", 0, 0), ("leaden_cloak", 1, 0)), Dummy());
            var s = r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0);
            Assert.AreEqual((0, 25), (s.T, s.Amount));
            Assert.Greater(FireTimes(r, 0, "legion_gladius")[0], 4000, "10% slower");
            Assert.AreEqual(4500, FireTimes(r, 0, "legion_gladius")[0], "4s at 90% speed, rounded up to the tick");
        }

        [Test]
        public void CapaneusBladeRagesBelowHalfHp()
        {
            var r = Fight(Fighter("A", 100, ("capaneus_blade", 0, 0)), Fighter("B", 1000, ("legion_gladius", 0, 0)));
            int blade = Uid(r, 0, "capaneus_blade");
            // 8 per hit from 100: below 50 after the seventh hit at 28s.
            var burst = Damage(r, 1).First(e => e.Kind == DamageKind.Hit && e.Amount == 10 && e.SourceUid == blade);
            Assert.AreEqual(28000, burst.T);
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Haste && e.Uid == blade && e.T == 28000 && e.Ms == 4000));
        }

        [Test]
        public void TheCrownOfThreeFacesFreezesThreeEnemyItemsAtBattleStart()
        {
            var r = Fight(Fighter("A", 100, ("crown_of_three_faces", 0, 0)),
                FighterW("B", 100, 3, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0), ("centurion_helm", 2, 0)));
            var freezes = r.Events.Where(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Freeze && e.T == 0 && e.Side == 1).ToList();
            Assert.AreEqual(3, freezes.Count);
            Assert.IsTrue(freezes.All(e => e.Ms == 2000));
            Assert.AreEqual(115, r.Final[0].MaxHp);
        }

        [Test]
        public void VirgilsLaurelCleansesEvery6sAndAddsMaxHp()
        {
            var r = Fight(Fighter("A", 100, ("virgils_laurel", 0, 0)), Fighter("B", 1000, ("tomb_brand", 0, 0)));
            Assert.AreEqual(105, r.Final[0].MaxHp);
            var cleanse = r.Events.First(e => e.Type == SimEventType.Cleanse && e.Side == 0);
            Assert.AreEqual(6000, cleanse.T);
            // Burn applied at 5s ticks at 5.5s and 6s, then the cleanse at 6s ends it until the next brand hit at 10s.
            Assert.IsFalse(Damage(r, 0).Any(e => e.Kind == DamageKind.Burn && e.T > 6000 && e.T < 10000));
        }

        [Test]
        public void TheMessengersWandShieldsCleansesAndPierces()
        {
            // The Tomb Brand burns the wand's owner at 5s, so there is something to cleanse when the wand fires at 5.3s (it is Holy, so its own 15% speed helps it too).
            var r = Fight(Fighter("A", 100, ("messengers_wand", 0, 0)), Fighter("B", 1000, ("centurion_helm", 0, 0), ("tomb_brand", 1, 0)));
            var shield = r.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0);
            Assert.AreEqual((5300, 20), (shield.T, shield.Amount));
            Assert.IsTrue(r.Events.Any(e => e.Type == SimEventType.Cleanse && e.Side == 0 && e.T == 5300));
            Assert.IsFalse(Damage(r, 0).Any(e => e.Kind == DamageKind.Burn && e.T > 5300 && e.T < 10000), "the burn is gone until the brand hits again");
            var hit = Damage(r, 1).First(e => e.Kind == DamageKind.Hit);
            Assert.AreEqual((10, 0), (hit.Amount, hit.Blocked));
        }

        [Test]
        public void BurnDealsDoubleDamageToShield()
        {
            var r = FightT(Fighter("A", 100, ("torch", 0, 0)), Fighter("B", 1000, ("plate", 0, 0)));
            var burns = Damage(r, 1).Where(e => e.Kind == DamageKind.Burn).Take(2).Select(e => (e.T, e.Amount, e.Blocked)).ToList();
            // 3 Burn against 5 Shield: 3 points blocked, using up 5 shield (it would take 6). Next tick has no shield left.
            CollectionAssert.AreEqual(new[] { (1500, 3, 3), (2000, 2, 0) }, burns);
        }
    }
}
