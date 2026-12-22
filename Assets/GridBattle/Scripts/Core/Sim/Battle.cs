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
        /// <summary>Charges waiting to be applied, one every <see cref="SimConstants.ChargeIntervalMs"/>: (ms, source uid).</summary>
        public readonly Queue<(int ms, int source)> ChargeQueue = new Queue<(int, int)>();
        public int NextChargeAt;
        public readonly List<Effect> ExtraOnFire = new List<Effect>();
        /// <summary>-1 = unlimited.</summary>
        public int UsesLeft;
        public bool LowHpArmed = true;
        /// <summary>About to fire again from Double Strike (that shot can't double again).</summary>
        public bool DoubleStrike;
        public List<ItemState> Adjacent = new List<ItemState>();
    }

    public sealed class FighterState
    {
        public int Side;
        public string Name;
        public int Hp, MaxHp, Shield, Burn, Poison, Bleed;
        public List<ItemState> Items; // sorted left→right, top→bottom
        public int StartShield;
        /// <summary>Lifesteal not yet healed, in hundredths of an HP (small hits add up).</summary>
        public int LifestealCarry;
        /// <summary>Talents for this battle (empty for enemies).</summary>
        public TalentMods Talents = new TalentMods();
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
            ApplyTalents(Fighters[0], a.Talents);
            ApplyTalents(Fighters[1], b.Talents);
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

        /// <summary>Talents that change items before the fight (the rest act during it).</summary>
        private static void ApplyTalents(FighterState f, List<string> owned)
        {
            if (owned == null || owned.Count == 0) return;
            var m = f.Talents = Talents.ForBattle(owned);
            f.MaxHp += m.MaxHp;
            int defensives = f.Items.Count(i => i.Def.HasTag(Tag.Defensive));
            var bows = f.Items.Where(i => i.Def.DealsDamage && i.Def.HasTag(Tag.Ranged)).ToList();
            Effect OnFire(GameAction a, Target t, Tag? tag = null, bool weapons = false) =>
                new Effect { Trigger = Trigger.OnFire, Action = a, Target = t, TargetTag = tag, OnlyWeapons = weapons };
            foreach (var i in f.Items)
            {
                var d = i.Def;
                if (d.HasTag(Tag.Defensive))
                {
                    i.BonusShield += m.BlockGain;
                    if (m.ShieldWallPct > 0 && i.Adjacent.Any(o => o.Def.HasTag(Tag.Defensive))) i.ShieldPct += m.ShieldWallPct;
                }
                if (!d.DealsDamage) continue;
                i.BonusDamage += m.DamagePerDefensive * defensives + m.WeaponDamage;
                i.CritPct += m.WeaponCritPct;
                i.SpeedPct += m.WeaponSpeedPct;
                if (d.HasTag(Tag.Slashing))
                {
                    i.BonusDamage += m.BladeDamage;
                    i.CritPct += m.BladeCritPct;
                    if (m.DancingBladesMs > 0) i.ExtraOnFire.Add(OnFire(GameAction.Haste(m.DancingBladesMs), Target.Adjacent, Tag.Slashing, true));
                }
                if (d.HasTag(Tag.Ranged))
                {
                    i.SpeedPct += m.RangedSpeedPct;
                    i.CritPct += m.RangedCritPct;
                    i.BonusDamage += m.RangedDamage;
                    if (m.VolleyChargeMs > 0) i.ExtraOnFire.Add(OnFire(GameAction.Charge(m.VolleyChargeMs), Target.Adjacent, Tag.Ranged));
                }
            }
            if (bows.Count == 1) bows[0].SpeedPct += m.SteadyAimPct;
        }

        private static bool PhysicalWeapon(ItemDef d) => d.DealsDamage && TagRules.IsPhysicalHit(d);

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
            TalentsOnFire(item);

            // Double Strike: full again at once, so the second shot comes on the next tick.
            bool again = item.DoubleStrike;
            item.DoubleStrike = false;
            int doubleStrike = Fighters[item.Side].Talents.DoubleStrikePct;
            if (!again && doubleStrike > 0 && item.Def.DealsDamage && item.UsesLeft != 0 && _rng.Chance(doubleStrike))
            {
                item.DoubleStrike = true;
                item.Progress = item.Cooldown;
            }
        }

        /// <summary>Talents that react to one of your items firing.</summary>
        private void TalentsOnFire(ItemState item)
        {
            var owner = Fighters[item.Side];
            var m = owner.Talents;
            if (item.Def.DealsDamage)
            {
                int block = m.WeaponBlock + (item.Def.HasTag(Tag.Ranged) ? m.CoveringFireBlock : 0);
                if (block > 0) GainBlock(owner, block, item.Uid);
                foreach (var o in owner.Items)
                {
                    int ms = o.Def.HasTag(Tag.Shield) ? m.WeaponHastesShieldsMs : 0;
                    if (o.Def.HasTag(Tag.Defensive) && PhysicalWeapon(item.Def)) ms += m.PhysicalHastesDefensiveMs;
                    if (ms > 0) ApplyItemAction(GameAction.Haste(ms), o, item);
                }
            }
            else if (m.MartialLawMs > 0 && !owner.Items.Any(i => TagRules.IsElementalHit(i.Def)))
            {
                var weapon = _rng.Pick(owner.Items.Where(i => i.Def.DealsDamage && i.Cooldown > 0).ToList());
                if (weapon != null) ApplyItemAction(GameAction.Charge(m.MartialLawMs), weapon, item);
            }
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
                        ((e.TriggerTag.HasValue && item.Def.HasTag(e.TriggerTag.Value)) || (e.TriggerTag2.HasValue && item.Def.HasTag(e.TriggerTag2.Value))))
                        Resolve(e, o);
            }
            var m = owner.Talents;
            if (!item.Def.HasTag(Tag.Shield)) return;
            if (m.ShieldCleanse > 0)
            {
                owner.Poison -= Math.Min(owner.Poison, m.ShieldCleanse);
                int bleed = Math.Min(owner.Bleed, m.ShieldCleanse);
                owner.Bleed -= bleed;
                if (bleed > 0) Events.Add(new SimEvent { T = T, Type = SimEventType.BleedReduced, Side = owner.Side, Amount = bleed, SourceUid = item.Uid });
            }
            if (m.ShieldSlowMs > 0)
                foreach (var foe in Fighters[1 - owner.Side].Items) ApplyItemAction(GameAction.Slow(m.ShieldSlowMs), foe, item);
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
                    var m = owner.Talents;
                    var d = src.Def;
                    int amount = a.Amount + src.BonusDamage + src.FadingBonus;
                    if (src.DamagePct != 0) amount = JsMath.Round(amount * (100 + src.DamagePct) / 100.0);
                    bool crit = src.CritPct > 0 && _rng.Chance(src.CritPct);
                    bool rangedCrit = crit && d.HasTag(Tag.Ranged);
                    if (crit) amount = JsMath.Round(amount * ((rangedCrit && m.Deadeye ? 300 : 200) + m.CritDamagePct) / 100.0);
                    // How much Block each point of the hit eats: doubled by Shield Breaker, halved by the target's shields.
                    double toBlock = 1;
                    if (who == enemy)
                    {
                        if (m.PhysicalBreaksBlock && PhysicalWeapon(d)) toBlock *= 2;
                        if ((enemy.Talents.HalfPhysicalToBlock && TagRules.IsPhysicalHit(d)) || (enemy.Talents.HalfElementalToBlock && TagRules.IsElementalHit(d))) toBlock /= 2;
                    }
                    bool thorns = who == enemy && enemy.Talents.Thorns > 0 && enemy.Shield > 0;
                    int hpBefore = who.Hp;
                    DealDamage(who, amount, DamageKind.Hit, false, crit, src.Uid, a.Pierce ? amount : 0, toBlock);
                    if (who == enemy && m.LifestealPct > 0)
                    {
                        owner.LifestealCarry += Math.Max(0, hpBefore - who.Hp) * m.LifestealPct;
                        int heal = owner.LifestealCarry / 100;
                        owner.LifestealCarry %= 100;
                        if (heal > 0 && owner.Hp < owner.MaxHp) Heal(owner, heal, src.Uid);
                    }
                    if (thorns) DealDamage(owner, enemy.Talents.Thorns, DamageKind.Thorns, false, false);
                    if (rangedCrit && who == enemy && m.PinningSlowMs > 0)
                    {
                        var pick = _rng.Pick(enemy.Items.Where(i => i.Cooldown > 0).ToList());
                        if (pick != null) ApplyItemAction(GameAction.Slow(m.PinningSlowMs), pick, src);
                    }
                    if (crit && who == enemy && m.CritStunMs > 0)
                    {
                        var pick = _rng.Pick(enemy.Items.Where(i => i.Cooldown > 0).ToList());
                        if (pick != null) ApplyItemAction(GameAction.Freeze(m.CritStunMs), pick, src);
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
                    AddDot(who, a.Type, a.Amount, src.Uid);
                    break;
                }
                case ActionType.Bleed:
                    AddDot(who, ActionType.Bleed, a.Amount, src.Uid);
                    break;
            }
        }

        private void ApplyItemAction(GameAction a, ItemState t, ItemState src)
        {
            if (t.Cooldown <= 0) return;
            int ms = a.Ms, srcUid = src.Uid;
            ItemStatus status;
            switch (a.Type)
            {
                case ActionType.Haste: t.HasteMs += ms; status = ItemStatus.Haste; break;
                case ActionType.Slow: t.SlowMs += ms; status = ItemStatus.Slow; break;
                case ActionType.Freeze:
                    // Freeze doesn't stack duration, to avoid permanent lockdown.
                    t.FreezeMs = Math.Max(t.FreezeMs, ms);
                    status = ItemStatus.Freeze;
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
        /// <param name="toBlock">Block each blocked point costs (Burn always costs <see cref="BurnShieldMultiplier"/>).</param>
        private void DealDamage(FighterState f, int amount, DamageKind kind, bool ignoreShield, bool crit, int sourceUid = 0, int pierced = 0, double toBlock = 1)
        {
            // Fire burns through shield: each point of Burn takes BurnShieldMultiplier shield (Warded Shield halves that).
            if (kind == DamageKind.Burn) toBlock = f.Talents.HalfElementalToBlock ? BurnShieldMultiplier / 2.0 : BurnShieldMultiplier;
            int blocked = ignoreShield ? 0 : Math.Min((int)Math.Ceiling(f.Shield / toBlock), amount - Math.Min(amount, pierced));
            f.Shield -= Math.Min(f.Shield, (int)Math.Ceiling(blocked * toBlock));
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
