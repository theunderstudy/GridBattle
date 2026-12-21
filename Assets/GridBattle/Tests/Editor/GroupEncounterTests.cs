using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>Group encounters: several enemies, each with its own (hidden) grid, sharing one HP pool.</summary>
    public class GroupEncounterTests
    {
        [SetUp] public void Reset() => Enemies.ResetToDefaults();

        private static FighterInput Pack(RunState run) =>
            Run.EnemyFor(run, new MapNode { id = "t", type = NodeType.Fight, enemyId = "wolf_pack" }, Items.Lookup);

        [Test]
        public void AGroupSharesTheSumOfItsMembersHp()
        {
            // With no fixed HP of its own (the shipped Wolf Pack has 75), a group adds up its members.
            var def = Enemies.Get("wolf_pack");
            int shipped = def.Hp;
            def.Hp = 0;
            try
            {
                var run = Run.New(1);
                var pack = Pack(run);
                int one = Run.EnemyHp(run, Enemies.Get("she_wolf").Tier);
                Assert.AreEqual(2 * one, pack.Hp);
                Assert.AreEqual(2 * one, pack.BaseMaxHp);
                Assert.AreEqual(2, pack.Members.Length);
                Assert.IsTrue(pack.Members.All(m => m.Name == "The She-Wolf" && m.Body == BodyType.Beast));
            }
            finally { def.Hp = shipped; }
        }

        [Test]
        public void EachMemberKeepsItsOwnGridWithAGapBetween()
        {
            var pack = Pack(Run.New(1));
            var wolf = Enemies.Get("she_wolf").Loadouts[3];
            Assert.AreEqual(wolf.Length * 2, pack.Grid.items.Count);
            Assert.AreEqual((0, 3), (pack.Members[0].X0, pack.Members[0].Width));
            Assert.AreEqual((4, 3), (pack.Members[1].X0, pack.Members[1].Width));
            Assert.AreEqual(7, pack.Grid.width);
            // Every item belongs to exactly one member, and nothing touches across the gap column.
            foreach (var p in pack.Grid.items) Assert.AreEqual(1, pack.Members.Count(m => m.Owns(p)), p.defId);
            CollectionAssert.IsEmpty(GridMath.ValidateGrid(pack.Grid, Items.Lookup));
            Assert.IsFalse(pack.Grid.items.Any(p => p.x == 3), "the gap column is empty");
        }

        [Test]
        public void BothMembersFightAndTheSharedPoolEndsTheFight()
        {
            var pack = Pack(Run.New(1));
            var r = H.Fight(H.Dummy(400), pack, 3);
            var fired = r.Events.Where(e => e.Type == SimEventType.Fire && e.Side == Sides.Enemy).Select(e => r.ItemIndex[e.Uid].X).ToList();
            Assert.IsTrue(fired.Any(x => x < 3), "first wolf's items fire");
            Assert.IsTrue(fired.Any(x => x >= 4), "second wolf's items fire");
            // One pool: the pack's max HP is the summed base plus every member's MaxHp items (the hides), on one bar.
            Assert.AreEqual(Battle.Preview(pack, Items.Lookup).MaxHp, r.Final[Sides.Enemy].MaxHp);
            Assert.GreaterOrEqual(r.Final[Sides.Enemy].MaxHp, pack.Hp);
            Assert.AreEqual(Sides.Enemy, r.Winner);
        }

        [Test]
        public void SingleEnemiesAreOneMemberCoveringTheirGrid()
        {
            var run = Run.New(1);
            var lion = Run.EnemyFor(run, new MapNode { id = "t", type = NodeType.Fight, enemyId = "lion" }, Items.Lookup);
            Assert.AreEqual(1, lion.Members.Length);
            Assert.AreEqual((0, lion.Grid.width), (lion.Members[0].X0, lion.Members[0].Width));
            Assert.AreEqual(Run.EnemyHp(run, EnemyTier.Normal), lion.Hp);
        }
    }
}
