using System;
using UnityEngine;
using UnityEngine.UIElements;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
using static GridBattle.UI.Ui;

namespace GridBattle.UI
{
    /// <summary>
    /// The game's single controller: owns the run and profile state, saves them, and rebuilds the UI Toolkit
    /// screens (Camp, board, battle replay, run summary) from that state.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameController : MonoBehaviour
    {
        private const string RunKey = "grid-battle/run/v1";
        private const string MetaKey = "grid-battle/meta/v1";
        private static readonly DefLookup GetDef = Items.Lookup;

        /// <summary>The UI root, for tests and script eval.</summary>
        public VisualElement Root { get; private set; }
        public RunState CurrentRun => _run;
        public MetaState CurrentMeta => _meta;
        public bool InCamp => _inHub;

        private MetaState _meta;
        private RunState _run;
        private bool _inHub;
        private string _hubMsg = "";
        private ItemRef? _selected;
        private int _pathSel;
        private bool _lootDismissed;
        private (FighterInput enemy, int index)? _inspectEnemy;
        private int? _shopInspect;
        private string _shopMsg = "";
        private bool _inBattle;

        // layout
        private float _cell = 64, _miniCell = 34, _battleCell = 56;
        private bool _portrait;

        // elements
        private VisualElement _app, _overlay, _dragLayer;
        private VisualElement _boardScreen, _summaryScreen, _hubScreen;
        private Label _statRenown, _statHp, _statGold, _statAct, _statSize, _devMsg;
        private VisualElement _path, _consumables, _details;
        private Button _lootBanner, _sell, _growLeft, _growRight;
        private VisualElement _topbar;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;
        private const float TopbarPadding = 8; // matches .topbar padding in GridBattle.uss
        private BoardView _board;
        private BattleView _battle;

        // ---------------------------------------------------------------------------
        // Lifecycle
        // ---------------------------------------------------------------------------

        private void OnEnable()
        {
            Root = GetComponent<UIDocument>().rootVisualElement;
            Build();
            _meta = LoadMeta();
            var saved = LoadRun();
            _inHub = saved == null;
            _run = saved ?? Run.New(Seeds.Random(), Meta.RunSetup(_meta, Items.All));
            // A run that ended before its payout was saved (e.g. quit mid-replay) is settled on load.
            if (!_inHub && Run.IsOver(_run) && !_run.settled) Commit(_run);
            Render();
        }

        private void Update()
        {
            ApplySafeArea();
            if (!_inBattle) return;
            _battle.Tick(Time.unscaledDeltaTime);
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) _battle.TogglePause();
#endif
        }

        // Switching apps pauses the fight instead of fast-forwarding through it on return.
        private void OnApplicationPause(bool paused)
        {
            if (paused && _inBattle) _battle.PauseIfPlaying();
        }

        private void OnApplicationFocus(bool focus)
        {
            if (!focus && _inBattle && !Application.runInBackground) _battle.PauseIfPlaying();
        }

        // ---------------------------------------------------------------------------
        // Persistence (PlayerPrefs + JsonUtility)
        // ---------------------------------------------------------------------------

        private static MetaState LoadMeta()
        {
            try
            {
                var raw = PlayerPrefs.GetString(MetaKey, "");
                if (raw.Length > 0)
                {
                    var m = JsonUtility.FromJson<MetaState>(raw);
                    if (m != null && m.version == Meta.Version) return m;
                }
            }
            catch (Exception e) { Debug.LogWarning($"Grid Battle: ignoring unreadable profile ({e.Message})"); }
            return Meta.New();
        }

        private void SaveMeta()
        {
            PlayerPrefs.SetString(MetaKey, JsonUtility.ToJson(_meta));
            PlayerPrefs.Save();
        }

        private static RunState LoadRun()
        {
            try
            {
                var raw = PlayerPrefs.GetString(RunKey, "");
                if (raw.Length == 0) return null;
                var r = JsonUtility.FromJson<RunState>(raw);
                if (r != null && r.version == Run.Version && r.board != null &&
                    GridMath.IsValid(r.board.grid, GetDef) && GridMath.IsValid(r.board.bench, GetDef))
                    return r;
            }
            catch (Exception e) { Debug.LogWarning($"Grid Battle: ignoring unreadable run save ({e.Message})"); }
            return null;
        }

        private void SaveRun()
        {
            PlayerPrefs.SetString(RunKey, JsonUtility.ToJson(_run));
            PlayerPrefs.Save();
        }

