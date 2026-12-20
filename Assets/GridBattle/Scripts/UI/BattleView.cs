using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>Replays a precomputed BattleResult: the sim already decided everything, this only animates it.
    /// Call Tick from Update.</summary>
    public sealed class BattleView
    {
        private static readonly int[] Speeds = { 1, 2 };
        /// <summary>Real-time pause after the last event before the result card appears.</summary>
        private const float EndDelay = 0.7f;
        /// <summary>Clamp long frame gaps so a stall never skips half the fight.</summary>
        private const float MaxFrameDtMs = 250f;
        private const float FloaterLife = 0.9f;

        private sealed class Hud
        {
            public VisualElement Root, HpFill, HpLag, ShieldFill, Floaters;
            public Label Name, HpText, Shield, Burn, Poison, Bleed;
            public float LagFrac = 1;
        }

        private sealed class FighterView
        {
            public VisualElement Panel, Grid;
            public Hud Hud;
        }

        private sealed class Floater
        {
            public Label El;
            public float Age;
        }

        /// <summary>A popup above the item that caused (or received) an effect.</summary>
        private sealed class Popup
        {
            public Label El;
            public float Age;
            public float Rise;
        }

        private const float PopupLife = 0.85f;

        public readonly VisualElement Root;
        public bool Playing => _result != null && !_exited;

        private readonly FighterView[] _views;
        private readonly Label _clock;
        private readonly VisualElement _banner;
        private readonly Button _pauseBtn, _speedBtn, _exitBtn;
        private readonly Label _resultLbl;
        /// <summary>Item inspector (PC only; hidden in portrait by USS).</summary>
        private readonly VisualElement _details;
        private FighterInput[] _fighters;
        private LoadoutPreview[] _previews;
        private int _inspected;
        private readonly VisualElement _overlay;
        private readonly DefLookup _getDef;

        private BattleResult _result;
        private readonly Dictionary<int, Tile> _tiles = new Dictionary<int, Tile>();
        private readonly List<Floater> _floaters = new List<Floater>();
        private readonly List<Popup> _popups = new List<Popup>();
        private readonly VisualElement _popLayer;
        /// <summary>Per item: when its last popup appeared (battle ms) and how many share that moment, to stack them.</summary>
        private readonly Dictionary<int, (float t, int n)> _popStack = new Dictionary<int, (float, int)>();
        private float _t;
        private int _evIdx;
        private int _speedIdx;
        private bool _paused, _finished, _exited;
        private float _endTimer = -1;
        private Action _onExit;
        private float _cell = 56;

        public BattleView(DefLookup getDef)
        {
            _getDef = getDef;
            Root = Ui.El("screen battle");
            var enemy = MakeFighterView(false);
            var player = MakeFighterView(true);

            var bar = Ui.El("battle-bar");
            _clock = Ui.Lbl("0.0s", "clock");
            _pauseBtn = Ui.Btn("Pause", "ctl", TogglePause);
            _speedBtn = Ui.Btn("1×", "ctl", CycleSpeed);
            _resultLbl = Ui.Lbl("", "battle-result");
            _exitBtn = Ui.Btn("Continue ▶", "primary exit-fight", Exit);
            bar.Add(_clock);
            bar.Add(_pauseBtn);
            bar.Add(_speedBtn);
            bar.Add(_resultLbl);
            bar.Add(_exitBtn);

            _banner = Ui.Lbl("Sudden death", "banner");
            _banner.pickingMode = PickingMode.Ignore;
            _overlay = Ui.El("overlay");
            Ui.Show(_overlay, false);
            _popLayer = Ui.El("pop-layer");
            _popLayer.pickingMode = PickingMode.Ignore;

            // Enemy on top, player at the bottom (thumb reach on phones).
            Root.Add(enemy.Panel);
            Root.Add(bar);
            Root.Add(player.Panel);
            Root.Add(_banner);
            Root.Add(_popLayer);
            _details = Ui.El("panel details battle-details");
            Root.Add(_details);
            Root.Add(_overlay);
            _views = new[] { player, enemy };
        }

        private static FighterView MakeFighterView(bool player)
        {
            var hud = new Hud
            {
                Root = Ui.El("hud"),
                Name = Ui.Lbl("", "hud-name"),
                Shield = Ui.Lbl("", "dot shield"),
                Burn = Ui.Lbl("", "dot burn"),
                Poison = Ui.Lbl("", "dot poison"),
                Bleed = Ui.Lbl("", "dot bleed"),
                HpLag = Ui.El("hp-lag"),
                HpFill = Ui.El("hp-fill"),
                HpText = Ui.Lbl("", "hp-text"),
                ShieldFill = Ui.El("shield-fill"),
                Floaters = Ui.El("floaters"),
            };
            hud.Floaters.pickingMode = PickingMode.Ignore;
            var dots = Ui.El("hud-dots", hud.Shield, hud.Burn, hud.Poison, hud.Bleed);
            hud.Root.Add(Ui.El("hud-top", hud.Name, dots));
            hud.Root.Add(Ui.El("hp-bar", hud.HpLag, hud.HpFill, hud.HpText));
            hud.Root.Add(Ui.El("shield-bar", hud.ShieldFill));
            hud.Root.Add(hud.Floaters);

            var grid = Ui.El("container battle-grid");
            var panel = Ui.El("fighter " + (player ? "player" : "enemy"));
            if (player) { panel.Add(grid); panel.Add(hud.Root); }
            else { panel.Add(hud.Root); panel.Add(grid); }
            return new FighterView { Panel = panel, Grid = grid, Hud = hud };
        }

        // ---------------- lifecycle ----------------

        public void Play(BattleResult result, FighterInput[] fighters, float cell, Action onExit)
        {
            if (result.Frames == null || result.Frames.Count == 0) throw new ArgumentException("BattleView needs a result recorded with frames");
            _result = result;
            _onExit = onExit;
            _cell = cell;
            _t = 0;
            _evIdx = 0;
            _paused = false;
            _finished = false;
            _exited = false;
            _endTimer = -1;
            Ui.Show(_overlay, false);
            _overlay.Clear();
            _banner.RemoveFromClassList("show");
            ShowControls(true);
            _pauseBtn.text = "Pause";
            _speedBtn.text = $"{Speeds[_speedIdx]}×";
            _tiles.Clear();
            foreach (var f in _floaters) f.El.RemoveFromHierarchy();
            _floaters.Clear();
            ClearPopups();

            for (int side = 0; side < 2; side++)
            {
                var v = _views[side];
                v.Hud.Name.text = fighters[side].Name;
                v.Hud.LagFrac = 1;
                GridDraw.Cells(v.Grid, fighters[side].Grid.width, fighters[side].Grid.height, cell);
            }
            var first = result.Frames[0];
            var previews = new[] { Battle.Preview(fighters[0], _getDef), Battle.Preview(fighters[1], _getDef) };
            _fighters = fighters;
            _previews = previews;
            _inspected = 0;
            InspectHint();
            foreach (var kv in result.ItemIndex)
            {
                var info = kv.Value;
                int cd = 0;
                foreach (var s in first.Fighters[info.Side].Items) if (s.Uid == kv.Key) cd = s.Cooldown;
                var level = fighters[info.Side].Grid.items[info.Index].Level;
                var tile = new Tile(info.Def ?? _getDef(info.DefId), info.X, info.Y, cell, cd, level, previews[info.Side].Items[info.Index]);
                _views[info.Side].Grid.Add(tile.Root);
                _tiles[kv.Key] = tile;
                int uid = kv.Key;
                tile.Root.RegisterCallback<ClickEvent>(_ => Inspect(uid));
            }
            // Draw the opening state without consuming t=0 events, so battle-start effects still animate.
            for (int side = 0; side < 2; side++) RenderFighter(side, first, first, 0, true);
            _clock.text = "0.0s";
        }

        private void InspectHint()
        {
            _details.Clear();
            _details.Add(Ui.Lbl("Click an item to inspect it.", "muted wrap"));
        }

        private void Inspect(int uid)
        {
            if (_result == null || !_result.ItemIndex.TryGetValue(uid, out var info)) return;
            if (_inspected != 0 && _tiles.TryGetValue(_inspected, out var old)) old.Root.RemoveFromClassList("selected");
            _inspected = uid;
            if (_tiles.TryGetValue(uid, out var tile)) tile.Root.AddToClassList("selected");
            var placed = _fighters[info.Side].Grid.items[info.Index];
            var def = info.Def ?? ItemLevels.ForItem(placed, _getDef);
            string note = info.Side == 0 ? null : $"{_fighters[info.Side].Name}'s gear";
            Panels.ItemDetails(_details, def, _previews[info.Side].Items[info.Index], note, placed.Level);
        }

        public void PauseIfPlaying()
        {
            if (_result != null && !_finished && !_paused) TogglePause();
        }

        // ---------------- controls ----------------

        public void TogglePause()
        {
            if (_finished || _result == null) return;
            _paused = !_paused;
            _pauseBtn.text = _paused ? "Play" : "Pause";
        }

        private void CycleSpeed()
        {
            _speedIdx = (_speedIdx + 1) % Speeds.Length;
            _speedBtn.text = $"{Speeds[_speedIdx]}×";
        }

        public void Skip()
        {
            if (_result == null || _finished) return;
            _t = _result.DurationMs;
            _evIdx = _result.Events.Count; // no animations for skipped events
            ClearPopups();
            RenderAt(_t, true);
            Finish(0);
        }

        // ---------------- playback ----------------

        public void Tick(float dtSeconds)
        {
            if (_result == null || _exited) return;
            float dt = Mathf.Clamp(dtSeconds * 1000f, 0, MaxFrameDtMs);
            if (!_paused && !_finished)
            {
                _t = Mathf.Min(_result.DurationMs, _t + dt * Speeds[_speedIdx]);
                RenderAt(_t, false);
                if (_t >= _result.DurationMs) Finish(EndDelay);
            }
            if (_finished && _endTimer >= 0)
            {
                _endTimer -= dtSeconds;
                if (_endTimer < 0) ShowResult();
            }
            UpdateFloaters(dtSeconds);
            if (!_paused) UpdatePopups(dtSeconds * Mathf.Sqrt(Speeds[_speedIdx]));
            foreach (var v in _views)
            {
                // The lag chunk eases down to the real HP, so hits read as a bite out of the bar.
                float target = v.Hud.HpFill.style.width.value.value / 100f;
                v.Hud.LagFrac = Mathf.MoveTowards(v.Hud.LagFrac, target, dtSeconds * 0.8f);
                if (v.Hud.LagFrac < target) v.Hud.LagFrac = target;
                v.Hud.HpLag.style.width = Length.Percent(v.Hud.LagFrac * 100f);
            }
        }

        private void RenderAt(float t, bool instant)
        {
            var frames = _result.Frames;
            int k = Mathf.Clamp(Mathf.FloorToInt(t / SimConstants.TickMs), 0, frames.Count - 1);
            var a = frames[k];
            var b = frames[Mathf.Min(frames.Count - 1, k + 1)];
            float alpha = (t - a.T) / SimConstants.TickMs;

            while (_evIdx < _result.Events.Count && _result.Events[_evIdx].T <= t)
            {
                if (!instant) Animate(_result.Events[_evIdx]);
                _evIdx++;
            }
            for (int side = 0; side < 2; side++) RenderFighter(side, a, b, alpha, instant);
            _clock.text = $"{t / 1000f:0.0}s";
        }

        private void RenderFighter(int side, Frame a, Frame b, float alpha, bool instant)
        {
            var fa = a.Fighters[side];
            var fb = b.Fighters[side];
            // Discrete stats come from the latest *reached* frame.
            var shown = alpha >= 1 ? fb : fa;
            var hud = _views[side].Hud;
            float hpFrac = Mathf.Clamp01(Mathf.Max(0, shown.Hp) / (float)shown.MaxHp);
            hud.HpFill.style.width = Length.Percent(hpFrac * 100f);
            if (instant) hud.LagFrac = hpFrac;
            hud.HpText.text = $"{Mathf.Max(0, shown.Hp)} / {shown.MaxHp}";
            hud.ShieldFill.style.width = Length.Percent(Mathf.Clamp01(shown.Shield / (float)shown.MaxHp) * 100f);
            SetDot(hud.Shield, shown.Shield, "Shield");
            SetDot(hud.Burn, shown.Burn, "Burn");
            SetDot(hud.Poison, shown.Poison, "Poison");
            SetDot(hud.Bleed, shown.Bleed, "Bleed");

            for (int i = 0; i < fa.Items.Length; i++)
            {
                var ia = fa.Items[i];
                var ib = fb.Items[i];
                if (!_tiles.TryGetValue(ia.Uid, out var tile)) continue;
                if (ia.Cooldown > 0)
                {
                    // If the item fired between frames, progress dropped: fill to full instead of rewinding.
                    float target = ib.Progress >= ia.Progress ? ib.Progress : ia.Cooldown;
                    tile.SetCharge((ia.Progress + (target - ia.Progress) * Mathf.Clamp01(alpha)) / ia.Cooldown);
                }
                var s = alpha >= 1 ? ib : ia;
                tile.Root.EnableInClassList("frozen", s.FreezeMs > 0);
                tile.Root.EnableInClassList("hasted", s.HasteMs > 0 && s.SlowMs <= 0);
                tile.Root.EnableInClassList("slowed", s.SlowMs > 0 && s.HasteMs <= 0);
                tile.Root.EnableInClassList("spent", s.UsesLeft == 0);
            }
        }

        private static void SetDot(Label l, int value, string name)
        {
            Ui.Show(l, value > 0);
            if (value > 0) l.text = $"{name} {value}";
        }

        // ---------------- event visuals ----------------

        private void Animate(SimEvent e)
        {
            switch (e.Type)
            {
                case SimEventType.Fire:
                    PulseTile(e.Uid, "fire");
                    // Consumables are used up: grey them out for the rest of the replay.
                    if (_result.ItemIndex.TryGetValue(e.Uid, out var info) && info.Def.Consumable && _tiles.TryGetValue(e.Uid, out var used))
                    {
                        used.Root.AddToClassList("used-up");
                        if (e.Side == Sides.Player) Float(e.Side, $"{info.Def.Name} used up", "heal");
                    }
                    break;
                case SimEventType.Damage:
                {
                    string cls = e.Kind == DamageKind.Hit ? (e.Crit ? "crit" : "hit")
                        : e.Kind == DamageKind.Burn ? "burn" : e.Kind == DamageKind.Poison ? "poison"
                        : e.Kind == DamageKind.Bleed ? "bleed" : e.Kind == DamageKind.Thorns ? "hit" : "suddenDeath";
                    string label = e.Kind == DamageKind.Burn ? $"Burn -{e.Amount}" : e.Kind == DamageKind.Poison ? $"Poison -{e.Amount}"
                        : e.Kind == DamageKind.Bleed ? $"Bleed -{e.Amount}" : e.Kind == DamageKind.Thorns ? $"Thorns -{e.Amount}"
                        : e.Crit ? $"-{e.Amount}!" : $"-{e.Amount}";
                    Float(e.Side, label, cls);
                    if (e.Kind == DamageKind.Hit)
                    {
                        Shake(e.Side, e.Crit);
                        // The item that struck shows what it dealt (before shields soaked any of it).
                        int dealt = e.Amount + e.Blocked;
                        PopOn(e.SourceUid, e.Crit ? $"{dealt}!" : dealt.ToString(), e.Crit ? "dmg crit" : "dmg");
                    }
                    break;
                }
                case SimEventType.Shield:
                    Float(e.Side, $"+{e.Amount} Shield", "shieldf");
                    PopOn(e.SourceUid, $"+{e.Amount}", "shield");
                    break;
                case SimEventType.Shatter:
                    if (e.Amount > 0)
                    {
                        Float(e.Side, $"-{e.Amount} Shield", "hit");
                        Shake(e.Side, false);
                        PopOn(e.SourceUid, $"Shatter {e.Amount}", "dmg");
                    }
                    break;
                case SimEventType.Heal:
                    if (e.Amount > 0)
                    {
                        Float(e.Side, $"+{e.Amount}", "heal");
                        PopOn(e.SourceUid, $"+{e.Amount}", "heal");
                    }
                    break;
                case SimEventType.DotApplied:
                {
                    string dot = e.DotIsBleed ? "Bleed" : e.DotIsPoison ? "Poison" : "Burn";
                    Float(e.Side, $"+{e.Amount} {dot}", "apply");
                    PopOn(e.SourceUid, $"+{e.Amount} {dot}", dot.ToLowerInvariant());
                    break;
                }
                case SimEventType.BleedReduced:
                    if (e.Amount > 0) Float(e.Side, $"-{e.Amount} Bleed", "heal");
                    break;
                case SimEventType.ItemStatus:
                {
                    PulseTile(e.Uid, e.Status == ItemStatus.Freeze ? "hit-freeze" : e.Status == ItemStatus.Slow ? "hit-slow" : "hit-haste", 300);
                    // Shown on the item it lands on: that's the one whose timer changes.
                    string what = e.Status == ItemStatus.Freeze ? "Frozen" : e.Status == ItemStatus.Slow ? "Slowed" : "Haste";
                    PopOn(e.Uid, $"{what} {Ui.Seconds(e.Ms)}", e.Status == ItemStatus.Freeze ? "freeze" : e.Status == ItemStatus.Slow ? "time" : "haste");
                    break;
                }
                case SimEventType.Charge:
                    PulseTile(e.Uid, "charged", 250);
                    PopOn(e.Uid, $"+{Ui.Seconds(e.Ms)}", "haste");
                    break;
                case SimEventType.Cleanse:
                    Float(e.Side, "Cleansed", "heal");
                    PopOn(e.SourceUid, "Cleanse", "heal");
                    break;
                case SimEventType.SuddenDeath: _banner.AddToClassList("show"); break;
            }
        }

        private void PulseTile(int uid, string cls, long hold = 140)
        {
            if (_tiles.TryGetValue(uid, out var t)) Ui.Pulse(t.Root, cls, hold);
        }

        private void Shake(int side, bool big)
        {
            var g = _views[side].Grid;
            float a = big ? 7 : 3;
            float[] offsets = { a, -a, a * 0.5f, -a * 0.5f, 0 };
            for (int i = 0; i < offsets.Length; i++)
            {
                float o = offsets[i];
                g.schedule.Execute(() => g.style.translate = new Translate(o, 0)).ExecuteLater(i * 35);
            }
        }

        private void Float(int side, string text, string cls)
        {
            var box = _views[side].Hud.Floaters;
            var l = Ui.Lbl(text, "floater " + cls);
            l.pickingMode = PickingMode.Ignore;
            float width = box.layout.width > 0 ? box.layout.width : 300;
            l.style.left = width * UnityEngine.Random.Range(0.2f, 0.7f);
            box.Add(l);
            _floaters.Add(new Floater { El = l });
            // Keep the tree small when fast playback produces lots of numbers.
            while (box.childCount > 12)
            {
                var old = box[0];
                _floaters.RemoveAll(f => f.El == old);
                old.RemoveFromHierarchy();
            }
        }

        /// <summary>
        /// Pop a label up from an item's tile. Effects from one trigger (damage + burn, say) stack upwards
        /// instead of covering each other. Ignored for effects with no item behind them (burn ticks, buffs).
        /// </summary>
        private void PopOn(int uid, string text, string cls)
        {
            if (uid <= 0 || !_tiles.TryGetValue(uid, out var tile)) return;
            var tb = tile.Root.worldBound;
            if (float.IsNaN(tb.width) || tb.width <= 0) return;
            var top = _popLayer.WorldToLocal(new Vector2(tb.center.x, tb.yMin));

            int n = 0;
            if (_popStack.TryGetValue(uid, out var last) && _t - last.t < 120) n = last.n + 1;
            _popStack[uid] = (_t, n);

            var l = Ui.Lbl(text, "pop " + cls);
            l.pickingMode = PickingMode.Ignore;
            l.style.left = top.x;
            l.style.top = top.y + Mathf.Min(tb.height * 0.35f, 26f) - n * 22f;
            l.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50));
            l.style.scale = new Scale(new Vector2(0.5f, 0.5f));
            _popLayer.Add(l);
            _popups.Add(new Popup { El = l, Rise = 26f });
            while (_popLayer.childCount > 24)
            {
                var old = _popLayer[0];
                _popups.RemoveAll(q => q.El == old);
                old.RemoveFromHierarchy();
            }
        }

        private void UpdatePopups(float dt)
        {
            for (int i = _popups.Count - 1; i >= 0; i--)
            {
                var p = _popups[i];
                p.Age += dt;
                float k = p.Age / PopupLife;
                if (k >= 1)
                {
                    p.El.RemoveFromHierarchy();
                    _popups.RemoveAt(i);
                    continue;
                }
                // Quick overshoot pop, a short hold, then drift up and fade.
                float pop = k < 0.15f ? Mathf.Lerp(0.5f, 1.25f, k / 0.15f) : k < 0.3f ? Mathf.Lerp(1.25f, 1f, (k - 0.15f) / 0.15f) : 1f;
                p.El.style.scale = new Scale(new Vector2(pop, pop));
                float rise = k < 0.3f ? 0 : (k - 0.3f) / 0.7f * p.Rise;
                p.El.style.marginTop = -rise;
                p.El.style.opacity = k < 0.6f ? 1 : 1 - (k - 0.6f) / 0.4f;
            }
        }

        private void ClearPopups()
        {
            foreach (var p in _popups) p.El.RemoveFromHierarchy();
            _popups.Clear();
            _popStack.Clear();
        }

        private void UpdateFloaters(float dt)
        {
            for (int i = _floaters.Count - 1; i >= 0; i--)
            {
                var f = _floaters[i];
                f.Age += dt;
                float k = f.Age / FloaterLife;
                if (k >= 1)
                {
                    f.El.RemoveFromHierarchy();
                    _floaters.RemoveAt(i);
                    continue;
                }
                f.El.style.translate = new Translate(0, -30 * k);
                f.El.style.opacity = 1 - k * k;
            }
        }

        // ---------------- end ----------------

        private void Finish(float delay)
        {
            if (_finished) return;
            _finished = true;
            _endTimer = delay;
            // The fight is over: clear "Sudden death" so it doesn't sit over the result and Continue button.
            _banner.RemoveFromClassList("show");
            if (delay <= 0) ShowResult();
        }

        private void ShowControls(bool playing)
        {
            Ui.Show(_pauseBtn, playing);
            Ui.Show(_speedBtn, playing);
            Ui.Show(_resultLbl, !playing);
            Ui.Show(_exitBtn, !playing);
        }

        /// <summary>What one item did over the whole fight.</summary>
        private sealed class ItemTotals
        {
            public int Fires, Damage, Shield, Heal, Burn, Poison, Bleed, ControlMs, HasteMs;
            public bool Any => Damage + Shield + Heal + Burn + Poison + Bleed + ControlMs + HasteMs > 0;
        }

        private Dictionary<int, ItemTotals> Totals()
        {
            var totals = new Dictionary<int, ItemTotals>();
            ItemTotals Of(int uid)
            {
                if (!totals.TryGetValue(uid, out var t)) totals[uid] = t = new ItemTotals();
                return t;
            }
            foreach (var e in _result.Events)
            {
                switch (e.Type)
                {
                    case SimEventType.Fire: Of(e.Uid).Fires++; break;
                    // Shield-blocked damage still counts: it's what the item hit for.
                    case SimEventType.Damage: if (e.SourceUid > 0 && e.Kind == DamageKind.Hit) Of(e.SourceUid).Damage += e.Amount + e.Blocked; break;
                    case SimEventType.Shield: if (e.SourceUid > 0) Of(e.SourceUid).Shield += e.Amount; break;
                    case SimEventType.Heal: if (e.SourceUid > 0) Of(e.SourceUid).Heal += e.Amount; break;
                    case SimEventType.DotApplied:
                        if (e.SourceUid > 0)
                        {
                            if (e.DotIsBleed) Of(e.SourceUid).Bleed += e.Amount;
                            else if (e.DotIsPoison) Of(e.SourceUid).Poison += e.Amount;
                            else Of(e.SourceUid).Burn += e.Amount;
                        }
                        break;
                    case SimEventType.ItemStatus:
                        if (e.SourceUid > 0)
                        {
                            if (e.Status == ItemStatus.Haste) Of(e.SourceUid).HasteMs += e.Ms;
                            else Of(e.SourceUid).ControlMs += e.Ms;
                        }
                        break;
                    case SimEventType.Charge: if (e.SourceUid > 0) Of(e.SourceUid).HasteMs += e.Ms; break;
                    case SimEventType.Shatter: if (e.SourceUid > 0) Of(e.SourceUid).Damage += e.Amount; break;
                }
            }
            return totals;
        }

        /// <summary>Lay a summary over every tile: totals per effect, and how often it fired.</summary>
        private void ShowRecap()
        {
            var totals = Totals();
            foreach (var kv in _tiles)
            {
                totals.TryGetValue(kv.Key, out var t);
                var recap = Ui.El("recap");
                recap.pickingMode = PickingMode.Ignore;
                var lines = Ui.El("recap-lines");
                void Line(int v, string text, string kind)
                {
                    if (v > 0) lines.Add(Ui.Lbl(text, "recap-line stat-badge " + kind));
                }
                if (t != null)
                {
                    Line(t.Damage, $"{t.Damage} dmg", "dmg");
                    Line(t.Shield, $"{t.Shield} shield", "shield");
                    Line(t.Heal, $"{t.Heal} heal", "heal");
                    Line(t.Burn, $"{t.Burn} burn", "burn");
                    Line(t.Poison, $"{t.Poison} poison", "poison");
                    Line(t.Bleed, $"{t.Bleed} bleed", "bleed");
                    Line(t.ControlMs, $"{Ui.Seconds(t.ControlMs)} slow", "time");
                    Line(t.HasteMs, $"{Ui.Seconds(t.HasteMs)} haste", "heal");
                }
                if (lines.childCount == 0 && t != null && t.Fires > 0) lines.Add(Ui.Lbl("no effect", "recap-none"));
                recap.Add(lines);
                if (t != null && t.Fires > 0) recap.Add(Ui.Lbl($"×{t.Fires}", "recap-fires"));
                kv.Value.Root.AddToClassList("recapped");
                kv.Value.Root.Add(recap);
            }
        }

        private void ShowResult()
        {
            _endTimer = -1;
            var r = _result;
            string title = r.Winner == Sides.Draw ? "Draw" : r.Winner == 0 ? "Victory" : "Defeat";
            string cls = r.Winner == Sides.Draw ? "draw" : r.Winner == 0 ? "win" : "lose";
            _resultLbl.text = $"{title} · HP {Mathf.Max(0, r.Final[0].Hp)}/{r.Final[0].MaxHp}";
            _resultLbl.EnableInClassList("win", cls == "win");
            _resultLbl.EnableInClassList("lose", cls == "lose");
            ShowControls(false);
            ClearPopups();
            ShowRecap();
            _exitBtn.Focus();
        }

        public void Exit()
        {
            if (_exited || _result == null) return;
            _exited = true;
            Ui.Show(_overlay, false);
            _onExit?.Invoke();
        }

        public bool ResultShowing => _finished && _endTimer < 0;
    }
}
