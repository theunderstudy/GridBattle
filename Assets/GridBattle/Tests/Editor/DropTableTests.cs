using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>The player's drop table: bands of circles with their own rarity weights and items (GridBattle › Drop Table).</summary>
    public class DropTableTests
    {
        [TearDown]
        public void Reset() => DropTables.ResetToDefaults();

        [Test]
        public void TheBuiltInTableIsValidAndCoversTheWholeInferno()
        {
            CollectionAssert.IsEmpty(DropTables.Validate(DropTables.Defaults, Items.Lookup));
            Assert.AreEqual(4, DropTables.Defaults.Length);
            for (int c = 0; c <= 9; c++) Assert.AreEqual(1, DropTables.Defaults.Count(b => b.Covers(c)), $"circle {c}");
            CollectionAssert.AreEqual(new[] { "The Dark Wood, Limbo & Lust", "Gluttony to Wrath", "The City of Dis", "Malebolge & Cocytus" }, DropTables.Defaults.Select(b => b.Label));
        }

        [Test]
        public void ShallowBandsLeanCommonAndDeepBandsLeanRareAndEpic()
        {
            var bands = DropTables.Defaults;
            for (int i = 1; i < bands.Length; i++)
            {
                double Share(DropBandDef b, Rarity r) => (double)b.Weights[(int)r] / b.Weights.Sum();
                Assert.Less(Share(bands[i], Rarity.Common), Share(bands[i - 1], Rarity.Common), $"{bands[i].Label}: fewer commons than {bands[i - 1].Label}");
                Assert.GreaterOrEqual(Share(bands[i], Rarity.Rare) + Share(bands[i], Rarity.Epic), Share(bands[i - 1], Rarity.Rare) + Share(bands[i - 1], Rarity.Epic));
            }
            Assert.AreEqual(0, bands[0].Weights[(int)Rarity.Epic], "no epics in the dark wood");
            Assert.Greater(bands[bands.Length - 1].Weights[(int)Rarity.Epic], 0, "epics in Cocytus");
        }

        [Test]
        public void EveryBandOffersOnlyGeneralItemsItHasReached()
        {
            foreach (var b in DropTables.Defaults)
            {
                Assert.IsNotEmpty(b.Items, b.Label);
                foreach (var id in b.Items)
                {
                    var d = Items.Get(id);
                    Assert.IsFalse(d.IsExclusive, $"{b.Label}: {id} is exclusive gear");
                    Assert.Less(d.ShopCircle, 0, $"{b.Label}: {id} is a merchant special");
                    Assert.LessOrEqual(d.MinCircle, b.MaxCircle, $"{b.Label}: {id} is unlocked deeper than the band");
                }
                foreach (Rarity r in new[] { Rarity.Common, Rarity.Rare })
                    Assert.IsTrue(b.Items.Any(id => Items.Get(id).Rarity == r), $"{b.Label} has no {r} items");
            }
            // Every plain item is offered somewhere; the table is a small set, the named gear stays out.
            var offered = DropTables.Defaults.SelectMany(b => b.Items).Distinct().ToList();
            CollectionAssert.AreEquivalent(Items.All.Where(d => !d.IsExclusive && d.ShopCircle < 0).Select(d => d.Id), offered);
            Assert.That(offered.Count, Is.InRange(25, 40), "a basic set, not the whole roster");
            foreach (var id in new[] { "leopard_claw", "charons_oar", "minos_tail", "cerberus_collar", "plutus_hoard", "chirons_longbow", "harpy_talons", "capaneus_blade", "furys_lash", "barbariccias_trumpet" })
                CollectionAssert.DoesNotContain(offered, id, "signature gear is never in the table");
        }

        [Test]
        public void SignatureGearDropsOnlyFromTheFightsThatCarryIt()
        {
            var signature = Items.All.Where(d => d.Exclusive == Exclusivity.Signature).ToList();
            Assert.AreEqual(18, signature.Count);
            foreach (var d in signature)
            {
                var wearers = Enemies.All.Where(e => e.Loadouts.Values.Any(l => l.Any(p => p.defId == d.Id))).Select(e => e.Id).ToList();
                Assert.IsNotEmpty(wearers, $"{d.Id} is on no board, so it could never drop");
            }
            // Never from the general slots, whatever the circle; from the wearer's gear it can.
            for (uint seed = 1; seed <= 200; seed++)
            {
                var general = Loot.Roll(seed, 1, 9, EnemyTier.Normal, "Nobody", new string[0], Items.All);
                Assert.IsFalse(general.Any(o => Items.Get(o.defId).Exclusive == Exclusivity.Signature), $"seed {seed}");
            }
            var charon = Enemies.Get("charon");
            Assert.IsTrue(Enumerable.Range(1, 100).Any(seed => Loot.Roll((uint)seed, 1, 1, charon.Tier, charon.Name, charon.Loadouts[3].Select(p => p.defId), Items.All)
                .Any(o => o.defId == "charons_oar" && o.IsDrop)), "Charon can drop his oar");
            Assert.IsEmpty(GridMath.ValidateGrid(new ItemGrid(3, 3, Enemies.Get("plutus").Loadouts[3]), Items.Lookup), "Plutus wears his hoard");
        }

        [Test]
        public void TheStartingKitAndTheDarkWoodsSpoilsStopDroppingDeepDown()
        {
            string[] kit = { "pilgrims_staff", "pilgrims_buckler", "virgils_laurel" };
            var upper = DropTables.BandFor(4);
            var dis = DropTables.BandFor(7);
            var deep = DropTables.BandFor(9);
            foreach (var id in kit)
            {
                CollectionAssert.Contains(upper.Items, id);
                CollectionAssert.DoesNotContain(dis.Items, id);
                CollectionAssert.DoesNotContain(deep.Items, id);
            }
            CollectionAssert.Contains(dis.Items, "hunters_bow");
            CollectionAssert.DoesNotContain(deep.Items, "hunters_bow");
            CollectionAssert.Contains(deep.Items, "legion_gladius", "the legion's gear stays");
        }

        [Test]
        public void ChancePerSlotSplitsARaritysShareAmongItsItemsAndEmptyRaritiesFallThrough()
        {
            var band = new DropBandDef { MinCircle = 0, MaxCircle = 9, Weights = new[] { 50, 30, 20, 0 }, Items = new[] { "legion_gladius", "whetstone", "charons_oar" } };
            Assert.AreEqual(0.25, DropTables.ChancePerSlot(band, Items.Get("legion_gladius"), Items.Lookup), 1e-9, "commons share 50% between two");
            Assert.AreEqual(0.50, DropTables.ChancePerSlot(band, Items.Get("charons_oar"), Items.Lookup), 1e-9, "the lone rare also gets the epic weight, since there are no epics");
            Assert.AreEqual(0, DropTables.ChancePerSlot(band, Items.Get("furys_lash"), Items.Lookup), "not in the band");
        }

        [Test]
        public void ValidationCatchesGapsOverlapsAndBadBands()
        {
            var a = new DropBandDef { Label = "A", MinCircle = 0, MaxCircle = 4, Weights = new[] { 1, 1, 0, 0 }, Items = new[] { "legion_gladius", "charons_oar" } };
            var b = new DropBandDef { Label = "B", MinCircle = 4, MaxCircle = 8, Weights = new[] { 1, 0, 0, 0 }, Items = new[] { "legion_gladius", "legion_gladius" } };
            var problems = DropTables.Validate(new[] { a, b }, Items.Lookup);
            CollectionAssert.Contains(problems, "Circle 4 is in 2 bands");
            CollectionAssert.Contains(problems, "Circle 9 is in no band");
            CollectionAssert.Contains(problems, "B: legion_gladius is listed twice");
            var c = new DropBandDef { Label = "C", MinCircle = 0, MaxCircle = 9, Weights = new[] { 0, 0, 0, 0 }, Items = new[] { "nope" } };
            var more = DropTables.Validate(new[] { c }, Items.Lookup);
            CollectionAssert.Contains(more, "C: every weight is 0");
            CollectionAssert.Contains(more, "C: unknown item nope");
            var d = new DropBandDef { Label = "D", MinCircle = 0, MaxCircle = 9, Weights = new[] { 1, 0, 5, 0 }, Items = new[] { "legion_gladius" } };
            CollectionAssert.Contains(DropTables.Validate(new[] { d }, Items.Lookup), "D: Epic has weight but no items");
        }

        [Test]
        public void LootAndTheMerchantReadTheLoadedTable()
        {
            DropTables.Load(new[]
            {
                new DropBandDef { Label = "Only oars", MinCircle = 0, MaxCircle = 9, Weights = new[] { 1, 1, 1, 1 }, Items = new[] { "charons_oar", "no_such_item" } },
            });
            CollectionAssert.AreEqual(new[] { "charons_oar" }, Loot.EligibleGeneral(Items.All, 1, 3).Select(x => x.Id), "unknown ids are skipped");
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 1 }, Loot.RarityWeights(1, 8));
            var offers = Loot.Roll(7, 1, 0, EnemyTier.Normal, "Nobody", new string[0], Items.All);
            Assert.AreEqual(1, offers.Count, "only one distinct general item exists");
            Assert.AreEqual("charons_oar", offers[0].defId);
            CollectionAssert.AreEqual(new[] { "charons_oar" }, Loot.RollShopItems(7, 1, 0, Items.All, 5));
            DropTables.ResetToDefaults();
            Assert.Greater(Loot.EligibleGeneral(Items.All, 1, 3).Count, 1);
        }

        [Test]
        public void BandForFallsBackToTheNearestBand()
        {
            DropTables.Load(new[]
            {
                new DropBandDef { Label = "Low", MinCircle = 0, MaxCircle = 2, Weights = new[] { 1, 0, 0, 0 }, Items = new[] { "legion_gladius" } },
                new DropBandDef { Label = "High", MinCircle = 6, MaxCircle = 7, Weights = new[] { 1, 0, 0, 0 }, Items = new[] { "legion_gladius" } },
            });
            Assert.AreEqual("Low", DropTables.BandFor(1).Label);
            Assert.AreEqual("Low", DropTables.BandFor(4).Label, "a gap takes the band above it");
            Assert.AreEqual("High", DropTables.BandFor(9).Label);
            DropTables.Load(new DropBandDef[0]);
            Assert.IsNull(DropTables.BandFor(0));
            Assert.IsEmpty(Loot.EligibleGeneral(Items.All, 1, 0));
        }
    }
}
