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
            const string expected = "hedge_knight,wolf/poacher/wild_boar,outlaw/old_tree/giant_spider,hedge_knight/wild_boar,shop,hedge_witch/alpha_wolf,rest,tree_ent," +
                "bog_witch/highwayman/herbalist,vampire_bats/dire_wolf/mounted_bandit,charcoal_burner/shop,druid/spider_swarm/brown_bear,shop,forest_troll/spider_queen,rest,hollow_hag," +
                "forest_ogre/night_stalker/wisp_swarm,swordmaster/blighted_treant/werewolf,ranger/wild_hunt_knight,werewolf/forest_ogre,shop,siege_crew/elder_druid,rest,heartwood_ancient";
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

        [TestCase(1u, "1:dead:1:2:0:11:2:3:iron_sword@0,0;buckler@1,0;wooden_shield@1,2|battle_standard")]
        [TestCase(2u, "2:dead:1:2:0:11:2:3:iron_sword@0,0;buckler@1,0;tree_sap@1,2|thick_bark")]
        [TestCase(3u, "3:dead:1:3:0:14:3:3:iron_sword@0,0;buckler@1,0;wolf_tail@1,2|shortbow;iron_helm")]
        [TestCase(4u, "4:dead:1:2:0:11:2:3:iron_sword@0,0;buckler@1,0|scabbard;throwing_axes")]
        [TestCase(5u, "5:dead:1:2:0:11:2:3:iron_sword@0,0;buckler@1,0;wolf_tail@1,2|oaken_club")]
        [TestCase(6u, "6:dead:1:3:0:14:3:3:iron_sword@0,0;buckler@1,0;wolf_fang@1,2|throwing_axes;boar_tusk")]
        [TestCase(7u, "7:dead:1:2:0:11:2:3:iron_sword@0,0;buckler@1,0;ember_gem@1,2|boar_tusk")]
        [TestCase(8u, "8:dead:1:1:0:8:1:3:iron_sword@0,0;buckler@1,0|war_totem")]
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