        private static void ClearRun()
        {
            PlayerPrefs.DeleteKey(RunKey);
            PlayerPrefs.Save();
        }

        private void Commit(RunState next)
        {
            _run = next;
            // Pay Renown the moment a run ends (before any replay), exactly once.
            if (Run.IsOver(_run) && !_run.settled)
            {
                (_meta, _run) = Meta.SettleRun(_meta, _run);
                SaveMeta();
            }
            SaveRun();
        }

        // ---------------------------------------------------------------------------
        // Building the static shell
        // ---------------------------------------------------------------------------

        private void Build()
        {
            Root.Clear();
            _app = El("app");
            _app.style.flexGrow = 1;
            Root.Add(_app);

            // top bar
            _statRenown = Lbl("", "stat gold");
            _statHp = Lbl("", "stat hp");
            _statGold = Lbl("", "stat gold");
            _statAct = Lbl("", "stat");
            _statSize = Lbl("", "stat");
            _topbar = El("topbar", Lbl("Grid Battle", "brand"), El("stats", _statRenown, _statHp, _statGold, _statAct, _statSize));
            _app.Add(_topbar);

            var screens = El("screens");
            _app.Add(screens);

            // board screen
            _boardScreen = El("screen board-screen");
            var gridEl = El("container grid");
            var benchEl = El("container bench");
            var benchLabel = El("row", Lbl("BENCH", "zone-label"), Lbl("  · INACTIVE", "zone-label"));
            var boardArea = El("board-area",
                El("zone", Lbl("CHARACTER", "zone-label"), gridEl),
                El("zone", benchLabel, benchEl));
            _boardScreen.Add(boardArea);

            var side = new ScrollView(ScrollViewMode.Vertical);
            side.AddToClassList("side");
            var sideContent = El("side-content");
            _lootBanner = Btn("Loot waiting: tap to choose", "loot-banner", () => { _lootDismissed = false; Render(); });
            _path = El("panel");
            _consumables = El("panel");
            _details = El("panel");
            _sell = Btn("Sell selected", null, SellSelected);
            sideContent.Add(_lootBanner);
            sideContent.Add(_path);
            sideContent.Add(_consumables);
            sideContent.Add(_details);
            sideContent.Add(El("row", El(null) /* spacer */, _sell));
            sideContent.Add(BuildDevTools());
            side.Add(sideContent);
            _boardScreen.Add(side);
            screens.Add(_boardScreen);

            _battle = new BattleView(GetDef);
            screens.Add(_battle.Root);
            _summaryScreen = El("screen summary-screen");
            screens.Add(_summaryScreen);
            _hubScreen = El("screen");
            screens.Add(_hubScreen);

            _overlay = El("overlay");
            _app.Add(_overlay);
            _dragLayer = El("drag-layer");
            _dragLayer.pickingMode = PickingMode.Ignore;
            _app.Add(_dragLayer);

            _board = new BoardView(gridEl, benchEl, _dragLayer, GetDef);
            _board.Moved += result =>
            {
                // Dropping an item onto its twin (or anything that leaves two twins) merges them.
                var merged = Board.AutoMerge(result.State, result.Ref);
                Commit(Run.SetBoard(_run, merged.State, GetDef));
                _selected = merged.Ref ?? result.Ref;
                _inspectEnemy = null;
                _shopInspect = null;
                Render();
            };
            _board.Selected += r =>
            {
                _selected = r;
                _inspectEnemy = null;
                _shopInspect = null;
                Render();
            };

            _app.RegisterCallback<GeometryChangedEvent>(_ => UpdateLayout());
        }

        private VisualElement BuildDevTools()
        {
            var dev = new Foldout { text = "Dev tools", value = false };
            dev.AddToClassList("dev");
            _growLeft = Btn("+ Column left", null, () => DevGrow(true));
            _growRight = Btn("+ Column right", null, () => DevGrow(false));
            var buttons = El("dev-buttons",
                _growLeft, _growRight,
                Btn("Random item → bench", null, DevRandomItem),
                Btn("Full heal", null, () => { Commit(WithHp(_run, Run.MaxHp(_run, GetDef))); Render(); }),
                Btn("Abandon run", null, () => { Commit(Run.Abandon(_run)); Render(); }));
            _devMsg = Lbl("", "dev-msg");
            dev.Add(buttons);
            dev.Add(_devMsg);
            return dev;
        }

        private static RunState WithHp(RunState r, int hp)
        {
            var n = r.Clone();
            n.hp = hp;
            return n;
        }

