using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.UI
{
    /// <summary>Replays a precomputed BattleResult: the sim already decided everything, this only animates it.
    /// The player's grid is UI on the left; the fighters are 3D models on a <see cref="BattleStage"/> behind it. Enemy
    /// grids are hidden (they still fight as usual): what their items do shows on the enemy models. Call Tick from Update.</summary>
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
            public VisualElement Root, HpFill, HpLag, ShieldFill;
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
        /// <summary>Item inspector (the player's items; enemy grids are hidden in battle).</summary>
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
        private readonly BattleStage _stage;
        /// <summary>Enemy item uid → which enemy of the group it belongs to.</summary>
        private readonly Dictionary<int, int> _memberOf = new Dictionary<int, int>();
        private EnemyMember[] _members;
        /// <summary>Name and status labels above each enemy model.</summary>
        private readonly VisualElement _stageLabels;
        private readonly List<(Label name, Label status)> _memberLabels = new List<(Label, Label)>();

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

            _stage = new BattleStage();
            _stageLabels = Ui.El("stage-labels");
            _stageLabels.pickingMode = PickingMode.Ignore;
            enemy.Panel.pickingMode = PickingMode.Ignore;
            // The enemy panel is just its HUD, moved each frame to float above the enemy models.
            Root.Add(_stageLabels);
            Root.Add(enemy.Panel);
            Root.Add(player.Panel);
            Root.Add(bar);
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
            };
            var dots = Ui.El("hud-dots", hud.Shield, hud.Burn, hud.Poison, hud.Bleed);
            hud.Root.Add(Ui.El("hud-top", hud.Name, dots));
            hud.Root.Add(Ui.El("hp-bar", hud.HpLag, hud.HpFill, hud.HpText));
            hud.Root.Add(Ui.El("shield-bar", hud.ShieldFill));

            var grid = Ui.El("container battle-grid");
            var panel = Ui.El("fighter " + (player ? "player" : "enemy"));
            panel.Add(hud.Root);
            // Enemy grids are hidden in battle; the element stays (unparented) so the code paths match.
            if (player) panel.Add(grid);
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
            _views[1].Grid.Clear();

            // The stage: one model per enemy, and which enemy each enemy item belongs to.
            _members = BattleStage.Members(fighters[1]);
            _stage.Setup(fighters[1], _getDef);
            _stage.Show(true);
            _memberOf.Clear();
            foreach (var kv in result.ItemIndex)
            {
                if (kv.Value.Side != Sides.Enemy) continue;
                int m = 0;
                for (int i = 0; i < _members.Length; i++) if (kv.Value.X >= _members[i].X0 && kv.Value.X < _members[i].X0 + _members[i].Width) m = i;
                _memberOf[kv.Key] = m;
            }
            _stageLabels.Clear();
            _memberLabels.Clear();
            foreach (var m in _members)
            {
                var name = Ui.Lbl(_members.Length > 1 ? m.Name : "", "stage-name");
                var status = Ui.Lbl("", "stage-status");
                var box = Ui.El("stage-label", name, status);
                box.pickingMode = PickingMode.Ignore;
                _stageLabels.Add(box);
                _memberLabels.Add((name, status));
            }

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
                if (info.Side != Sides.Player) continue; // hidden: shown through the enemy models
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
            _stage.Tick(_paused ? 0 : dtSeconds * Mathf.Sqrt(Speeds[_speedIdx]));
            PlaceStageUi();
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
            SetDot(hud.Shield, shown.Shield, "Block");
            SetDot(hud.Burn, shown.Burn, "Burn");
            SetDot(hud.Poison, shown.Poison, "Poison");
            SetDot(hud.Bleed, shown.Bleed, "Bleed");

            if (side == Sides.Enemy) ShowEnemyStatus(alpha >= 1 ? fb : fa);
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

        /// <summary>Enemy items are hidden: show Freeze and Slow on them as a tint and a label on that enemy's model.</summary>
        private void ShowEnemyStatus(FighterSnapshot f)
        {
            int n = _members.Length;
            var frozen = new bool[n];
            var slowed = new bool[n];
            foreach (var it in f.Items)
            {
                if (!_memberOf.TryGetValue(it.Uid, out int m)) continue;
                if (it.FreezeMs > 0) frozen[m] = true;
                else if (it.SlowMs > 0 && it.HasteMs <= 0) slowed[m] = true;
            }
            for (int m = 0; m < n; m++)
            {
                _stage.SetStatus(m, frozen[m] ? new Color(0.55f, 0.85f, 1f, 1f) : slowed[m] ? new Color(0.75f, 0.55f, 1f, 0.8f) : Color.clear);
                if (m >= _memberLabels.Count) continue;
                var status = _memberLabels[m].status;
                status.text = frozen[m] ? "Frozen" : slowed[m] ? "Slowed" : "";
                status.EnableInClassList("freeze", frozen[m]);
                status.EnableInClassList("time", slowed[m]);
                Ui.Show(status, frozen[m] || slowed[m]);
            }
        }

        /// <summary>Keep the enemy HUD and the per-enemy labels over their models.</summary>
        private void PlaceStageUi()
        {
            var panel = Root.panel;
            if (panel == null) return;
            var hud = _views[1].Panel;
            var top = _stage.GroupTop(panel);
            if (!float.IsNaN(top.x))
            {
                var local = Root.WorldToLocal(top);
                hud.style.left = local.x;
                // The HUD hangs up from this point: keep it below the control bar for tall enemies.
                hud.style.top = Mathf.Max(local.y, 128f);
            }
            for (int m = 0; m < _memberLabels.Count && m < _stageLabels.childCount; m++)
            {
                var p = _stage.PanelPoint(panel, Sides.Enemy, m, 1.08f);
                if (float.IsNaN(p.x)) continue;
                var local = _stageLabels.WorldToLocal(p);
                var box = _stageLabels[m];
                box.style.left = local.x;
                box.style.top = local.y;
            }
        }

        /// <summary>Which enemy a hit on the enemy side lands on: the group shares one HP pool, so any of them.</summary>
        private int AnyMember() => _members == null || _members.Length <= 1 ? 0 : UnityEngine.Random.Range(0, _members.Length);

        /// <summary>The model behind an item: its enemy for enemy items, the player for theirs.</summary>
        private int MemberOf(int uid) => _memberOf.TryGetValue(uid, out int m) ? m : 0;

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
                    int target = e.Side == Sides.Enemy ? AnyMember() : 0;
                    string cls = e.Kind == DamageKind.Hit ? (e.Crit ? "crit" : "hit")
                        : e.Kind == DamageKind.Burn ? "burn" : e.Kind == DamageKind.Poison ? "poison"
                        : e.Kind == DamageKind.Bleed ? "bleed" : e.Kind == DamageKind.Thorns ? "hit" : "suddenDeath";
                    string label = e.Kind == DamageKind.Burn ? $"Burn -{e.Amount}" : e.Kind == DamageKind.Poison ? $"Poison -{e.Amount}"
                        : e.Kind == DamageKind.Bleed ? $"Bleed -{e.Amount}" : e.Kind == DamageKind.Thorns ? $"Thorns -{e.Amount}"
                        : e.Crit ? $"-{e.Amount}!" : $"-{e.Amount}";
                    Float(e.Side, label, cls, target);
                    if (e.Kind == DamageKind.Hit || e.Kind == DamageKind.Thorns)
                    {
                        _stage.Hit(e.Side, target, e.Crit);
                        if (e.SourceUid > 0) _stage.Lunge(1 - e.Side, MemberOf(e.SourceUid));
                    }
                    else _stage.Flash(e.Side, target, e.Kind == DamageKind.Burn ? new Color(1f, 0.5f, 0.15f) : e.Kind == DamageKind.Poison ? new Color(0.5f, 1f, 0.3f)
                        : e.Kind == DamageKind.Bleed ? new Color(0.9f, 0.1f, 0.15f) : Color.red, 0.6f);
                    if (e.Kind == DamageKind.Hit)
                    {
                        // The item that struck shows what it hit for. Amount is the whole hit, Block included (Blocked is
                        // the part of it Block soaked), so it isn't added again.
                        int dealt = e.Amount;
                        PopOn(e.SourceUid, e.Crit ? $"{dealt}!" : dealt.ToString(), e.Crit ? "dmg crit" : "dmg");
                    }
                    break;
                }
                case SimEventType.Shield:
                    Float(e.Side, $"+{e.Amount} Block", "shieldf", MemberOf(e.SourceUid));
                    _stage.Flash(e.Side, MemberOf(e.SourceUid), new Color(0.45f, 0.7f, 1f), 0.5f);
                    PopOn(e.SourceUid, $"+{e.Amount}", "shield");
                    break;
                case SimEventType.Shatter:
                    if (e.Amount > 0)
                    {
                        int target = e.Side == Sides.Enemy ? AnyMember() : 0;
                        Float(e.Side, $"-{e.Amount} Block", "hit", target);
                        _stage.Hit(e.Side, target, false);
                        PopOn(e.SourceUid, $"Shatter {e.Amount}", "dmg");
                    }
                    break;
                case SimEventType.Heal:
                    if (e.Amount > 0)
                    {
                        Float(e.Side, $"+{e.Amount}", "heal", MemberOf(e.SourceUid));
                        _stage.Flash(e.Side, MemberOf(e.SourceUid), new Color(0.4f, 1f, 0.5f), 0.5f);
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
                    // A hidden enemy item: the flash goes on its enemy's model.
                    if (e.Side == Sides.Enemy)
                        _stage.Flash(Sides.Enemy, MemberOf(e.Uid), e.Status == ItemStatus.Freeze ? new Color(0.6f, 0.9f, 1f) : e.Status == ItemStatus.Slow ? new Color(0.7f, 0.5f, 1f) : new Color(1f, 0.9f, 0.4f), 0.9f);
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
                    Float(e.Side, "Cleansed", "heal", MemberOf(e.SourceUid));
                    PopOn(e.SourceUid, "Cleanse", "heal");
                    break;
                case SimEventType.SuddenDeath: _banner.AddToClassList("show"); break;
            }
        }

        private void PulseTile(int uid, string cls, long hold = 140)
        {
            if (_tiles.TryGetValue(uid, out var t)) Ui.Pulse(t.Root, cls, hold);
        }

        /// <summary>A number or word rising from a fighter's model (for the enemy side, one enemy of the group).</summary>
        private void Float(int side, string text, string cls, int member = -1)
        {
            if (side == Sides.Enemy && member < 0) member = AnyMember();
            var at = _stage.PanelPoint(Root.panel, side, Math.Max(0, member), 0.8f);
            if (float.IsNaN(at.x)) return;
            var local = _popLayer.WorldToLocal(at);
            var l = Ui.Lbl(text, "floater " + cls);
            l.pickingMode = PickingMode.Ignore;
            l.style.left = local.x + UnityEngine.Random.Range(-40f, 40f);
            l.style.top = local.y + UnityEngine.Random.Range(-14f, 14f);
            _popLayer.Add(l);
            _floaters.Add(new Floater { El = l });
            // Keep the tree small when fast playback produces lots of numbers.
            if (_floaters.Count > 16)
            {
                _floaters[0].El.RemoveFromHierarchy();
                _floaters.RemoveAt(0);
            }
        }

        /// <summary>
        /// Pop a label up from an item's tile. Effects from one trigger (damage + burn, say) stack upwards
        /// instead of covering each other. Ignored for effects with no item behind them (burn ticks, buffs).
        /// </summary>
        private void PopOn(int uid, string text, string cls)
        {
            if (uid <= 0) return;
            Vector2 top;
            float lift;
            int key = uid;
            if (_memberOf.TryGetValue(uid, out int member))
            {
                // Hidden enemy item: pop over its enemy's head, stacking per enemy.
                var p = _stage.PanelPoint(Root.panel, Sides.Enemy, member, 1.0f);
                if (float.IsNaN(p.x)) return;
                top = _popLayer.WorldToLocal(p);
                lift = 0;
                key = -1 - member;
            }
            else
            {
                if (!_tiles.TryGetValue(uid, out var tile)) return;
                var tb = tile.Root.worldBound;
                if (float.IsNaN(tb.width) || tb.width <= 0) return;
                top = _popLayer.WorldToLocal(new Vector2(tb.center.x, tb.yMin));
                lift = Mathf.Min(tb.height * 0.35f, 26f);
            }

            int n = 0;
            if (_popStack.TryGetValue(key, out var last) && _t - last.t < 120) n = last.n + 1;
            _popStack[key] = (_t, n);

            var l = Ui.Lbl(text, "pop " + cls);
            l.pickingMode = PickingMode.Ignore;
            l.style.left = top.x;
            l.style.top = top.y + lift - n * 22f;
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
                f.El.style.translate = new Translate(Length.Percent(-50), -40 * k);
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
                    // Blocked damage still counts: Amount is what the item hit for, Block included.
                    case SimEventType.Damage: if (e.SourceUid > 0 && e.Kind == DamageKind.Hit) Of(e.SourceUid).Damage += e.Amount; break;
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
                    Line(t.Shield, $"{t.Shield} block", "shield");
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
            if (r.Winner != Sides.Draw) _stage.SetDefeated(1 - r.Winner, true);
            ShowRecap();
            _exitBtn.Focus();
        }

        public void Exit()
        {
            if (_exited || _result == null) return;
            _exited = true;
            Ui.Show(_overlay, false);
            _stage.Show(false);
            _onExit?.Invoke();
        }

        public bool ResultShowing => _finished && _endTimer < 0;
    }
}
