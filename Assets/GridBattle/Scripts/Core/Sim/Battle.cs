using System;
using System.Collections.Generic;
using System.Linq;
using static GridBattle.SimConstants;

namespace GridBattle
{
    public sealed class ItemState
    {
        public int Uid;
        /// <summary>Index into the input grid's items list.</summary>
        public int Index;
        public int Side;
        public ItemDef Def;
        public CellRect Rect;
        public int Cooldown; // 0 = never fires on its own
        public int Progress;
        public int HasteMs, SlowMs, FreezeMs;
        public int SpeedPct;   // bonus % charge speed from passives
        public int BonusDamage;
        public int CritPct;
        public readonly List<Effect> ExtraOnFire = new List<Effect>();
        /// <summary>-1 = unlimited.</summary>
        public int UsesLeft;
        public bool LowHpArmed = true;
        public List<ItemState> Adjacent = new List<ItemState>();
    }

    public sealed class FighterState
    {
        public int Side;
        public string Name;
        public int Hp, MaxHp, Shield, Burn, Poison;
        public List<ItemState> Items; // sorted left→right, top→bottom
        public int StartShield;
    }

    public sealed class BattleOptions
    {
        public uint Seed;
        public DefLookup GetDef;
        /// <summary>Record a snapshot every tick (for renderers / debugging).</summary>
        public bool RecordFrames;
    }

    /// <summary>Deterministic tick-based battle between two item grids.</summary>
    public sealed class Battle
    {
        public readonly FighterState[] Fighters;
        public readonly List<SimEvent> Events = new List<SimEvent>();
        public readonly List<Frame> Frames = new List<Frame>();
        public int T;
        /// <summary>Null while running; then 0, 1 or Sides.Draw.</summary>
        public int? Winner;

        private readonly Rng _rng;
        private readonly bool _recordFrames;
        private int _nextUid = 1;
        private bool _started;

        public Battle(FighterInput a, FighterInput b, BattleOptions opts)
        {
            _rng = new Rng(opts.Seed);
            _recordFrames = opts.RecordFrames;
            Fighters = new[] { BuildFighter(a, 0, opts.GetDef), BuildFighter(b, 1, opts.GetDef) };
            foreach (var f in Fighters) ApplyPassives(f);
            ApplyBuffs(Fighters[0], a.Buffs);
            ApplyBuffs(Fighters[1], b.Buffs);
            foreach (var f in Fighters) f.Hp = Math.Min(f.Hp, f.MaxHp);
        }

        public bool Over => Winner.HasValue;

        // ---------------- setup ----------------

        private FighterState BuildFighter(FighterInput input, int side, DefLookup getDef)
        {
            var items = new List<ItemState>();
            for (int index = 0; index < input.Grid.items.Count; index++)
            {
                var p = input.Grid.items[index];
                var def = ItemLevels.ForItem(p, getDef);
                items.Add(new ItemState
                {
                    Uid = _nextUid++,
                    Index = index,
                    Side = side,
                    Def = def,
                    Rect = GridMath.RectOf(p, getDef),
                    Cooldown = def.Cooldown,
                    UsesLeft = def.UsesPerBattle > 0 ? def.UsesPerBattle : -1,
                });
            }
            items = items.OrderBy(i => i.Rect.X).ThenBy(i => i.Rect.Y).ToList();
            foreach (var i in items) i.Adjacent = items.Where(o => o != i && GridMath.Adjacent(i.Rect, o.Rect)).ToList();
            return new FighterState { Side = side, Name = input.Name, Hp = input.Hp, MaxHp = input.BaseMaxHp, Items = items };
        }

        private static void ApplyBuffs(FighterState f, FighterBuffs buffs)
        {
            if (buffs == null) return;
            foreach (var i in f.Items)
            {
                if (buffs.weaponDamage != 0 && i.Def.HasTag(Tag.Weapon)) i.BonusDamage += buffs.weaponDamage;
                if (buffs.chargeSpeedPct != 0) i.SpeedPct += buffs.chargeSpeedPct;
            }
            f.StartShield = buffs.startShield;
        }

