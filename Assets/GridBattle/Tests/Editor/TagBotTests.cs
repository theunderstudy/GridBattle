using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    public class TagBotTests
    {
        private static readonly Tag[] Blades = { Tag.Physical, Tag.Slashing, Tag.Defensive };

        [SetUp] public void Reset() { Enemies.ResetToDefaults(); Items.ResetToDefaults(); }

        [Test]
        public void TriplesAreEveryUnorderedSetOfThree()
        {
            var t = TagBot.Triples(new[] { Tag.Fire, Tag.Ice, Tag.Holy, Tag.Nature });
            Assert.AreEqual(4, t.Count);
            Assert.AreEqual(560, TagBot.Triples(Enumerable.Range(0, 16).Select(i => (Tag)i).ToList()).Count);
            CollectionAssert.AllItemsAreUnique(t.Select(x => string.Join(",", x)));
        }

        [Test]
        public void ItemsWithMoreOfTheTagsScoreHigher()
        {
            var gladius = Items.Get("legion_gladius"); // Physical, Slashing
            var bow = Items.Get("hunters_bow");        // Physical, Ranged
            Assert.Greater(TagBot.Score(gladius, 1, Blades), TagBot.Score(bow, 1, Blades));
            Assert.Greater(TagBot.Score(bow, 1, Blades), TagBot.Score(Items.Get("lucias_light"), 3, Blades), "a tag match beats any level");
        }

        [Test]
        public void ARunIsTheSameForASeed()
        {
            var a = TagBot.Play(3, Blades, Items.Lookup, Items.All);
            var b = TagBot.Play(3, Blades, Items.Lookup, Items.All);
            Assert.AreEqual((a.Won, a.StepsCleared, a.FightsWon, a.Gold), (b.Won, b.StepsCleared, b.FightsWon, b.Gold));
            CollectionAssert.AreEqual(a.FinalGrid.Select(p => p.defId), b.FinalGrid.Select(p => p.defId));
            Assert.Greater(a.Steps.Count, 0);
        }

        [Test]
        public void TheGridNeverOverlapsAndStepsAddUp()
        {
            foreach (uint seed in new uint[] { 1, 2, 4 })
            {
                var r = TagBot.Play(seed, new[] { Tag.Fire, Tag.Elemental, Tag.Holy }, Items.Lookup, Items.All);
                foreach (var s in r.Steps)
                    CollectionAssert.IsEmpty(GridMath.ValidateGrid(new ItemGrid(s.GridWidth, 3, s.Grid), Items.Lookup), $"seed {seed} {s.Label}");
                Assert.AreEqual(r.Steps.Count(s => s.Won), r.FightsWon, $"seed {seed} fights");
                Assert.IsTrue(r.Won || r.StepsCleared < Run.StepsPerAct * Run.Acts);
            }
        }
    }
}
