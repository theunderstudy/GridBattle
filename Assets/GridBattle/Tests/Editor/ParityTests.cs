using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>
    /// RNG and seed hashing still match the web (TypeScript) build exactly. The fight, map and whole-run
    /// snapshots are this build's own (Inferno content), so they catch unintended changes. When content or
    /// tuning changes on purpose, regenerate them from the Snapshot helpers' output.
    /// </summary>
    public class ParityTests
    {
        [Test]
        public void RngMatchesMulberry32()
        {
            var r = new Rng(42);
            Assert.AreEqual(0.6011037519201636, r.Next(), 0);
            Assert.AreEqual(0.44829055899754167, r.Next(), 0);
            Assert.AreEqual(0.8524657934904099, r.Next(), 0);
        }

        [Test]
        public void DeriveSeedMatchesFnv1a()
        {
            Assert.AreEqual(1271872987u, Seeds.Derive(7, "map", 1));
            Assert.AreEqual(2486104146u, Seeds.Derive(123, "a1s0c0", "battle"));
            Assert.AreEqual(2962082507u, Seeds.Derive(4000000000u, "x", 6));
        }

        public static string MapSnapshot(uint seed) => string.Join(",", Run.New(seed).map.Select(s => string.Join("/",
            s.choices.Select(c => c.HasEnemy ? c.enemyId : c.type.ToString().ToLowerInvariant()))));

        [Test]
        public void MapForSeedMatches()
        {
            const string expected = "wild_boar/leopard,poacher/she_wolf,lost_pilgrim/lion,virtuous_pagan/penthesilea,charon,shop,hector/hornets,cleopatra,minos/wolf_pack,cerberus,ciacco,spendthrift/shop/rest,plutus,argenti,phlegyas,furies/gate_demon,farinata/shop/rest,medusa/heretic,harpy_flock/pier,centaur/minotaur,capaneus/usurer,shop,geryon,thief/ulysses,bertran/malebranche,shop,alchemist/hypocrite,nimrod/ugolino,bocca,giant/traitor,shop,lucifer";
            Assert.AreEqual(expected, MapSnapshot(5));
        }

        [Test]
        public void FightWithRandomnessMatches()
        {
            var a = H.FighterW("A", 100, 3, ("hunters_bow", 0, 0), ("leopard_claw", 1, 0), ("frozen_tears_of_ptolomea", 1, 2), ("tomb_brand", 2, 0));
            var b = H.FighterW("B", 100, 3, ("sparking_dagger", 0, 0), ("rain_of_filth", 0, 2), ("flail_of_the_wrathful", 1, 0), ("ember_of_the_tombs", 2, 0));
            var r = H.Fight(a, b, 99);
            Assert.AreEqual((1, 17000, 111, -2, 10), (r.Winner, r.DurationMs, r.Events.Count, r.Final[0].Hp, r.Final[1].Hp));
        }

        public static string RunSnapshot(uint seed)
        {
            var r = H.PlayBot(seed);
            return $"{seed}:{r.phase.ToString().ToLowerInvariant()}:{r.act}:{r.step}:{r.hp}:{r.gold}:{r.stats.fightsWon}:{r.board.grid.width}:" +
                string.Join(";", r.board.grid.items.Select(i => $"{i.defId}@{i.x},{i.y}" + (i.Level > 1 ? "^" + i.Level : ""))) + "|" +
                string.Join(";", r.board.bench.items.Select(i => i.defId));
        }

        [TestCase(1u, "1:dead:1:6:0:25:5:3:pilgrims_staff@0,0;pilgrims_buckler@1,0;thorn_of_the_dark_wood@2,0;infernal_gale@1,2^2|lions_fang;roman_scutum")]
        [TestCase(2u, "2:dead:1:2:0:13:2:3:pilgrims_staff@0,0;pilgrims_buckler@1,0^2;whetstone@1,2|")]
        [TestCase(3u, "3:dead:1:3:0:17:3:3:pilgrims_staff@0,0;pilgrims_buckler@1,0;she_wolf_hide@2,0;rags@1,2|thorn_of_the_dark_wood")]
        [TestCase(4u, "4:dead:1:1:0:9:1:3:pilgrims_staff@0,0;pilgrims_buckler@1,0;infernal_gale@1,2|")]
        [TestCase(5u, "5:dead:1:6:0:25:5:3:pilgrims_staff@0,0;pilgrims_buckler@1,0;centurion_helm@1,2;hunters_bow@2,0|roman_scutum;virgils_laurel")]
        [TestCase(6u, "6:dead:1:4:0:21:4:3:pilgrims_staff@0,0;pilgrims_buckler@1,0;virgils_laurel@1,2;lions_fang@2,0^2|lions_fang")]
        [TestCase(7u, "7:dead:1:4:0:21:4:3:pilgrims_staff@0,0;pilgrims_buckler@1,0^2;infernal_gale@1,2;whetstone@2,0^2|")]
        [TestCase(8u, "8:dead:1:1:0:9:1:3:pilgrims_staff@0,0;pilgrims_buckler@1,0;infernal_gale@1,2|")]
        public void WholeBotRunMatches(uint seed, string expected) => Assert.AreEqual(expected, RunSnapshot(seed));
    }
}
