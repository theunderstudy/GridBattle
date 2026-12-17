using System.Collections.Generic;
using System.Linq;
using GridBattle.Content;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class SkillTreeTests
    {
        private static SkillNodeDef N(string id, int[] costs, params string[] requires) =>
            new SkillNodeDef { Id = id, Name = id, Costs = costs, Requires = requires };

        [Test]
        public void ANodeNeedsEveryAttachedNodeOwned()
        {
            var faster = N("faster_blades", new[] { 15 }, "blade_damage", "faster_bows");
            var ranks = new Dictionary<string, int> { { "blade_damage", 1 } };
            Assert.AreEqual(SkillTree.Failure.Locked, SkillTree.CanBuy(faster, ranks, 100), "one of two isn't enough");
            ranks["faster_bows"] = 1;
            Assert.AreEqual(SkillTree.Failure.None, SkillTree.CanBuy(faster, ranks, 100));
        }

        [Test]
        public void RanksCostInOrderAndMaxOut()
        {
            var hp = N("more_hp", new[] { 7, 15 });
            var ranks = new Dictionary<string, int>();
            Assert.AreEqual(7, SkillTree.NextCost(hp, ranks));
            Assert.AreEqual(SkillTree.Failure.Xp, SkillTree.CanBuy(hp, ranks, 6));
            ranks["more_hp"] = 1;
            Assert.AreEqual(15, SkillTree.NextCost(hp, ranks));
            ranks["more_hp"] = 2;
            Assert.IsNull(SkillTree.NextCost(hp, ranks));
            Assert.AreEqual(SkillTree.Failure.Maxed, SkillTree.CanBuy(hp, ranks, 999));
        }

        [Test]
        public void ValidateFindsBrokenLinksDuplicatesAndCycles()
        {
            var problems = SkillTree.Validate(new List<SkillNodeDef>
            {
                N("a", new[] { 5 }, "c"), N("b", new[] { 5 }, "a"), N("c", new[] { 5 }, "b"),
                N("d", new[] { 5 }, "nowhere"), N("d", new[] { 0 }),
            });
            Assert.IsTrue(problems.Any(p => p.StartsWith("Cycle")), string.Join("\n", problems));
            Assert.IsTrue(problems.Any(p => p.Contains("doesn't exist")));
            Assert.IsTrue(problems.Any(p => p.StartsWith("Duplicate")));
            Assert.IsTrue(problems.Any(p => p.Contains("less than 1 XP")));
        }

        [Test]
        public void TheProjectsSkillTreeIsValid()
        {
            var db = GameDatabase.Load();
            Assert.IsNotNull(db?.skillTree, "GameDatabase has no skill tree");
            var defs = db.skillTree.ToDefs();
            CollectionAssert.IsEmpty(SkillTree.Validate(defs));
            Assert.IsTrue(defs.Any(d => d.Requires.Length == 0), "the tree needs at least one starting node");
        }
    }
}