        private static Target DefaultTarget(GameAction a)
        {
            switch (a.Type)
            {
                case ActionType.Damage:
                case ActionType.Burn:
                case ActionType.Poison:
                    return Target.Enemy;
                case ActionType.Shield:
                case ActionType.Heal:
                case ActionType.MaxHp:
                case ActionType.Cleanse:
                    return Target.Self;
                default:
                    return Target.ThisItem;
            }
        }

        private static bool ConditionMet(Effect e, ItemState src) =>
            !e.AdjacentTag.HasValue || src.Adjacent.Any(o => o.Def.HasTag(e.AdjacentTag.Value));

        private List<ItemState> ItemTargets(Effect e, ItemState src)
        {
            var owner = Fighters[src.Side];
            var enemy = Fighters[1 - src.Side];
            var target = e.Target == Target.Default ? DefaultTarget(e.Action) : e.Target;
            List<ItemState> ByTag(IEnumerable<ItemState> list) =>
                e.TargetTag.HasValue ? list.Where(i => i.Def.HasTag(e.TargetTag.Value)).ToList() : list.ToList();
            switch (target)
            {
                case Target.ThisItem: return new List<ItemState> { src };
                case Target.Adjacent: return ByTag(src.Adjacent);
                case Target.AllOwn: return ByTag(owner.Items);
                case Target.EnemyRandomItem:
                {
                    var pick = _rng.Pick(ByTag(enemy.Items.Where(i => i.Cooldown > 0)));
                    return pick != null ? new List<ItemState> { pick } : new List<ItemState>();
                }
                default: return new List<ItemState>();
            }
        }

        private void ApplyPassives(FighterState f)
        {
            foreach (var src in f.Items)
            {
                foreach (var e in src.Def.Effects)
                {
                    if (e.Trigger != Trigger.Passive || !ConditionMet(e, src)) continue;
                    var a = e.Action;
                    if (a.Type == ActionType.MaxHp)
                    {
                        f.MaxHp += a.Amount;
                        continue;
                    }
                    foreach (var t in ItemTargets(e, src))
                    {
                        switch (a.Type)
                        {
                            case ActionType.BonusDamage: t.BonusDamage += a.Amount; break;
                            case ActionType.ChargeSpeed: t.SpeedPct += a.Pct; break;
                            case ActionType.Crit: t.CritPct += a.Pct; break;
                            case ActionType.GrantOnFire:
                                t.ExtraOnFire.Add(new Effect { Trigger = Trigger.OnFire, Action = a.Granted, Target = a.GrantedTarget });
                                break;
                        }
                    }
                }
            }
        }

        // ---------------- main loop ----------------

        public void Start()
        {
            if (_started) return;
            _started = true;
            foreach (var f in Fighters)
            {
                if (f.StartShield > 0)
                {
                    f.Shield += f.StartShield;
                    Events.Add(new SimEvent { T = 0, Type = SimEventType.Shield, Side = f.Side, Amount = f.StartShield });
                }
            }
            foreach (var f in Fighters)
                foreach (var item in f.Items)
                    foreach (var e in item.Def.Effects)
                        if (e.Trigger == Trigger.OnBattleStart) Resolve(e, item);
            CheckEnd();
            RecordFrame();
        }

        public void Step()
        {
            if (!_started) Start();
            if (Over) return;
            T += TickMs;

            // DoT resolves before firing so freshly applied stacks first tick on the *next* interval.
            DotPhase();
            if (CheckEnd()) { RecordFrame(); return; }

            ChargePhase();
            FirePhase();
            if (CheckEnd()) { RecordFrame(); return; }

            SuddenDeathPhase();
            if (CheckEnd()) { RecordFrame(); return; }

            if (T >= MaxBattleMs) Finish(Sides.Draw);
            RecordFrame();
        }

        public BattleResult Run()
        {
            Start();
            while (!Over) Step();
            return Result();
        }

