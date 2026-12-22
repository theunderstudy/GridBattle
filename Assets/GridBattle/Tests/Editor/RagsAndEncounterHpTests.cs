using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class RagsAndEncounterHpTests
    {
        [SetUp] public void Reset() { Enemies.ResetToDefaults(); Items.ResetToDefaults(); }

        [Test]
        public void RagsHealFourEverySevenSeconds()
        {
            var me = H.Fighter("Me", 100, ("rags", 0, 0));
            me.Hp = 50;
            var r = H.Fight(me, H.Dummy(), 1);
            var heals = r.Events.Where(e => e.Type == SimEventType.Heal && e.Side == 0).Take(2).Select(e => (e.T, e.Amount)).ToList();
            CollectionAssert.AreEqual(new[] { (7000, 4), (14000, 4) }, heals);
        }

        [Test]
        public void AnEncounterWithFixedHpUsesItEverywhereOnTheMap()
        {
            var run = Run.New(1);
            var node = new MapNode { id = "t", type = NodeType.Fight, enemyId = "lion" };
            Assert.AreEqual(Run.EnemyHp(run, EnemyTier.Normal), Run.EnemyFor(run, node, Items.Lookup).Hp, "0 = scales with the map");
            Enemies.Get("lion").Hp = 77;
            try
            {
                Assert.AreEqual(77, Run.EnemyFor(run, node, Items.Lookup).Hp);
                run.step = 5;
                Assert.AreEqual(77, Run.EnemyFor(run, node, Items.Lookup).Hp, "fixed HP doesn't scale");
            }
            finally { Enemies.Get("lion").Hp = 0; }
        }

        [Test]
        public void AGroupsFixedHpReplacesTheSummedPool()
        {
            var run = Run.New(1);
            var node = new MapNode { id = "t", type = NodeType.Fight, enemyId = "wolf_pack" };
            var pack = Enemies.Get("wolf_pack");
            var wolf = Enemies.Get("she_wolf");
            Assert.AreEqual(75, pack.Hp, "the Wolf Pack ships with 75 HP");
            Assert.AreEqual(75, Run.EnemyFor(run, node, Items.Lookup).Hp);
            try
            {
                pack.Hp = 0;
                wolf.Hp = 40;
                Assert.AreEqual(80, Run.EnemyFor(run, node, Items.Lookup).Hp, "members' fixed HP add up");
                pack.Hp = 100;
                Assert.AreEqual(100, Run.EnemyFor(run, node, Items.Lookup).Hp, "the group's own HP wins");
            }
            finally { wolf.Hp = 0; pack.Hp = 75; }
        }

        [Test]
        public void MapEnemiesHitTwentyPercentHarder()
        {
            var run = Run.New(1);
            var node = new MapNode { id = "t", type = NodeType.Fight, enemyId = "lion" };
            Assert.AreEqual(20, Run.EnemyFor(run, node, Items.Lookup).DamagePct);
            int Hit(int pct)
            {
                var me = H.Fighter("A", 100, ("legion_gladius", 0, 0));
                me.DamagePct = pct;
                return H.Fight(me, H.Dummy()).Events.First(e => e.Type == SimEventType.Damage).Amount;
            }
            int plain = Hit(0);
            Assert.AreEqual(JsMath.Round(plain * 1.2), Hit(20));
        }

        [Test]
        public void ScaledHpMatchesTheFirstStepOfEachCircle()
        {
            Assert.AreEqual(20, Run.ScaledEnemyHp(0, EnemyTier.Normal), "the dark wood, step 1");
            Assert.Greater(Run.ScaledEnemyHp(9, EnemyTier.Boss), Run.ScaledEnemyHp(9, EnemyTier.Normal));
        }
    }
}
