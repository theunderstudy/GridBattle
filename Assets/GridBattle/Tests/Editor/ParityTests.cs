using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>Reference values produced by the web (TypeScript) build: the port must match them exactly,
    /// so a seed means the same map, loot and fights in both versions.</summary>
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
            const string expected = "armored_guard/bandit,armored_guard/poacher,rest/shop/armored_guard,cutpurse/skeleton_archer," +
                "frost_witch/knight_captain,shop,bandit_king,highwayman/plague_doctor,skeleton_knight/highwayman,rest/shop/highwayman," +
                "highwayman/cultist,troll/assassin,shop,lich,dragon_cultist/shadow,shadow/ogre,rest/shop/ogre,dragon_cultist/warpriest," +
                "champion/archmage,shop,warlord";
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
            Assert.AreEqual((1, 22000, 87, -6, 7), (r.Winner, r.DurationMs, r.Events.Count, r.Final[0].Hp, r.Final[1].Hp));
        }

        [TestCase(1u, "1:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0;whetstone@1,2|shortbow;wooden_shield;healing_potion")]
        [TestCase(2u, "2:dead:1:6:0:24:4:4:iron_sword@0,0;buckler@1,0;whetstone@1,2|iron_helm;lucky_charm;dagger;holy_water")]
        [TestCase(3u, "3:dead:1:6:0:24:4:4:iron_sword@0,0;buckler@1,0;whetstone@1,2|wooden_shield;spear;throwing_axes;frost_ring")]
        [TestCase(4u, "4:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0;whetstone@1,2|poison_vial;quiver;dagger")]
        [TestCase(5u, "5:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0;whetstone@1,2|blood_blade;tar_flask;ring_of_haste")]
        [TestCase(6u, "6:dead:1:4:0:17:3:3:iron_sword@0,0;buckler@1,0;whetstone@1,2|quiver;fire_staff;shortbow")]
        [TestCase(7u, "7:dead:1:6:0:24:4:4:iron_sword@0,0;buckler@1,0;whetstone@1,2|battle_standard;quiver;holy_water;shortbow")]
        // Seed 8 picks up a second Iron Sword. The web build (no merging) kept it on the bench; here it merges
        // into the grid sword (^2 = level 2). Everything else about the run is unchanged.
        [TestCase(8u, "8:dead:1:6:0:24:4:4:iron_sword@0,0^2;buckler@1,0;whetstone@1,2|ember_gem;mend_ring;fire_staff")]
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
