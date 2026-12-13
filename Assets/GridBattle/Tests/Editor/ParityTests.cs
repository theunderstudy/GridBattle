using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>
    /// RNG and seed hashing still match the web (TypeScript) build exactly. The fight, map and whole-run
    /// snapshots are this build's own (Forest content, rebalanced weapons), so they catch unintended changes.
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

        [Test]
        public void MapForSeedMatches()
        {
            const string expected = "wolf,wild_boar/wolf,rest/shop/wild_boar,wild_boar/poacher,hedge_witch/alpha_wolf,shop,tree_ent," +
                "highwayman/druid,spider_swarm/highwayman,rest/shop/highwayman,highwayman/dire_wolf,forest_troll/spider_queen,shop,hollow_hag," +
                "forest_ogre/night_stalker,night_stalker/wisp_swarm,rest/shop/wisp_swarm,forest_ogre/ranger,wild_hunt_knight/elder_druid,shop,heartwood_ancient";
            var map = Run.New(5).map;
            string actual = string.Join(",", map.Select(s => string.Join("/",
                s.choices.Select(c => c.HasEnemy ? c.enemyId : c.type.ToString().ToLowerInvariant()))));
            Assert.AreEqual(expected, actual);
        }

        [Test]
        public void FightWithRandomnessMatches()
        {
            var a = H.FighterW("A", 100, 3, ("shortbow", 0, 0), ("lucky_charm", 1, 0), ("frost_ring", 1, 1), ("fire_staff", 2, 0));
            var b = H.FighterW("B", 100, 3, ("dagger", 0, 0), ("tar_flask", 0, 2), ("flail", 1, 0), ("ember_gem", 1, 2));
            var r = H.Fight(a, b, 99);
            Assert.AreEqual((0, 18000, 72, 35, 0), (r.Winner, r.DurationMs, r.Events.Count, r.Final[0].Hp, r.Final[1].Hp));
        }

        [TestCase(1u, "1:dead:1:6:0:24:4:4:iron_sword@0,0;buckler@1,0|dagger;fire_bomb;battle_standard")]
        [TestCase(2u, "2:dead:1:6:0:24:4:4:iron_sword@0,0;buckler@1,0^2|wolf_tail;thick_bark;tree_sap")]
        [TestCase(3u, "3:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0|wolf_tail;shortbow;gnarled_branch")]
        [TestCase(4u, "4:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0|poison_vial;tar_flask;gnarled_branch")]
        [TestCase(5u, "5:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0|spiked_shield;wolf_fang;boar_tusk")]
        [TestCase(6u, "6:dead:1:6:0:24:4:4:iron_sword@0,0;buckler@1,0|throwing_axes;dagger")]
        [TestCase(7u, "7:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0|frost_ring;whetstone;tree_sap")]
        [TestCase(8u, "8:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0|spiked_shield;oaken_club;boar_tusk")]
        public void WholeBotRunMatches(uint seed, string expected)
        {
            var r = H.PlayBot(seed);
            string actual = $"{seed}:{r.phase.ToString().ToLowerInvariant()}:{r.act}:{r.step}:{r.hp}:{r.gold}:{r.stats.fightsWon}:{r.board.grid.width}:" +
                string.Join(";", r.board.grid.items.Select(i => $"{i.defId}@{i.x},{i.y}" + (i.Level > 1 ? "^" + i.Level : ""))) + "|" +
                string.Join(";", r.board.bench.items.Select(i => i.defId));
            Assert.AreEqual(expected, actual);
        }
    }
}
