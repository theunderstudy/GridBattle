using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace GridBattle.Tests
{
    /// <summary>Talents, the starting loadout, Renown unlocks, Act 2 and prize gear (design note 27).</summary>
    public class TalentTests
    {
        [SetUp] public void Reset() { Enemies.ResetToDefaults(); Items.ResetToDefaults(); }

        private static FighterInput With(FighterInput f, params string[] talents) { f.Talents = talents.ToList(); return f; }

        private static ItemPreview At(FighterInput f, int index) => Battle.Preview(f, Items.Lookup).Items[index];

        [Test]
        public void TheTreeMatchesTheSketch()
        {
            Assert.AreEqual(28, Talents.Slots.Length);
            Assert.AreEqual(40, Talents.All.Length);
            CollectionAssert.AreEquivalent(Talents.All.Select(t => t.Id), Talents.Slots.SelectMany(s => s.Options), "every talent sits in exactly one slot");
            foreach (var b in new[] { TalentBranch.Bows, TalentBranch.Blades, TalentBranch.Shields })
            {
                var branch = Talents.Slots.Where(s => s.Branch == b).OrderBy(s => s.Column).ToList();
                CollectionAssert.AreEqual(new[] { 1, 1, 3, 1, 1, 1, 3, 1, 1 }, branch.Select(s => s.Options.Length), $"{b}: columns 3 and 7 are rolled");
                CollectionAssert.AreEqual(new[] { false, true, false, true, true, true, false, false, true }, branch.Select(s => s.Minor), $"{b}: the small steps");
                for (int i = 0; i + 1 < branch.Count; i++) CollectionAssert.Contains(branch[i].Links, branch[i + 1].Id);
            }
            CollectionAssert.AreEqual(new[] { 1, 1, 1, 2, 2, 2, 3, 3, 3, 4 }, Talents.Slots.GroupBy(s => s.Column).OrderBy(g => g.Key).Select(g => g.Select(s => s.Cost).Distinct().Single()), "dearer the further out");
            foreach (int column in new[] { 3, 7 })
            {
                CollectionAssert.Contains(Talents.Slot($"bows_{column}").Links, $"blades_{column}");
                CollectionAssert.Contains(Talents.Slot($"blades_{column}").Links, $"shields_{column}");
            }
        }

        [Test]
        public void RandomSlotsAreRolledOncePerRunFromTheirOptions()
        {
            var seen = new HashSet<string>();
            for (uint seed = 1; seed <= 60; seed++)
            {
                var offered = Run.New(seed).talentsOffered;
                Assert.AreEqual(Talents.Slots.Length, offered.Count);
                for (int i = 0; i < offered.Count; i++) CollectionAssert.Contains(Talents.Slots[i].Options, offered[i]);
                CollectionAssert.AreEqual(offered, Run.New(seed).talentsOffered, "fixed by the seed");
                seen.UnionWith(offered);
            }
            Assert.AreEqual(Talents.All.Length, seen.Count, "every option comes up");
        }

        [Test]
        public void ARunNeverOffersOpposedTalents()
        {
            Assert.IsTrue(Talents.AreOpposed("steady_aim", "volley") && Talents.AreOpposed("volley", "steady_aim"));
            int steady = 0, volley = 0;
            for (uint seed = 1; seed <= 2000; seed++)
            {
                var offered = Talents.Roll(seed);
                foreach (var (a, b) in Talents.Opposed)
                    Assert.IsFalse(offered.Contains(a) && offered.Contains(b), $"seed {seed}: {a} and {b}");
                if (offered.Contains("steady_aim")) steady++;
                if (offered.Contains("volley")) volley++;
            }
            Assert.That(steady, Is.InRange(560, 780), "about a third");
            Assert.That(volley, Is.InRange(350, 540), "about two ninths");
        }

        [Test]
        public void OpposedTalentsAlwaysLeaveEverySlotAnOption()
        {
            foreach (var (a, b) in Talents.Opposed)
                foreach (var id in new[] { a, b })
                    Assert.Greater(Talents.SlotOf(id)?.Options.Length ?? 0, 1, $"{id} must be in a rolled slot");
            var rolls = new List<List<string>> { new List<string>() };
            foreach (var slot in Talents.Slots)
            {
                var next = new List<List<string>>();
                foreach (var roll in rolls)
                {
                    var open = slot.Options.Where(o => !roll.Any(p => Talents.AreOpposed(p, o))).ToList();
                    Assert.IsNotEmpty(open, $"{slot.Id} has nothing left after {string.Join(", ", roll)}");
                    next.AddRange(open.Select(o => roll.Append(o).ToList()));
                }
                rolls = next;
            }
        }

        [Test]
        public void TalentsAreLearnedAlongTheLinksForXp()
        {
            var run = Run.New(1);
            string At(string slot) => run.talentsOffered[System.Array.FindIndex(Talents.Slots, s => s.Id == slot)];
            Assert.AreEqual(Talents.Failure.Xp, Run.CanLearn(run, "more_hp"));
            Assert.AreSame(run, Run.LearnTalent(run, "more_hp"));
            run.xp = 20;
            Assert.AreEqual(Talents.Failure.Locked, Run.CanLearn(run, "quickdraw"));
            int max = Run.MaxHp(run, Items.Lookup), hp = run.hp;
            run = Run.LearnTalent(run, "more_hp");
            Assert.AreEqual((19, max + 15, hp + 15), (run.xp, Run.MaxHp(run, Items.Lookup), run.hp));
            Assert.AreEqual(Talents.Failure.Owned, Run.CanLearn(run, "more_hp"));
            run = Run.LearnTalent(run, "quickdraw");
            Assert.AreEqual(Talents.Failure.Locked, Run.CanLearn(run, At("bows_3")), "the small step comes first");
            run = Run.LearnTalent(Run.LearnTalent(run, "crit_chance"), At("bows_3"));
            Assert.AreEqual(Talents.Failure.None, Run.CanLearn(run, At("blades_3")), "across to the blades, without Bonus Blade Damage");
            Assert.AreEqual(Talents.Failure.Locked, Run.CanLearn(run, At("shields_3")), "but not two branches over");
            Assert.AreEqual(Talents.Failure.Locked, Run.CanLearn(run, "weapon_damage"));
            run = Run.LearnTalent(run, At("blades_3"));
            Assert.AreEqual(Talents.Failure.None, Run.CanLearn(run, "weapon_damage"), "links work backwards too");
            var other = Talents.Slot("bows_3").Options.First(o => o != At("bows_3"));
            Assert.AreEqual(Talents.Failure.Unknown, Run.CanLearn(run, other), "the options that weren't rolled can't be learned");
        }

        [Test]
        public void FightsGiveXpAndQuickStudySometimesGivesMore()
        {
            Assert.AreEqual((1, 2, 3), (Run.XpForWin(EnemyTier.Normal), Run.XpForWin(EnemyTier.Elite), Run.XpForWin(EnemyTier.Boss)));
            int bonus = 0;
            for (uint seed = 1; seed <= 200; seed++)
            {
                var setup = Run.DefaultSetup();
                setup.BaseMaxHp = 5000;
                setup.BonusXpPct = seed % 2 == 0 ? 30 : 0;
                var run = Run.New(seed, setup);
                var won = Run.ResolveFight(run, run.map[0].choices[0], Items.Lookup, Items.All, false).Run;
                Assert.AreEqual(won.lastXpBonus ? 2 : 1, won.xp);
                Assert.AreEqual((won.xp, won.xp), (won.lastXp, won.xpEarned));
                if (seed % 2 == 1) Assert.IsFalse(won.lastXpBonus, "only with Quick Study");
                else if (won.lastXpBonus) bonus++;
            }
            Assert.That(bonus, Is.InRange(15, 45), "about 30 of 100");
        }

        [Test]
        public void ItemTalentsChangeTheRightItems()
        {
            var bow = H.Fighter("A", 100, ("hunters_bow", 0, 0), ("legion_gladius", 1, 0));
            var plain = (bow: At(bow, 0), blade: At(bow, 1));
            With(bow, "quickdraw", "eagle_eye", "heavy_draw", "steady_aim", "blade_damage", "keen_edge");
            var b = At(bow, 0);
            var g = At(bow, 1);
            Assert.AreEqual((plain.bow.SpeedPct + 70, plain.bow.CritPct + 20, plain.bow.BonusDamage + 3), (b.SpeedPct, b.CritPct, b.BonusDamage));
            Assert.AreEqual((plain.blade.SpeedPct, plain.blade.CritPct + 20, plain.blade.BonusDamage + 2), (g.SpeedPct, g.CritPct, g.BonusDamage));
            var two = With(H.Fighter("A", 100, ("hunters_bow", 0, 0), ("hunters_bow", 1, 0)), "steady_aim");
            Assert.AreEqual(0, At(two, 0).SpeedPct, "Steady Aim is for a lone bow");

            var shields = With(H.Fighter("A", 100, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0), ("centurion_helm", 1, 2), ("pilgrims_buckler", 3, 0)), "bristling_guard", "shield_gain", "shield_wall");
            Assert.AreEqual(3, At(shields, 0).BonusDamage, "+1 for each Defensive item");
            Assert.AreEqual((2, 50), (At(shields, 1).BonusShield, At(shields, 1).ShieldPct), "touches the helm");
            Assert.AreEqual((2, 0), (At(shields, 3).BonusShield, At(shields, 3).ShieldPct), "stands alone");
        }

        [Test]
        public void ShieldBreakerDoublesPhysicalDamageToBlockAndTemperedShieldHalvesIt()
        {
            (int hp, int block) After(string[] mine, string[] theirs)
            {
                var a = With(H.Fighter("A", 100, ("legion_gladius", 0, 0)), mine);
                var b = With(H.Fighter("B", 100, ("centurion_helm", 0, 0)), theirs);
                var f = H.Fight(a, b, frames: true).Frames.Last(x => x.T <= 4000).Fighters[1];
                return (f.Hp, f.Shield);
            }
            Assert.AreEqual((100, 7), After(new string[0], new string[0]), "8 damage into 15 Block");
            Assert.AreEqual((100, 0), After(new[] { "shield_breaker" }, new string[0]), "the 8 damage eats all 15 Block");
            Assert.AreEqual((100, 11), After(new string[0], new[] { "tempered_shield" }));
            Assert.AreEqual((100, 7), After(new[] { "shield_breaker" }, new[] { "tempered_shield" }), "they cancel out");
            Assert.AreEqual((100, 7), After(new string[0], new[] { "warded_shield" }), "a gladius isn't elemental");
        }

        [Test]
        public void ThornsHurtAttackersOnlyWhileThereIsBlock()
        {
            var a = H.Fighter("A", 1000, ("legion_gladius", 0, 0));
            var r = H.Fight(a, With(H.Fighter("B", 1000, ("centurion_helm", 0, 0)), "thorns"));
            var hurt = H.Damage(r, 0).Where(e => e.Kind == DamageKind.Thorns).ToList();
            CollectionAssert.AreEqual(new[] { (4000, 3), (8000, 3) }, hurt.Select(e => (e.T, e.Amount)), "15 Block lasts two hits");
        }

        [Test]
        public void WeaponTalentsGiveBlockAndHasteShields()
        {
            var plain = H.Fight(H.Fighter("A", 1000, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0)), H.Dummy());
            var drilled = H.Fight(With(H.Fighter("A", 1000, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0)), "shield_drill", "parry"), H.Dummy());
            Assert.AreEqual(5000, H.FireTimes(plain, 0, "pilgrims_buckler")[0]);
            Assert.Less(H.FireTimes(drilled, 0, "pilgrims_buckler")[0], 5000, "hasted by the gladius at 4s");
            var first = drilled.Events.First(e => e.Type == SimEventType.Shield && e.Side == 0);
            Assert.AreEqual((4000, 2), (first.T, first.Amount), "Parry");
        }

        [Test]
        public void ShieldTriggersCanSlowTheEnemyAndCleanse()
        {
            var me = With(H.Fighter("A", 1000, ("pilgrims_buckler", 0, 0)), "concussive_guard", "cleansing_guard");
            var r = H.Fight(me, H.Fighter("B", 1000, ("legion_gladius", 0, 0), ("thorn_of_the_dark_wood", 1, 0)));
            var slows = r.Events.Where(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Slow && e.T == 5000).ToList();
            Assert.AreEqual(2, slows.Count(e => e.Side == 1 && e.Ms == 500), "both enemy items");
            Assert.IsFalse(r.Events.Any(e => e.Type == SimEventType.Damage && e.Side == 0 && e.Kind == DamageKind.Poison && e.T > 10000 && e.T < 10900), "the Poison from the thorn is gone at 10s");
        }

        [Test]
        public void SmallStepsHelpEveryWeapon()
        {
            var f = H.Fighter("A", 100, ("hunters_bow", 0, 0), ("legion_gladius", 1, 0), ("pilgrims_buckler", 2, 0));
            var plain = Enumerable.Range(0, 3).Select(i => At(f, i)).ToList();
            With(f, "crit_chance", "attack_speed_1", "attack_speed_2", "weapon_damage", "more_hp", "more_hp_2");
            for (int i = 0; i < 3; i++)
            {
                int on = i < 2 ? 1 : 0;
                Assert.AreEqual((plain[i].CritPct + 5 * on, plain[i].SpeedPct + 10 * on, plain[i].BonusDamage + on), (At(f, i).CritPct, At(f, i).SpeedPct, At(f, i).BonusDamage));
            }
            Assert.AreEqual(130, Battle.Preview(f, Items.Lookup).MaxHp);
        }

        [Test]
        public void ExtraTilesOpenOneCellEachAndLeaveRoomToGrow()
        {
            foreach (var (slots, widths) in new[] { (0, new[] { 4, 4, 4 }), (1, new[] { 4, 4, 5 }), (3, new[] { 5, 5, 5 }) })
            {
                var setup = Run.DefaultSetup();
                setup.ExtraCells = slots;
                var run = Run.New(1, setup);
                run.xp = 100;
                run.talents.AddRange(new[] { run.talentsOffered[3], "blade_damage", "weapon_damage", run.talentsOffered[12], run.talentsOffered[21] });
                for (int i = 0; i < 3; i++)
                {
                    int before = run.board.grid.OpenCells, xp = run.xp;
                    run = Run.LearnTalent(run, "grid_tile_" + (i + 1));
                    Assert.AreEqual((before + 1, widths[i], xp - 2), (run.board.grid.OpenCells, run.board.grid.width, run.xp), $"{slots} slots, tile {i + 1}");
                    Assert.IsTrue(GridMath.IsValid(run.board.grid, Items.Lookup));
                }
                var grown = Board.Grow(Board.Grow(run.board, false), false);
                Assert.AreEqual(run.board.grid.OpenCells + 6, grown.grid.OpenCells, "both columns still fit");
            }
            var full = new BoardState { grid = new ItemGrid(Board.MaxGridWidth, 3), bench = new ItemGrid(4, 3) };
            Assert.AreSame(full, Board.OpenTile(full));
        }

        [Test]
        public void CritDamageAddsToTheMultiplier()
        {
            int Crit(params string[] talents) => H.Damage(H.Fight(With(H.Fighter("A", 1000, ("hunters_bow", 0, 0)), talents), H.Dummy()), 1).First(e => e.Crit).Amount;
            Assert.AreEqual(10, Crit());
            Assert.AreEqual(11, Crit("crit_damage_1", "crit_damage_2"), "5 x 2.2");
            Assert.AreEqual(15, Crit("deadeye"));
            Assert.AreEqual(16, Crit("deadeye", "crit_damage_1", "crit_damage_2"), "5 x 3.2");
        }

        [Test]
        public void StunningCritsFreezeAnEnemyItem()
        {
            var foe = H.Fighter("B", 1000, ("legion_gladius", 0, 0));
            var r = H.Fight(With(H.Fighter("A", 1000, ("hunters_bow", 0, 0)), "stunning_crits"), foe);
            var crits = H.Damage(r, 1).Where(e => e.Crit).Select(e => e.T).ToList();
            Assert.IsNotEmpty(crits);
            CollectionAssert.AreEqual(crits, r.Events.Where(e => e.Type == SimEventType.ItemStatus && e.Status == ItemStatus.Freeze && e.Side == 1 && e.Ms == 1000).Select(e => e.T));
        }

        [Test]
        public void DoubleStrikeSometimesFiresAWeaponAgainAtOnce()
        {
            int shots = 0, doubles = 0;
            for (uint seed = 1; seed <= 40; seed++)
            {
                var me = With(H.Fighter("A", 100000, ("legion_gladius", 0, 0), ("pilgrims_buckler", 1, 0)), "double_strike");
                var r = Battle.Simulate(me, H.Fighter("B", 100000, ("centurion_helm", 0, 0)), new BattleOptions { Seed = seed, GetDef = Items.Lookup });
                var times = H.FireTimes(r, 0, "legion_gladius");
                for (int i = 0; i < times.Count; i++)
                {
                    bool second = i > 0 && times[i] - times[i - 1] == SimConstants.TickMs;
                    if (second) doubles++; else shots++;
                    Assert.IsFalse(second && i > 1 && times[i - 1] - times[i - 2] == SimConstants.TickMs, "never three in a row");
                }
                var shield = H.FireTimes(r, 0, "pilgrims_buckler");
                for (int i = 1; i < shield.Count; i++) Assert.Greater(shield[i] - shield[i - 1], SimConstants.TickMs, "weapons only");
            }
            Assert.That(doubles / (double)shots, Is.InRange(0.06, 0.14), $"{doubles} of {shots}");
        }

        [Test]
        public void LifestealHealsForHpDamageAndAddsUpSmallHits()
        {
            var me = With(H.Fighter("A", 1000, ("legion_gladius", 0, 0)), "lifesteal");
            me.Hp = 500;
            var heals = H.Fight(me, H.Dummy()).Events.Where(e => e.Type == SimEventType.Heal && e.Side == 0).ToList();
            CollectionAssert.AreEqual(new[] { (12000, 1), (20000, 1) }, heals.Take(2).Select(e => (e.T, e.Amount)), "8 damage every 4s is 0.4 HP a hit");
        }

        [Test]
        public void FreeHealingAndSecondWindWorkBetweenFights()
        {
            var setup = Run.DefaultSetup();
            setup.BaseMaxHp = 5000;
            RunState Won(params string[] talents)
            {
                var run = Run.New(3, setup);
                run.talents.AddRange(talents);
                run.hp = 2000;
                return Run.ResolveFight(run, run.map[0].choices[0], Items.Lookup, Items.All, false).Run;
            }
            Assert.AreEqual(500, Won("second_wind").hp - Won().hp, "10% of 5000 more");
            var shop = Run.New(3);
            Assert.Greater(Run.HealServiceCost(shop), 0);
            shop.talents.Add("free_healing");
            Assert.AreEqual(0, Run.HealServiceCost(shop));
        }

        [Test]
        public void StatusSaysWhatATalentIsMissing()
        {
            var grid = new ItemGrid(3, 3, new[] { new PlacedItem("legion_gladius", 0, 0) });
            Assert.IsTrue(Talents.Status("blade_damage", grid, Items.Lookup).active);
            Assert.AreEqual((false, "Needs a Ranged weapon."), Talents.Status("quickdraw", grid, Items.Lookup));
            foreach (var t in Talents.All) Assert.DoesNotThrow(() => Talents.Status(t.Id, grid, Items.Lookup));
        }
    }

    public class LoadoutAndUnlockTests
    {
        [SetUp] public void Reset() { Enemies.ResetToDefaults(); Items.ResetToDefaults(); }

        private static MetaState Rich(params string[] buy)
        {
            var m = Meta.New();
            m.renown = 1000;
            foreach (var id in buy) m = Meta.BuyUnlock(m, id);
            return m;
        }

        private static ItemRef InPack(BoardState l, string id) => new ItemRef(ContainerId.Bench, l.bench.items.FindIndex(p => p.defId == id));

        [Test]
        public void TheStartingGridAlwaysHoldsOneWeaponAndOneOtherItem()
        {
            var l = Meta.Layout(Rich("start_legion_gladius", "start_whetstone"));
            Assert.IsTrue(Meta.IsValidStart(l.grid));
            Assert.IsNull(Meta.TryMove(l, new ItemRef(ContainerId.Grid, 0), ContainerId.Bench, 5, 0, Items.Lookup), "can't leave without a weapon");
            // A new weapon takes the old one's place; the old one goes to the backpack.
            var swapped = Meta.TryMove(l, InPack(l, "legion_gladius"), ContainerId.Grid, 2, 0, Items.Lookup);
            CollectionAssert.AreEquivalent(new[] { "legion_gladius", "pilgrims_buckler" }, swapped.State.grid.items.Select(p => p.defId));
            Assert.IsTrue(swapped.State.bench.items.Any(p => p.defId == "pilgrims_staff"));
            Assert.IsNull(Meta.TryMove(l, InPack(l, "whetstone"), ContainerId.Grid, 0, 0, Items.Lookup), "a trinket can't replace the weapon");
            var moved = Meta.TryMove(l, new ItemRef(ContainerId.Grid, 0), ContainerId.Grid, 2, 0, Items.Lookup);
            Assert.AreEqual(2, moved.State.grid.items.Single(p => p.defId == "pilgrims_staff").x, "moving within the grid is free");
            Assert.IsNotNull(Meta.TryMove(l, InPack(l, "rags"), ContainerId.Bench, 5, 5, Items.Lookup), "so is tidying the backpack");
        }

        [Test]
        public void EveryStartingPairFitsAndStartsARun()
        {
            var all = Rich(MetaData.Unlocks.SelectMany(u => Enumerable.Repeat(u.Id, u.Max)).ToArray());
            CollectionAssert.IsSubsetOf(new[] { "legion_gladius", "roman_scutum" }, Meta.Owned(all));
            var l = Meta.Layout(all);
            Assert.AreEqual(Meta.Owned(all).Count, l.grid.items.Count + l.bench.items.Count, "everything fits in the backpack");
            Assert.IsEmpty(GridMath.ValidateGrid(l.bench, Items.Lookup));
            foreach (var u in MetaData.Unlocks.Where(u => u.Kind == UnlockKind.StartWeapon || u.Kind == UnlockKind.StartItem))
                Assert.AreEqual(u.Kind == UnlockKind.StartWeapon, Items.Get(u.ItemId).DealsDamage, u.Id);
        }

        [Test]
        public void UnlocksAllCostTheSameAndCanBeBoughtInAnyOrder()
        {
            var m = Meta.New();
            m.renown = MetaData.UnlockCost - 1;
            Assert.AreSame(m, Meta.BuyUnlock(m, "quick_study"), "not enough");
            Assert.IsFalse(Meta.AnyUnlockAffordable(m));
            m.renown = MetaData.UnlockCost * 5;
            foreach (var id in new[] { "power_furys_lash", "grid_cell", "grid_cell", "grid_cell", "grid_cell" }) m = Meta.BuyUnlock(m, id);
            Assert.AreEqual((MetaData.UnlockCost, 3), (m.renown, Meta.UnlockCount(m, "grid_cell")), "the 4th grid slot isn't sold");
            foreach (var u in MetaData.Unlocks) if (u.ItemId != null) Assert.IsTrue(Items.Exists(u.ItemId), u.Id);
            CollectionAssert.AllItemsAreUnique(MetaData.Unlocks.Select(u => u.Id));
        }

        [Test]
        public void BenchUnlocksAddARowAndAColumn()
        {
            (int, int) Bench(params string[] buy) { var b = Run.New(1, Meta.RunSetup(Rich(buy), Items.All)).board.bench; return (b.width, b.height); }
            Assert.AreEqual((4, 3), Bench());
            Assert.AreEqual((4, 4), Bench("bench_row"));
            Assert.AreEqual((5, 3), Bench("bench_column"));
            Assert.AreEqual((5, 4), Bench("bench_row", "bench_column", "bench_row", "bench_column"), "one of each");
            var run = Run.New(1, Meta.RunSetup(Rich("bench_row", "bench_column"), Items.All));
            Assert.IsTrue(GridMath.CanPlace(run.board.bench, new PlacedItem("rags", 4, 3), Items.Lookup));
            run.board.bench.items.Add(new PlacedItem("rags", 4, 3));
            var back = UnityEngine.JsonUtility.FromJson<RunState>(UnityEngine.JsonUtility.ToJson(Run.SetBoard(run, Board.Grow(run.board, false), Items.Lookup)));
            Assert.AreEqual((5, 4, 1), (back.board.bench.width, back.board.bench.height, back.board.bench.items.Count), "kept when the grid grows and in the save");
        }

        [Test]
        public void RerollsSwapTheRewardsAndRefillOnlyAtRestSites()
        {
            Assert.AreEqual(0, Run.New(1, Meta.RunSetup(Rich(), Items.All)).maxRerolls);
            var setup = Meta.RunSetup(Rich("loot_reroll", "loot_reroll", "loot_reroll", "loot_reroll"), Items.All);
            Assert.AreEqual(3, setup.LootRerolls, "sold three times");
            setup.BaseMaxHp = 100000;
            for (uint seed = 1; seed <= 10; seed++)
            {
                var run = Run.New(seed, setup);
                Assert.AreSame(run, Run.RerollLoot(run, Items.Lookup, Items.All), "no rewards on the map");
                while (true)
                {
                    var cur = Run.CurrentStep(run);
                    var rest = cur.choices.FirstOrDefault(n => n.type == NodeType.Rest);
                    if (rest != null) { run = Run.Rest(run, Items.Lookup, rest); Assert.AreEqual(3, run.rerolls, "refilled"); break; }
                    var node = cur.choices[0];
                    if (node.type == NodeType.Shop) { int had = run.rerolls; run = Run.LeaveShop(Run.EnterShop(run, node, Items.All, Items.Lookup)); Assert.AreEqual(had, run.rerolls, "not at a merchant"); continue; }
                    run = Run.ResolveFight(run, node, Items.Lookup, Items.All, false).Run;
                    if (run.rerolls > 0)
                    {
                        var next = Run.RerollLoot(run, Items.Lookup, Items.All);
                        Assert.AreEqual((run.rerolls - 1, run.gold, run.hp, run.step, RunPhase.Loot), (next.rerolls, next.gold, next.hp, next.step, next.phase));
                        Assert.AreEqual(run.loot.Count, next.loot.Count, $"seed {seed} step {run.step}");
                        CollectionAssert.IsEmpty(next.loot.Select(o => o.defId).Intersect(run.loot.Select(o => o.defId)), "all new");
                        CollectionAssert.AreEqual(next.loot.Select(o => o.defId), Run.RerollLoot(run, Items.Lookup, Items.All).loot.Select(o => o.defId), "same after a reload");
                        run = next;
                    }
                    else Assert.AreSame(run, Run.RerollLoot(run, Items.Lookup, Items.All), "none left");
                    run = Run.PassLoot(run);
                }
            }
            // An event reward stays on offer.
            var wrath = Run.New(3, setup);
            int at = wrath.map.FindIndex(s => s.choices.Any(c => c.enemyId == "phlegyas"));
            wrath.step = at;
            var won = Run.ResolveFight(wrath, wrath.map[at].choices.First(c => c.enemyId == "phlegyas"), Items.Lookup, Items.All, false).Run;
            Assert.IsTrue(Run.RerollLoot(won, Items.Lookup, Items.All).loot.Any(o => o.defId == "messengers_wand"));
        }

        [Test]
        public void GridSlotsOpenTheFourthColumnFromTheTopAndSurviveGrowth()
        {
            Assert.AreEqual(9, Meta.Layout(Rich()).grid.OpenCells);
            Assert.AreEqual(10, Meta.Layout(Rich("grid_cell")).grid.OpenCells);
            var full = Meta.Layout(Rich("grid_cell", "grid_cell", "grid_cell")).grid;
            Assert.AreEqual((4, 12), (full.width, full.OpenCells));

            var run = Run.New(1, Meta.RunSetup(Rich("grid_cell", "grid_cell"), Items.All));
            var g = run.board.grid;
            Assert.AreEqual(11, g.OpenCells);
            Assert.IsTrue(GridMath.CanPlace(g, new PlacedItem("harpy_talons", 3, 0), Items.Lookup));
            Assert.IsFalse(GridMath.CanPlace(g, new PlacedItem("harpy_talons", 3, 1), Items.Lookup), "the bottom cell is closed");
            var grown = Board.Grow(run.board, false).grid;
            Assert.AreEqual((5, 14), (grown.width, grown.OpenCells));
            Assert.IsTrue(grown.IsClosed(3, 2));
            var back = UnityEngine.JsonUtility.FromJson<RunState>(UnityEngine.JsonUtility.ToJson(run));
            Assert.AreEqual(11, back.board.grid.OpenCells, "saved with the run");
        }

        [Test]
        public void PowerItemsOnlyTurnUpOnceUnlocked()
        {
            var powers = MetaData.Unlocks.Where(u => u.Kind == UnlockKind.PowerItem).Select(u => u.ItemId).ToList();
            int Count(List<string> unlocked) => Enumerable.Range(1, 400).Sum(s =>
                Loot.Roll((uint)s, 1, 2, EnemyTier.Normal, "Nobody", new string[0], Items.All, null, unlocked).Count(o => powers.Contains(o.defId)));
            Assert.AreEqual(0, Count(new List<string>()));
            Assert.That(Count(new List<string> { "furys_lash" }), Is.InRange(12, 65), "about 3% of 1200 offers");
            Assert.That(Count(powers), Is.InRange(130, 230), "capped at 15%");
            CollectionAssert.AreEqual(new[] { "furys_lash" }, Run.New(1, Meta.RunSetup(Rich("power_furys_lash"), Items.All)).powerItems);
        }

        [Test]
        public void BeatingLuciferOpensActTwo()
        {
            var m = Meta.New();
            Assert.IsTrue(Meta.IsAdventureOpen(m, Adventures.Inferno));
            Assert.IsFalse(Meta.IsAdventureOpen(m, Adventures.InfernoAct2));
            var run = Run.New(1);
            run.phase = RunPhase.Won;
            run.stats.fightsWon = 12;
            run.stats.elitesWon = 2;
            Assert.AreEqual(19, Meta.RenownFor(run), "12 fights + 2 elites + 5 for the win");
            var after = Meta.SettleRun(m, run).meta;
            Assert.IsTrue(Meta.IsAdventureOpen(after, Adventures.InfernoAct2));
            run.adventure = Adventures.InfernoAct2;
            Assert.AreEqual(38, Meta.RenownFor(run), "Act 2 pays double");
            var veteran = Meta.Migrate(new MetaState { version = 5, stats = new MetaStats { runs = 9, wins = 1 } });
            Assert.IsTrue(Meta.IsAdventureOpen(veteran, Adventures.InfernoAct2), "an older profile with a win has it open too");
        }

        [Test]
        public void ActTwoIsTheSameDescentAboutTwiceAsHard()
        {
            var one = Run.New(5);
            var two = Run.New(5, Meta.RunSetup(Meta.New(), Items.All, Adventures.InfernoAct2));
            CollectionAssert.AreEqual(one.map.SelectMany(s => s.choices).Select(c => c.enemyId), two.map.SelectMany(s => s.choices).Select(c => c.enemyId));
            double total = 0;
            int steps = Run.StepsPerAct;
            for (int i = 0; i < steps; i++)
            {
                one.step = two.step = i;
                double hp = Run.EnemyHp(two, EnemyTier.Normal) / (double)Run.EnemyHp(one, EnemyTier.Normal);
                double dmg = (100 + Run.EnemyDamagePctFor(two)) / (100.0 + Run.EnemyDamagePctFor(one));
                total += hp * dmg;
            }
            Assert.That(total / steps, Is.InRange(1.9, 2.1));
            two.step = 5;
            Assert.Greater(Run.EnemyHp(two, Enemies.Get("wolf_pack")), 75, "fixed HP grows as well");
        }
    }

    public class PrizeTests
    {
        [SetUp] public void Reset() { Enemies.ResetToDefaults(); Items.ResetToDefaults(); }

        [Test]
        public void SmallWeaponsAndTheCudgelAreRareEnemyGearNeverInThePool()
        {
            var prizes = Items.All.Where(d => d.IsPrize).ToList();
            Assert.AreEqual(13, prizes.Count);
            Assert.IsTrue(Items.All.Where(d => (d.W == 1 && d.H == 2 && d.DealsDamage) || d.W * d.H >= 6).All(d => d.IsPrize));
            var pool = DropTables.Defaults.SelectMany(b => b.Items).ToList();
            foreach (var d in prizes)
            {
                Assert.IsTrue(d.IsExclusive, d.Id);
                Assert.AreNotEqual(Rarity.Common, d.Rarity, d.Id);
                CollectionAssert.DoesNotContain(pool, d.Id);
                Assert.Greater(d.Effects.Length, 1, $"{d.Id} is worth building around");
            }
        }

        [Test]
        public void PrizesDropLessOftenThanOtherGear()
        {
            int Drops(string gear) => Enumerable.Range(1, 2000).Count(s =>
                Loot.Roll((uint)s, 1, 7, EnemyTier.Normal, "X", new[] { gear }, Items.All).Any(o => o.defId == gear && o.IsDrop));
            int prize = Drops("harpy_talons"), plain = Drops("she_wolf_hide");
            Assert.Greater(prize, 100);
            Assert.Less(prize, plain * 0.65);
        }

        [Test]
        public void SerpentAndCudgelRewardTheirTags()
        {
            var r = H.Fight(H.Fighter("A", 1000, ("serpent_of_the_thieves", 0, 0), ("thorn_of_the_dark_wood", 1, 0)), H.Dummy(5000));
            int thorn = H.FireTimes(r, 0, "thorn_of_the_dark_wood")[0];
            Assert.AreEqual(2, r.Events.Count(e => e.Type == SimEventType.DotApplied && e.Side == 1 && e.T == thorn), "the thorn's Poison and the serpent's");
            var c = H.Fight(H.Fighter("A", 1000, ("giants_cudgel", 0, 0), ("pilgrims_staff", 2, 0)), H.Dummy(5000));
            Assert.Less(H.FireTimes(c, 0, "giants_cudgel")[0], 9000, "the staff (Blunt) charges the cudgel");
        }
    }
}