        private void ChargePhase()
        {
            foreach (var f in Fighters)
            {
                foreach (var i in f.Items)
                {
                    if (i.Cooldown <= 0) continue;
                    if (i.FreezeMs <= 0)
                    {
                        double mult = (BaseSpeed + i.SpeedPct) / (double)BaseSpeed;
                        bool hasted = i.HasteMs > 0;
                        bool slowed = i.SlowMs > 0;
                        if (hasted && !slowed) mult *= 2;
                        else if (slowed && !hasted) mult *= 0.5;
                        i.Progress = Math.Min(i.Cooldown, i.Progress + JsMath.Round(TickMs * mult));
                    }
                    i.HasteMs = Math.Max(0, i.HasteMs - TickMs);
                    i.SlowMs = Math.Max(0, i.SlowMs - TickMs);
                    i.FreezeMs = Math.Max(0, i.FreezeMs - TickMs);
                }
            }
        }

        /// <summary>
        /// All full items fire this tick. Side priority alternates each tick so neither side always acts
        /// first; deaths are only checked after the whole phase, so mutual kills are draws.
        /// </summary>
        private void FirePhase()
        {
            int first = (T / TickMs) % 2 == 1 ? 0 : 1;
            var order = new[] { Fighters[first], Fighters[1 - first] };
            var queues = order.Select(f => f.Items.Where(i => i.Cooldown > 0).ToList()).ToArray();
            int maxLen = Math.Max(queues[0].Count, queues[1].Count);
            // Interleave: side A's 1st item, side B's 1st item, side A's 2nd, ...
            for (int k = 0; k < maxLen; k++)
                foreach (var q in queues)
                {
                    if (k >= q.Count) continue;
                    var item = q[k];
                    if (item.Progress >= item.Cooldown) Fire(item);
                }
        }

        private void DotPhase()
        {
            bool burnTick = T % BurnIntervalMs == 0;
            bool poisonTick = T % PoisonIntervalMs == 0;
            foreach (var f in Fighters)
            {
                if (burnTick && f.Burn > 0)
                {
                    DealDamage(f, f.Burn, DamageKind.Burn, false, false);
                    f.Burn -= 1;
                }
                if (poisonTick && f.Poison > 0) DealDamage(f, f.Poison, DamageKind.Poison, true, false);
            }
        }

        private void SuddenDeathPhase()
        {
            if (T < SuddenDeathMs) return;
            int since = T - SuddenDeathMs;
            if (since % SuddenDeathIntervalMs != 0) return;
            if (since == 0) Events.Add(new SimEvent { T = T, Type = SimEventType.SuddenDeath });
            int n = since / SuddenDeathIntervalMs + 1;
            foreach (var f in Fighters) DealDamage(f, n * SuddenDeathStep, DamageKind.SuddenDeath, true, false);
        }

        // ---------------- effects ----------------

        private void Fire(ItemState item)
        {
            item.Progress = 0;
            Events.Add(new SimEvent { T = T, Type = SimEventType.Fire, Side = item.Side, Uid = item.Uid });
            foreach (var e in item.Def.Effects) if (e.Trigger == Trigger.OnFire) Resolve(e, item);
            foreach (var e in item.ExtraOnFire) Resolve(e, item);
            foreach (var adj in item.Adjacent)
                foreach (var e in adj.Def.Effects)
                    if (e.Trigger == Trigger.OnAdjacentFire) Resolve(e, adj);
        }

