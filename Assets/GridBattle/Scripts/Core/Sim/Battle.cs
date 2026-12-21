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
        /// <summary>Bonus damage that drops by 1 each time this item fires (Scabbard).</summary>
        public int FadingBonus;
        public int CritPct;
        /// <summary>+ flat block on this item's block actions.</summary>
        public int BonusShield;
        /// <summary>+ % on this item's block actions.</summary>
        public int ShieldPct;
        /// <summary>+ % on this item's damage actions.</summary>
        public int DamagePct;
        /// <summary>+ Burn on this item's Burn actions (Fire synergy).</summary>
        public int BonusBurn;
        /// <summary>Charges waiting to be applied, one every <see cref="SimConstants.ChargeIntervalMs"/>: (ms, source uid).</summary>
        public readonly Queue<(int ms, int source)> ChargeQueue = new Queue<(int, int)>();
        public int NextChargeAt;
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
        public int Hp, MaxHp, Shield, Burn, Poison, Bleed;
        public List<ItemState> Items; // sorted left→right, top→bottom
        public int StartShield;
        /// <summary>Tag synergies for this battle (empty for enemies).</summary>
        public SynergyMods Syn = new SynergyMods();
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
            if (a.Synergies) ApplySynergies(Fighters[0], Synergies.ForBattle(a.Grid, opts.GetDef));
            if (b.Synergies) ApplySynergies(Fighters[1], Synergies.ForBattle(b.Grid, opts.GetDef));
            foreach (var f in Fighters) f.Hp = Math.Min(f.Hp, f.MaxHp);
            if (a.StartFull) Fighters[0].Hp = Fighters[0].MaxHp;
            if (b.StartFull) Fighters[1].Hp = Fighters[1].MaxHp;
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
            if (input.DamagePct != 0) foreach (var i in items) i.DamagePct += input.DamagePct;
            return new FighterState { Side = side, Name = input.Name, Hp = input.Hp, MaxHp = input.BaseMaxHp, Items = items };
        }

        private static void ApplyBuffs(FighterState f, FighterBuffs buffs)
        {
            if (buffs == null) return;
            foreach (var i in f.Items)
            {
                if (buffs.weaponDamage != 0 && i.Def.DealsDamage) i.BonusDamage += buffs.weaponDamage;
                if (buffs.chargeSpeedPct != 0) i.SpeedPct += buffs.chargeSpeedPct;
            }
            f.StartShield = buffs.startShield;
        }

        /// <summary>Tag synergies that change items before the fight (the rest act during it).</summary>
        private static void ApplySynergies(FighterState f, SynergyMods m)
        {
            f.Syn = m;
            f.StartShield += m.BlockPerShield * f.Items.Count(i => i.Def.HasTag(Tag.Shield));
            foreach (var i in f.Items)
            {
                var d = i.Def;
                if (d.HasTag(Tag.Lightning)) i.SpeedPct += m.LightningSpeedPct;
                i.SpeedPct += m.AllSpeedPct;
                if (d.HasTag(Tag.Fire)) i.BonusBurn += m.FireBurn;
                if (Synergies.IsPhysicalHit(d)) i.CritPct += m.PhysicalCritPct;
                if (d.DealsDamage && d.HasTag(Tag.Ranged)) i.CritPct += m.RangedCritPct;
                if (d.DealsDamage && d.HasTag(Tag.Slashing) && m.SlashingBleed > 0)
                    i.ExtraOnFire.Add(new Effect { Trigger = Trigger.OnFire, Action = GameAction.Bleed(m.SlashingBleed), Target = Target.Enemy });
            }
        }

        private static bool PhysicalWeapon(ItemDef d) => d.DealsDamage && Synergies.IsPhysicalHit(d);

        private static Target DefaultTarget(GameAction a)
        {
            switch (a.Type)
            {
                case ActionType.Damage:
                case ActionType.Shatter:
                case ActionType.Burn:
                case ActionType.Poison:
                case ActionType.Bleed:
                    return Target.Enemy;
                case ActionType.Shield:
                case ActionType.Heal:
                case ActionType.HealPerBleed:
                case ActionType.MaxHp:
                case ActionType.Cleanse:
                    return Target.Self;
                default:
                    return Target.ThisItem;
            }
        }

        private static bool ConditionMet(Effect e, ItemState src) =>
            !e.AdjacentTag.HasValue || src.Adjacent.Any(o => o.Def.HasTag(e.AdjacentTag.Value));

        /// <param name="ctx">The item whose firing caused the trigger (OnEnemyFire), for Target.TriggerItem.</param>
        private List<ItemState> ItemTargets(Effect e, ItemState src, ItemState ctx = null)
        {
            var owner = Fighters[src.Side];
            var enemy = Fighters[1 - src.Side];
            var target = e.Target == Target.Default ? DefaultTarget(e.Action) : e.Target;
            List<ItemState> ByTag(IEnumerable<ItemState> list) =>
                list.Where(i => (!e.TargetTag.HasValue || i.Def.HasTag(e.TargetTag.Value)) && (!e.TargetTag2.HasValue || i.Def.HasTag(e.TargetTag2.Value))
                                && (!e.ExcludeTag.HasValue || !i.Def.HasTag(e.ExcludeTag.Value))
                                && (!e.OnlyWeapons || i.Def.DealsDamage)).ToList();
            switch (target)
            {
                case Target.ThisItem: return new List<ItemState> { src };
                case Target.TriggerItem: return ctx != null ? new List<ItemState> { ctx } : new List<ItemState>();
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
                            case ActionType.FadingBonusDamage: t.FadingBonus += a.Amount; break;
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
                {
                    bool triggered = false;
                    foreach (var e in item.Def.Effects)
                        if (e.Trigger == Trigger.OnBattleStart) { Resolve(e, item); triggered = true; }
                    if (triggered) Triggered(item);
                }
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
                    if (i.Cooldown <= 0 || i.UsesLeft == 0) continue;
                    // Queued charge: one every ChargeIntervalMs. Charge beyond full is lost; later queued charges
                    // count towards the next activation.
                    if (i.ChargeQueue.Count > 0 && T >= i.NextChargeAt)
                    {
                        var (ms, source) = i.ChargeQueue.Dequeue();
                        i.Progress = Math.Min(i.Cooldown, i.Progress + ms);
                        i.NextChargeAt = T + ChargeIntervalMs;
                        Events.Add(new SimEvent { T = T, Type = SimEventType.Charge, Side = i.Side, Uid = i.Uid, Ms = ms, SourceUid = source });
                    }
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
                    if (item.UsesLeft != 0 && item.Progress >= item.Cooldown) Fire(item);
                }
        }

        private void DotPhase()
        {
            bool burnTick = T % BurnIntervalMs == 0;
            bool poisonTick = T % PoisonIntervalMs == 0;
            bool bleedTick = T % BleedIntervalMs == 0;
            foreach (var f in Fighters)
            {
                if (burnTick && f.Burn > 0)
                {
                    DealDamage(f, f.Burn, DamageKind.Burn, false, false);
                    f.Burn -= 1;
                }
                if (poisonTick && f.Poison > 0) DealDamage(f, f.Poison, DamageKind.Poison, true, false);
                if (bleedTick && f.Bleed > 0) DealDamage(f, f.Bleed, DamageKind.Bleed, true, false);
            }
        }

        private void SuddenDeathPhase()
        {
            if (T < SuddenDeathMs) return;
            int since = T - SuddenDeathMs;
            if (since % SuddenDeathIntervalMs != 0) return;
            if (since == 0) Events.Add(new SimEvent { T = T, Type = SimEventType.SuddenDeath });
            int n = since / SuddenDeathIntervalMs + 1;
            // Sudden death eats shield first, then HP.
            foreach (var f in Fighters) DealDamage(f, n * SuddenDeathStep, DamageKind.SuddenDeath, false, false);
        }

        // ---------------- effects ----------------

        private void Fire(ItemState item)
        {
            item.Progress = 0;
            if (item.UsesLeft > 0) item.UsesLeft -= 1;
            FireOnce(item);
            if (Fighters[item.Side].Syn.PhysicalTwice && PhysicalWeapon(item.Def)) FireOnce(item);
        }

        private void FireOnce(ItemState item)
        {
            Events.Add(new SimEvent { T = T, Type = SimEventType.Fire, Side = item.Side, Uid = item.Uid });
            foreach (var e in item.Def.Effects) if (e.Trigger == Trigger.OnFire) Resolve(e, item);
            foreach (var e in item.ExtraOnFire) Resolve(e, item);
            if (item.FadingBonus > 0) item.FadingBonus -= 1;
            Triggered(item);
            foreach (var adj in item.Adjacent)
            {
                bool triggered = false;
                foreach (var e in adj.Def.Effects)
                    if (e.Trigger == Trigger.OnAdjacentFire) { Resolve(e, adj); triggered = true; }
                if (triggered) Triggered(adj);
            }
            // Enemy items watching for fire (Desert Sands) react to the item that fired.
            foreach (var foe in Fighters[1 - item.Side].Items)
                foreach (var e in foe.Def.Effects)
                    if (e.Trigger == Trigger.OnEnemyFire) Resolve(e, foe, item);
            var owner = Fighters[item.Side];
            var foeSide = Fighters[1 - item.Side];
            // Nature 4: a weapon firing against you poisons its owner.
            if (item.Def.DealsDamage && foeSide.Syn.NaturePoison > 0)
                AddDot(owner, ActionType.Poison, foeSide.Syn.NaturePoison, 0);
            if (Synergies.IsMelee(item.Def) && owner.Syn.MeleeBlock > 0) GainBlock(owner, owner.Syn.MeleeBlock, item.Uid);
        }

        /// <summary>An item triggered: friendly items watching for its tags (OnAllyTrigger) react. Not recursive.</summary>
        private void Triggered(ItemState item)
        {
            var owner = Fighters[item.Side];
            foreach (var o in owner.Items)
            {
                if (o == item) continue;
                foreach (var e in o.Def.Effects)
                    if (e.Trigger == Trigger.OnAllyTrigger &&
                        ((e.TriggerTag.HasValue && TriggersAs(owner, item, e.TriggerTag.Value)) || (e.TriggerTag2.HasValue && TriggersAs(owner, item, e.TriggerTag2.Value))))
                        Resolve(e, o);
            }
            var m = owner.Syn;
            if (m.NatureHeal > 0 && item.Def.HasTag(Tag.Nature)) Heal(owner, m.NatureHeal, item.Uid);
            if (m.HolyFreezeMs > 0 && item.Def.HasTag(Tag.Holy)) FreezeRandomEnemy(owner, m.HolyFreezeMs, item);
            // Sulphur 5: adjacent Demonic weapons fire too (not chained further).
            if (m.SulphurTriggersDemonic && item.Def.HasTag(Tag.Sulphur) && !_sulphurChain)
            {
                _sulphurChain = true;
                foreach (var adj in item.Adjacent.Where(a => a.Def.DealsDamage && a.Def.HasTag(Tag.Demonic)).ToList()) FireOnce(adj);
                _sulphurChain = false;
            }
        }

        private bool _sulphurChain;

        /// <summary>Does this item count as having the tag for triggers? Defensive 6 makes Shield and Armour items count as both.</summary>
        private static bool TriggersAs(FighterState owner, ItemState item, Tag tag)
        {
            if (item.Def.HasTag(tag)) return true;
            return owner.Syn.ShieldArmourShared && (tag == Tag.Shield || tag == Tag.Armour) &&
                   (item.Def.HasTag(Tag.Shield) || item.Def.HasTag(Tag.Armour));
        }

        private void FreezeRandomEnemy(FighterState owner, int ms, ItemState src)
        {
            var pick = _rng.Pick(Fighters[1 - owner.Side].Items.Where(i => i.Cooldown > 0).ToList());
            if (pick != null) ApplyItemAction(GameAction.Freeze(ms), pick, src, owner.Side);
        }

        private void GainBlock(FighterState f, int amount, int sourceUid)
        {
            f.Shield += amount;
            Events.Add(new SimEvent { T = T, Type = SimEventType.Shield, Side = f.Side, Amount = amount, SourceUid = sourceUid });
        }

        private void AddDot(FighterState who, ActionType type, int amount, int sourceUid)
        {
            if (amount <= 0) return;
            bool poison = type == ActionType.Poison, bleed = type == ActionType.Bleed;
            if (bleed) who.Bleed += amount; else if (poison) who.Poison += amount; else who.Burn += amount;
            Events.Add(new SimEvent { T = T, Type = SimEventType.DotApplied, Side = who.Side, DotIsPoison = poison, DotIsBleed = bleed, Amount = amount, SourceUid = sourceUid });
        }

        private void Resolve(Effect e, ItemState src, ItemState ctx = null)
        {
            if (!ConditionMet(e, src)) return;
            var owner = Fighters[src.Side];
            var enemy = Fighters[1 - src.Side];
            var a = e.Action;

            if (a.IsItemAction)
            {
                foreach (var t in ItemTargets(e, src, ctx)) ApplyItemAction(a, t, src);
                return;
            }

            var target = e.Target == Target.Default ? DefaultTarget(a) : e.Target;
            var who = target == Target.Enemy ? enemy : target == Target.Self ? owner : null;
            if (who == null) return;

            switch (a.Type)
            {
                case ActionType.Damage:
                {
                    var m = owner.Syn;
                    var d = src.Def;
                    bool physical = Synergies.IsPhysicalHit(d);
                    int amount = a.Amount + src.BonusDamage + src.FadingBonus;
                    if (who == enemy)
                    {
                        if (m.BluntPerSlow && d.DealsDamage && d.HasTag(Tag.Blunt)) amount += enemy.Items.Sum(i => i.SlowMs) / 1000;
                        if (m.PhysicalPerBleed && d.DealsDamage && physical) amount += enemy.Bleed / 2;
                    }
                    if (src.DamagePct != 0) amount = JsMath.Round(amount * (100 + src.DamagePct) / 100.0);
                    if (m.DemonicDouble && d.HasTag(Tag.Demonic)) amount *= 2;
                    bool crit = src.CritPct > 0 && _rng.Chance(src.CritPct);
                    if (crit) amount *= 2;
                    // Armour 2 / 4: flat reduction on Physical and Elemental hits (once, the larger).
                    int reduce = Math.Max(physical ? who.Syn.PhysicalReduction : 0, Synergies.IsElementalHit(d) ? who.Syn.ElementalReduction : 0);
                    amount = Math.Max(0, amount - reduce);
                    int pierced = a.Pierce ? amount
                        : (m.PhysicalHalfPierce && physical) || (m.PiercingHalfPierce && d.HasTag(Tag.Piercing)) ? amount / 2 : 0;
                    int blocked = DealDamage(who, amount, DamageKind.Hit, false, crit, src.Uid, pierced);
                    // Shield 4: what your Block stopped goes back to the attacker.
                    if (who == enemy && blocked > 0 && enemy.Syn.ReflectBlocked) DealDamage(owner, blocked, DamageKind.Thorns, false, false);
                    if (crit && physical && who == enemy && m.PhysicalCritSlowMs > 0)
                    {
                        var pick = _rng.Pick(enemy.Items.Where(i => i.Cooldown > 0).ToList());
                        if (pick != null) ApplyItemAction(GameAction.Slow(m.PhysicalCritSlowMs), pick, src);
                    }
                    break;
                }
                case ActionType.Shatter:
                {
                    int amount = Math.Min(who.Shield, a.Amount);
                    who.Shield -= amount;
                    Events.Add(new SimEvent { T = T, Type = SimEventType.Shatter, Side = who.Side, Amount = amount, SourceUid = src.Uid });
                    break;
                }
                case ActionType.Shield:
                {
                    int amount = a.Amount + src.BonusShield;
                    if (src.ShieldPct != 0) amount = JsMath.Round(amount * (100 + src.ShieldPct) / 100.0);
                    GainBlock(who, amount, src.Uid);
                    break;
                }
                case ActionType.Heal:
                    Heal(who, a.Amount, src.Uid);
                    break;
                case ActionType.HealPerBleed:
                    if (enemy.Bleed > 0) Heal(owner, a.Amount * enemy.Bleed, src.Uid);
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
                    int amount = a.Amount + (a.Type == ActionType.Burn ? src.BonusBurn : 0);
                    // Elemental 6: Burn and Poison are applied twice.
                    if (owner.Syn.ElementalTwice) amount *= 2;
                    AddDot(who, a.Type, amount, src.Uid);
                    break;
                }
                case ActionType.Bleed:
                    AddDot(who, ActionType.Bleed, a.Amount, src.Uid);
                    break;
            }
        }

        /// <param name="src">The item that caused it; null for a synergy with no item behind it.</param>
        /// <param name="bySide">Who applied it; -1 = src's side.</param>
        private void ApplyItemAction(GameAction a, ItemState t, ItemState src, int bySide = -1)
        {
            if (t.Cooldown <= 0) return;
            var by = Fighters[bySide >= 0 ? bySide : src.Side];
            int ms = a.Ms, srcUid = src?.Uid ?? 0;
            // Elemental 6: your Slow and Freeze on enemy items are applied twice (double length).
            if (by.Syn.ElementalTwice && by.Side != t.Side && (a.Type == ActionType.Slow || a.Type == ActionType.Freeze)) ms *= 2;
            // Fire 2: Freeze on your own items lasts half as long.
            if (a.Type == ActionType.Freeze && Fighters[t.Side].Syn.HalfFreeze) ms /= 2;
            ItemStatus status;
            switch (a.Type)
            {
                case ActionType.Haste: t.HasteMs += ms; status = ItemStatus.Haste; break;
                case ActionType.Slow: t.SlowMs += ms; status = ItemStatus.Slow; break;
                case ActionType.Freeze:
                    // Freeze doesn't stack duration, to avoid permanent lockdown.
                    t.FreezeMs = Math.Max(t.FreezeMs, ms);
                    status = ItemStatus.Freeze;
                    // Ice 2: freezing an enemy item gives you Block.
                    if (by.Side != t.Side && by.Syn.IceFreezeBlock > 0) GainBlock(by, by.Syn.IceFreezeBlock, srcUid);
                    break;
                case ActionType.Charge:
                    // Applied in the charge phase, at most one every ChargeIntervalMs.
                    t.ChargeQueue.Enqueue((a.Ms, srcUid));
                    return;
                default:
                    return;
            }
            Events.Add(new SimEvent { T = T, Type = SimEventType.ItemStatus, Side = t.Side, Uid = t.Uid, Status = status, Ms = ms, SourceUid = srcUid });
        }

        /// <param name="pierced">Part of the amount that skips Block (the rest can be blocked).</param>
        /// <returns>How much Block stopped.</returns>
        private int DealDamage(FighterState f, int amount, DamageKind kind, bool ignoreShield, bool crit, int sourceUid = 0, int pierced = 0)
        {
            int before = f.Shield;
            int blocked = ignoreShield ? 0 : Math.Min(f.Shield, amount - Math.Min(amount, pierced));
            int shieldLost = blocked;
            if (kind == DamageKind.Burn && !ignoreShield)
            {
                // Fire burns through shield: each point of Burn takes BurnShieldMultiplier shield.
                blocked = Math.Min(amount, (f.Shield + BurnShieldMultiplier - 1) / BurnShieldMultiplier);
                shieldLost = Math.Min(f.Shield, blocked * BurnShieldMultiplier);
            }
            f.Shield -= shieldLost;
            f.Hp -= amount - blocked;
            Events.Add(new SimEvent { T = T, Type = SimEventType.Damage, Side = f.Side, Kind = kind, Amount = amount, Blocked = blocked, Crit = crit, SourceUid = sourceUid });
            // Ice 4: your Block breaking freezes a random enemy item.
            if (before > 0 && f.Shield == 0 && f.Syn.IceBreakFreezeMs > 0) FreezeRandomEnemy(f, f.Syn.IceBreakFreezeMs, null);
            CheckLowHp(f);
            return blocked;
        }

        private void Heal(FighterState f, int amount, int sourceUid)
        {
            int actual = Math.Max(0, Math.Min(amount, f.MaxHp - f.Hp));
            f.Hp += actual;
            Events.Add(new SimEvent { T = T, Type = SimEventType.Heal, Side = f.Side, Amount = actual, SourceUid = sourceUid });
            // Elemental 2 / 4: healing reduces your Bleed / Poison (nobody else's heals do).
            if (amount > 0 && f.Bleed > 0 && f.Syn.HealReducesBleed)
            {
                int removed = Math.Min(f.Bleed, (int)Math.Ceiling(f.Bleed * HealDotReduction));
                f.Bleed -= removed;
                Events.Add(new SimEvent { T = T, Type = SimEventType.BleedReduced, Side = f.Side, Amount = removed, SourceUid = sourceUid });
            }
            if (amount > 0 && f.Poison > 0 && f.Syn.HealReducesPoison)
                f.Poison -= Math.Min(f.Poison, (int)Math.Ceiling(f.Poison * HealDotReduction));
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
                Triggered(i);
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
            Bleed = f.Bleed,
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
                    BonusDamage = i.BonusDamage + i.FadingBonus,
                    DamagePct = i.DamagePct,
                    BonusShield = i.BonusShield,
                    ShieldPct = i.ShieldPct,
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
        /// <summary>+ % on damage (skills, e.g. Duelist).</summary>
        public int DamagePct;
        /// <summary>+ flat and + % on shield actions (skills).</summary>
        public int BonusShield, ShieldPct;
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