        /// <summary>Cell sizes follow the screen: portrait phones stack everything, landscape puts the side panel right.</summary>
        /// <summary>
        /// Keeps the UI clear of notches, rounded corners and the home indicator. The top inset goes into the
        /// top bar's padding so its background still fills the area behind the notch.
        /// </summary>
        private void ApplySafeArea()
        {
            var panel = Root?.panel;
            if (panel == null) return;
            var safe = Screen.safeArea;
            var screen = new Vector2Int(Screen.width, Screen.height);
            if (safe == _lastSafeArea && screen == _lastScreen) return;
            _lastSafeArea = safe;
            _lastScreen = screen;

            // Screen space has its origin bottom-left; panel space top-left.
            var topLeft = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(safe.xMin, Screen.height - safe.yMax));
            var bottomRight = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(Screen.width - safe.xMax, safe.yMin));
            _app.style.paddingLeft = Mathf.Max(0, topLeft.x);
            _app.style.paddingRight = Mathf.Max(0, bottomRight.x);
            _app.style.paddingBottom = Mathf.Max(0, bottomRight.y);
            _topbar.style.paddingTop = TopbarPadding + Mathf.Max(0, topLeft.y);
            _app.schedule.Execute(UpdateLayout);
        }

        private void UpdateLayout()
        {
            var content = _app.contentRect;
            float w = content.width, h = content.height;
            if (float.IsNaN(w) || w <= 0 || h <= 0) return;
            bool portrait = w < 700 || h > w * 1.05f;
            int benchW = Math.Max(_run?.board.bench.width ?? Run.BenchWidth, Run.BenchWidth);
            float cell = portrait
                ? Mathf.Min(64, (w - 40) / Math.Max(Board.MaxGridWidth, benchW))
                : Mathf.Min(76, (h - 140) / 3f, (w - 400) / (Board.MaxGridWidth + benchW + 0.6f));
            cell = Mathf.Max(30, Mathf.Floor(cell));
            float battleCell = Mathf.Max(28, Mathf.Floor(Mathf.Min(64, (h - 250) / 6f, (w - 40) / Board.MaxGridWidth)));
            float mini = Mathf.Max(24, Mathf.Floor(Mathf.Min(40, cell * 0.6f)));
            bool changed = portrait != _portrait || Math.Abs(cell - _cell) > 0.5f || Math.Abs(battleCell - _battleCell) > 0.5f;
            _portrait = portrait;
            _app.EnableInClassList("portrait", portrait);
            _cell = cell;
            _battleCell = battleCell;
            _miniCell = mini;
            if (changed && !_inBattle) Render();
        }

        // ---------------------------------------------------------------------------
        // Rendering
        // ---------------------------------------------------------------------------

        private enum ScreenId { Board, Battle, Summary, Hub }

        private void ShowScreen(ScreenId s)
        {
            Show(_boardScreen, s == ScreenId.Board);
            Show(_battle.Root, s == ScreenId.Battle);
            Show(_summaryScreen, s == ScreenId.Summary);
            Show(_hubScreen, s == ScreenId.Hub);
        }

        private void RenderTopbar()
        {
            _statRenown.text = $"{_meta.renown} Renown";
            Show(_statRenown, _inHub);
            foreach (var l in new[] { _statHp, _statGold, _statAct, _statSize }) Show(l, !_inHub);
            _statHp.text = $"HP {Math.Max(0, _run.hp)}/{Run.MaxHp(_run, GetDef)}";
            _statGold.text = $"{_run.gold} gold";
            _statAct.text = Run.IsOver(_run) ? "Run over" : $"Act {_run.act} · {_run.step + 1}/{Run.StepsPerAct}";
            _statSize.text = $"{_run.board.grid.width}×{_run.board.grid.height}";
        }

        /// <summary>Rebuild the UI from the current state.</summary>
        public void Render()
        {
            if (_run == null) return;
            RenderTopbar();
            if (_inHub)
            {
                Panels.HideOverlay(_overlay);
                Panels.Hub(_hubScreen, _meta, _hubMsg, GetDef, _miniCell, new Panels.HubHandlers
                {
                    Start = StartNewRun,
                    BuyUpgrade = id => ApplyMeta(Meta.BuyUpgrade(_meta, id)),
                    UnlockItem = id => ApplyMeta(Meta.UnlockItem(_meta, id)),
                    DevRenown = () =>
                    {
                        var m = _meta.Clone();
                        m.renown += 50;
                        ApplyMeta((m, MetaFailure.None));
                    },
                });
                ShowScreen(ScreenId.Hub);
                return;
            }
            if (Run.IsOver(_run))
            {
                Panels.HideOverlay(_overlay);
                Panels.Summary(_summaryScreen, _run, GetDef, _miniCell, GoToCamp);
                ShowScreen(ScreenId.Summary);
                return;
            }

            ShowScreen(ScreenId.Board);
            if (_selected.HasValue && Board.GetItem(_run.board, _selected.Value) == null) _selected = null;
            _board.Render(_run.board, _selected, _cell, Battle.Preview(Run.PlayerFighter(_run), GetDef));
            RenderDetails();

            var selItem = _selected.HasValue && _inspectEnemy == null && _shopInspect == null ? Board.GetItem(_run.board, _selected.Value) : null;
            _sell.SetEnabled(selItem != null && _run.phase != RunPhase.Grow);
            _sell.text = selItem != null
                ? $"Sell {GetDef(selItem.defId).Name} (+{Run.SellPrice(ItemLevels.ForItem(selItem, GetDef))} gold)"
                : "Sell selected";

            Panels.ConsumablesBar(_consumables, _run, i => { Commit(Run.UseConsumable(_run, i, GetDef)); Render(); });

            if (_run.phase == RunPhase.Shop) RenderShop();
            else
                Panels.Path(_path, _run, _pathSel, GetDef, _miniCell, new Panels.PathHandlers
                {
                    Select = i => { _pathSel = i; _inspectEnemy = null; Render(); },
                    Go = Go,
                    InspectEnemyItem = (enemy, i) => { _inspectEnemy = (enemy, i); _selected = null; _shopInspect = null; Render(); },
                });

            Show(_lootBanner, _run.phase == RunPhase.Loot && _lootDismissed);
            RenderOverlay();
            bool canGrow = Board.CanGrow(_run.board);
            _growLeft.SetEnabled(canGrow);
            _growRight.SetEnabled(canGrow);
        }

        private void RenderDetails()
        {
            var shopItem = _shopInspect.HasValue && _run.HasShop && _shopInspect.Value < _run.shop.items.Count ? _run.shop.items[_shopInspect.Value] : null;
            if (shopItem != null)
            {
                Panels.ItemDetails(_details, GetDef(shopItem.defId), null, $"Merchant's stock · {shopItem.price} gold");
                return;
            }
            if (_inspectEnemy.HasValue)
            {
                var (enemy, index) = _inspectEnemy.Value;
                var ep = Battle.Preview(enemy, GetDef);
                var enemyItem = enemy.Grid.items[index];
                Panels.ItemDetails(_details, ItemLevels.ForItem(enemyItem, GetDef), ep.Items[index], $"{enemy.Name}'s gear", enemyItem.Level);
                return;
            }
            var item = _selected.HasValue ? Board.GetItem(_run.board, _selected.Value) : null;
            if (item == null)
            {
                Panels.Hint(_details);
                return;
            }
            bool onGrid = _selected.Value.Container == ContainerId.Grid;
            var preview = onGrid ? Battle.Preview(Run.PlayerFighter(_run), GetDef).Items[_selected.Value.Index] : null;
            Panels.ItemDetails(_details, ItemLevels.ForItem(item, GetDef), preview, onGrid ? null : "On the bench: inactive in combat.", item.Level);
        }

        private void RenderShop()
        {
            void Attempt(ShopResult r, Action<ShopResult> apply)
            {
                if (!r.Ok) _shopMsg = Panels.ShopError(r.Error);
                else
                {
                    _shopMsg = "";
                    apply(r);
                }
                Render();
            }
            Panels.Shop(_path, _run, _shopInspect, _shopMsg, GetDef, new Panels.ShopHandlers
            {
                Inspect = i => { _shopInspect = i; _selected = null; _inspectEnemy = null; Render(); },
                BuyItem = i => Attempt(Run.BuyItem(_run, i, GetDef), ok => { Commit(ok.Run); _selected = ok.Ref; _shopInspect = null; }),
                BuyConsumable = i => Attempt(Run.BuyConsumable(_run, i), ok => Commit(ok.Run)),
                Heal = () => Attempt(Run.BuyHeal(_run, GetDef), ok => Commit(ok.Run)),
                Reroll = () => Attempt(Run.RerollShop(_run, Run.Pool(_run, Items.All), GetDef), ok => { Commit(ok.Run); _shopInspect = null; }),
                Leave = () => { Commit(Run.LeaveShop(_run)); _shopInspect = null; _shopMsg = ""; Render(); },
            });
        }

        private void RenderOverlay()
        {
            if (_run.phase == RunPhase.Grow)
            {
                Panels.Grow(_overlay, left => { Commit(Run.ChooseGrowth(_run, left)); _lootDismissed = false; Render(); });
            }
            else if (_run.phase == RunPhase.Loot && _run.loot.Count > 0 && !_lootDismissed)
            {
                Panels.LootPick(_overlay, _run, GetDef, new Panels.LootHandlers
                {
                    Take = i =>
                    {
                        var t = Run.TakeLoot(_run, i, GetDef);
                        if (t == null) return false;
                        Commit(t.Value.run);
                        _selected = t.Value.where;
                        _inspectEnemy = null;
                        Render();
                        return true;
                    },
                    Skip = () => { Commit(Run.SkipLoot(_run)); Render(); },
                    Rearrange = () => { _lootDismissed = true; Render(); },
                });
            }
            else Panels.HideOverlay(_overlay);
        }

        // ---------------------------------------------------------------------------
        // Actions
        // ---------------------------------------------------------------------------

        private string MetaError(MetaFailure f)
        {
            switch (f)
            {
                case MetaFailure.Renown: return "Not enough Renown.";
                case MetaFailure.Maxed: return "Already maxed.";
                case MetaFailure.Owned: return "Already unlocked.";
                case MetaFailure.Locked: return "Locked.";
                default: return "";
            }
        }

        private void ApplyMeta((MetaState meta, MetaFailure error) r)
        {
            _hubMsg = MetaError(r.error);
            if (r.error == MetaFailure.None)
            {
                _meta = r.meta;
                SaveMeta();
            }
            Render();
        }

        private void Go(MapNode node)
        {
            if (_run.phase != RunPhase.Map) return;
            _pathSel = 0;
            _selected = null;
            _inspectEnemy = null;
            if (node.type == NodeType.Shop)
            {
                Commit(Run.EnterShop(_run, node, Run.Pool(_run, Items.All), GetDef));
                _shopMsg = "";
                Render();
                return;
            }
            if (node.type == NodeType.Rest)
            {
                int before = _run.hp;
                Commit(Run.Rest(_run, GetDef));
                _devMsg.text = $"Rested: +{_run.hp - before} HP.";
                Render();
                return;
            }
            // Resolve and save first: quitting mid-animation can't undo the outcome.
            var r = Run.ResolveFight(_run, node, GetDef, Run.Pool(_run, Items.All));
            Commit(r.Run);
            _lootDismissed = false;
            Panels.HideOverlay(_overlay);
            _inBattle = true;
            ShowScreen(ScreenId.Battle);
            _battle.Play(r.Result, new[] { r.Player, r.Enemy }, _battleCell, () =>
            {
                _inBattle = false;
                Render();
            });
        }

        public void StartNewRun()
        {
            _inHub = false;
            Commit(Run.New(Seeds.Random(), Meta.RunSetup(_meta, Items.All)));
            _selected = null;
            _inspectEnemy = null;
            _pathSel = 0;
            _lootDismissed = false;
            Render();
        }

        private void GoToCamp()
        {
            _inHub = true;
            _hubMsg = "";
            ClearRun();
            Render();
        }

        private void SellSelected()
        {
            if (!_selected.HasValue) return;
            var item = Board.GetItem(_run.board, _selected.Value);
            if (item == null) return;
            var def = ItemLevels.ForItem(item, GetDef);
            Commit(Run.SellItem(_run, _selected.Value, GetDef));
            _selected = null;
            _devMsg.text = $"Sold {def.Name} for {Run.SellPrice(def)} gold.";
            Render();
        }

        private void DevGrow(bool left)
        {
            var n = _run.Clone();
            n.board = Board.Grow(_run.board, left);
            Commit(n);
            Render();
        }

        private void DevRandomItem()
        {
            var id = Items.All[UnityEngine.Random.Range(0, Items.All.Length)].Id;
            var r = Board.AddAndMerge(_run.board, id, GetDef);
            if (r == null)
            {
                _devMsg.text = $"No space for {GetDef(id).Name}.";
                return;
            }
            var n = _run.Clone();
            n.board = r.State;
            Commit(n);
            _selected = r.Ref;
            Render();
        }
    }
}