        private void Resolve(Effect e, ItemState src)
        {
            if (!ConditionMet(e, src)) return;
            var owner = Fighters[src.Side];
            var enemy = Fighters[1 - src.Side];
            var a = e.Action;

            if (a.IsItemAction)
            {
                foreach (var t in ItemTargets(e, src)) ApplyItemAction(a, t, src);
                return;
            }

            var target = e.Target == Target.Default ? DefaultTarget(a) : e.Target;
            var who = target == Target.Enemy ? enemy : target == Target.Self ? owner : null;
            if (who == null) return;

            switch (a.Type)
            {
                case ActionType.Damage:
                {
                    int amount = a.Amount + src.BonusDamage;
                    bool crit = src.CritPct > 0 && _rng.Chance(src.CritPct);
                    if (crit) amount *= 2;
                    DealDamage(who, amount, DamageKind.Hit, false, crit, src.Uid);
                    break;
                }
                case ActionType.Shield:
                    who.Shield += a.Amount;
                    Events.Add(new SimEvent { T = T, Type = SimEventType.Shield, Side = who.Side, Amount = a.Amount, SourceUid = src.Uid });
                    break;
                case ActionType.Heal:
                    Heal(who, a.Amount, src.Uid);
                    break;
                case ActionType.Cleanse:
                    if (who.Burn > 0 || who.Poison > 0)
                    {
                        Events.Add(new SimEvent { T = T, Type = SimEventType.Cleanse, Side = who.Side, Burn = who.Burn, Poison = who.Poison, SourceUid = src.Uid });
                        who.Burn = 0;
                        who.Poison = 0;
                    }
                    break;
                case ActionType.Burn:
                case ActionType.Poison:
                {
                    bool poison = a.Type == ActionType.Poison;
                    if (poison) who.Poison += a.Amount; else who.Burn += a.Amount;
                    Events.Add(new SimEvent { T = T, Type = SimEventType.DotApplied, Side = who.Side, DotIsPoison = poison, Amount = a.Amount, SourceUid = src.Uid });
                    break;
                }
            }
        }

        private void ApplyItemAction(GameAction a, ItemState t, ItemState src)
        {
            if (t.Cooldown <= 0) return;
            ItemStatus status;
            switch (a.Type)
            {
                case ActionType.Haste: t.HasteMs += a.Ms; status = ItemStatus.Haste; break;
                case ActionType.Slow: t.SlowMs += a.Ms; status = ItemStatus.Slow; break;
                case ActionType.Freeze:
                    // Freeze doesn't stack duration, to avoid permanent lockdown.
                    t.FreezeMs = Math.Max(t.FreezeMs, a.Ms);
                    status = ItemStatus.Freeze;
                    break;
                case ActionType.Charge:
                    t.Progress = Math.Min(t.Cooldown, t.Progress + a.Ms);
                    Events.Add(new SimEvent { T = T, Type = SimEventType.Charge, Side = t.Side, Uid = t.Uid, Ms = a.Ms, SourceUid = src.Uid });
                    return;
                default:
                    return;
            }
            Events.Add(new SimEvent { T = T, Type = SimEventType.ItemStatus, Side = t.Side, Uid = t.Uid, Status = status, Ms = a.Ms, SourceUid = src.Uid });
        }

        private void DealDamage(FighterState f, int amount, DamageKind kind, bool ignoreShield, bool crit, int sourceUid = 0)
        {
            int blocked = ignoreShield ? 0 : Math.Min(f.Shield, amount);
            f.Shield -= blocked;
            f.Hp -= amount - blocked;
            Events.Add(new SimEvent { T = T, Type = SimEventType.Damage, Side = f.Side, Kind = kind, Amount = amount, Blocked = blocked, Crit = crit, SourceUid = sourceUid });
            CheckLowHp(f);
        }

        private void Heal(FighterState f, int amount, int sourceUid)
        {
            int actual = Math.Max(0, Math.Min(amount, f.MaxHp - f.Hp));
            f.Hp += actual;
            Events.Add(new SimEvent { T = T, Type = SimEventType.Heal, Side = f.Side, Amount = actual, SourceUid = sourceUid });
            foreach (var i in f.Items)
            {
                var low = i.Def.Effects.FirstOrDefault(e => e.Trigger == Trigger.OnLowHP);
                if (low != null && f.Hp >= low.Threshold * f.MaxHp) i.LowHpArmed = true;
            }
        }

        private void CheckLowHp(FighterState f)
        {
            if (f.Hp <= 0) return;
            foreach (var i in f.Items)
            {
                var effects = i.Def.Effects.Where(e => e.Trigger == Trigger.OnLowHP).ToList();
                if (effects.Count == 0 || !i.LowHpArmed || i.UsesLeft == 0) continue;
                double th = effects[0].Threshold > 0 ? effects[0].Threshold : 0.5;
                if (f.Hp >= th * f.MaxHp) continue;
                i.LowHpArmed = false;
                if (i.UsesLeft > 0) i.UsesLeft -= 1;
                Events.Add(new SimEvent { T = T, Type = SimEventType.Fire, Side = f.Side, Uid = i.Uid });
                foreach (var e in effects) Resolve(e, i);
            }
        }

        // ---------------- end / output ----------------

        private bool CheckEnd()
        {
            if (Over) return true;
            bool dead0 = Fighters[0].Hp <= 0;
            bool dead1 = Fighters[1].Hp <= 0;
            if (dead0 && dead1) Finish(Sides.Draw);
            else if (dead0) Finish(1);
            else if (dead1) Finish(0);
            return Over;
        }

        private void Finish(int winner)
        {
            Winner = winner;
            Events.Add(new SimEvent { T = T, Type = SimEventType.End, Winner = winner });
        }

        private static FighterSnapshot Snapshot(FighterState f) => new FighterSnapshot
        {
            Hp = f.Hp,
            MaxHp = f.MaxHp,
            Shield = f.Shield,
            Burn = f.Burn,
            Poison = f.Poison,
            Items = f.Items.Select(i => new ItemSnapshot
            {
                Uid = i.Uid,
                Progress = i.Progress,
                Cooldown = i.Cooldown,
                HasteMs = i.HasteMs,
                SlowMs = i.SlowMs,
                FreezeMs = i.FreezeMs,
                UsesLeft = i.UsesLeft,
            }).ToArray(),
        };

        private void RecordFrame()
        {
            if (!_recordFrames) return;
            Frames.Add(new Frame { T = T, Fighters = new[] { Snapshot(Fighters[0]), Snapshot(Fighters[1]) } });
        }

        public BattleResult Result()
        {
            var index = new Dictionary<int, ItemInfo>();
            foreach (var f in Fighters)
                foreach (var i in f.Items)
                    index[i.Uid] = new ItemInfo { Side = f.Side, DefId = i.Def.Id, X = i.Rect.X, Y = i.Rect.Y, Index = i.Index, Def = i.Def };
            return new BattleResult
            {
                Winner = Winner ?? Sides.Draw,
                DurationMs = T,
                Events = Events,
                Frames = _recordFrames ? Frames : null,
                Final = new[] { Snapshot(Fighters[0]), Snapshot(Fighters[1]) },
                ItemIndex = index,
            };
        }

        // ---------------- static helpers ----------------

        public static BattleResult Simulate(FighterInput a, FighterInput b, BattleOptions opts) => new Battle(a, b, opts).Run();

        /// <summary>Static, out-of-combat view of a loadout: passives applied, nothing simulated.</summary>
        public static LoadoutPreview Preview(FighterInput f, DefLookup getDef)
        {
            var empty = new FighterInput { Name = "", Hp = 1, BaseMaxHp = 1, Grid = new ItemGrid(1, 1) };
            var me = new Battle(f, empty, new BattleOptions { Seed = 0, GetDef = getDef }).Fighters[0];
            var items = me.Items
                .Select(i => new ItemPreview
                {
                    Index = i.Index,
                    EffectiveCooldown = i.Cooldown > 0 ? JsMath.Round(i.Cooldown * (double)BaseSpeed / (BaseSpeed + i.SpeedPct)) : 0,
                    BonusDamage = i.BonusDamage,
                    SpeedPct = i.SpeedPct,
                    CritPct = i.CritPct,
                    ExtraOnFire = i.ExtraOnFire.ToList(),
                    Adjacent = i.Adjacent.Select(a => a.Index).ToList(),
                })
                .OrderBy(p => p.Index)
                .ToList();
            return new LoadoutPreview { MaxHp = me.MaxHp, Items = items };
        }
    }

    public sealed class ItemPreview
    {
        /// <summary>Index into the input grid's items list.</summary>
        public int Index;
        /// <summary>Effective time between fires in ms after passive speed bonuses (0 = never fires).</summary>
        public int EffectiveCooldown;
        public int BonusDamage;
        public int SpeedPct;
        public int CritPct;
        public List<Effect> ExtraOnFire;
        public List<int> Adjacent;
    }

    public sealed class LoadoutPreview
    {
        public int MaxHp;
        /// <summary>Ordered like the input grid's items.</summary>
        public List<ItemPreview> Items;
    }
}
