using System;
using System.Linq;
using GridBattle.Content;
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
        private Panels.HubSelection _hubSel = new Panels.HubSelection();
        private Button _benchSell;
        private ItemRef? _selected;
        private int _pathSel;
        private (FighterInput enemy, int index)? _inspectEnemy;
        private int? _shopInspect;
        private int? _lootInspect;
        private string _lootMsg = "";
        private string _shopMsg = "";
        private bool _inBattle;

        // layout
        private float _cell = 64, _miniCell = 54, _battleCell = 56;

        // elements
        private VisualElement _app, _overlay, _dragLayer;
        private VisualElement _boardScreen, _summaryScreen, _hubScreen;
        private Label _devMsg;
        private VisualElement _path, _details;
        /// <summary>The talent tree overlay is open (during a run), and which talent is selected in it.</summary>
        private bool _talentsOpen;
        private string _talentSel;
        /// <summary>The Unlocks overlay is open at camp, and which unlock is selected in it.</summary>
        private bool _unlocksOpen;
        private string _unlockSel;
        // Hover preview: the details panel showing a moused-over item, and the tile that put it there.
        private VisualElement _hoverTarget;
        private Tile _hoverTile;
        private Button _growLeft, _growRight;
        private VisualElement _gridZone, _benchZone, _devTools;
        private VisualElement _pcLeftContent, _pcCenter, _pcRightContent;
        private ScrollView _pcLeftScroll, _pcRightScroll;
        private VisualElement _pcRight, _pcRightFoot, _shopArea;
        private VisualElement _pcLeft, _pcLeftHead, _pcLeftFoot, _benchGold;
        private Label _goldAmount;
        private VisualElement _charInfo, _pcTop, _pcDock, _dockLeft, _dockRight;
        private MapView _mapView;
        /// <summary>Grid width before an automatic growth, until the new column has been animated in.</summary>
        private int? _growFrom;
        private const float GrowAnimSeconds = 1.3f;
        /// <summary>PC map: a later node clicked for its details (map index, choice); null shows the current pick.</summary>
        private (int step, int index)? _mapPeek;
        private BoardView _board;
        private BattleView _battle;

        // ---------------------------------------------------------------------------
        // Lifecycle
        // ---------------------------------------------------------------------------

        /// <summary>Off for now: always start on the landing screen. Turn on to resume a saved run.</summary>
        private const bool ResumeSavedRun = false;

        private void OnEnable()
        {
            Root = GetComponent<UIDocument>().rootVisualElement;
            Application.runInBackground = true; // keep playing when the window loses focus
            // Items and encounters come from the GameDatabase asset (edited in GridBattle ▸ Encounter Editor).
            if (!GameDatabase.ApplyIfPresent()) Debug.LogWarning("Grid Battle: no GameDatabase asset found, using built-in content.");
            Build();
            _meta = LoadMeta();
            // For now every session starts fresh on the landing screen; a run in progress is discarded.
            RunState saved = null;
            if (ResumeSavedRun) saved = LoadRun(); else ClearRun();
            _inHub = saved == null;
            _run = saved ?? Run.New(Seeds.Random(), Meta.RunSetup(_meta, Items.All));
            // A run that ended before its payout was saved (e.g. quit mid-replay) is settled on load.
            if (!_inHub && Run.IsOver(_run) && !_run.settled) Commit(_run);
            Render();
        }

        private void Update()
        {
            if (!_inBattle) return;
            _battle.Tick(Time.unscaledDeltaTime);
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame) _battle.TogglePause();
#endif
        }

        // The game keeps running when it loses focus (Run In Background is on); a real suspend pauses the fight.
        private void OnApplicationPause(bool paused)
        {
            if (paused && _inBattle) _battle.PauseIfPlaying();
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
                    var m = Meta.Migrate(JsonUtility.FromJson<MetaState>(raw));
                    if (m != null) return m;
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
                // Item sizes can change between versions: move anything that no longer fits rather than drop the run.
                if (r != null && r.board != null && r.board.grid != null && r.board.bench != null &&
                    !(GridMath.IsValid(r.board.grid, GetDef) && GridMath.IsValid(r.board.bench, GetDef)))
                {
                    var lost = Board.Repair(r.board, GetDef);
                    if (lost.Count > 0) Debug.LogWarning($"Grid Battle: no room for {string.Join(", ", lost)} after a size change");
                }
                if (r != null && r.version == Run.Version && r.board != null &&
                    GridMath.IsValid(r.board.grid, GetDef) && GridMath.IsValid(r.board.bench, GetDef) &&
                    // Content can change between sessions (data assets): drop saves that point at removed encounters.
                    r.map.All(st => st.choices.All(c => !c.HasEnemy || Enemies.All.Any(e => e.Id == c.enemyId))))
                    return Run.MigrateLegacyGrow(r);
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
            // Bank the run the moment it ends (before any replay), exactly once.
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

            var screens = El("screens");
            _app.Add(screens);

            // board screen
            _boardScreen = El("screen board-screen");
            var gridEl = El("container grid");
            var benchEl = El("container bench");
            // Gold sits in the bench header.
            _goldAmount = Lbl("0", "gold-amount");
            _benchGold = El("gold-box", El("gold-coin"), _goldAmount, Lbl("GOLD", "gold-label"));
            var benchLabel = El("row bench-head", Lbl("BENCH", "zone-label"), Lbl("  · INACTIVE", "zone-label"), El("spacer"), _benchGold);
            _gridZone = El("zone grid-zone", Lbl("CHARACTER", "zone-label"), gridEl);
            _charInfo = El("panel char-panel");
            // PC: the grid stays centred between two equal (empty) slots.
            // PC: one dock along the bottom with the character card, the grid and item details.
            _pcTop = El("pc-top");
            _dockLeft = El("pc-dock-side left");
            _dockRight = new ScrollView(ScrollViewMode.Vertical);
            _dockRight.AddToClassList("pc-dock-side");
            _dockRight.AddToClassList("right");
            _pcDock = El("pc-dock");
            // Sells the selected item (grid or bench). Disabled until something of yours is selected.
            _benchSell = new Button(SellSelected);
            _benchSell.AddToClassList("bench-sell");
            _benchZone = El("zone bench-zone", benchLabel, benchEl, _benchSell);
            _path = El("panel");
            _details = El("panel details");
            _details.userData = (Action)RenderDetails;
            Tile.Hovered = ShowHover;
            Tile.Unhovered = EndHover;
            Panels.TalentHovered = ShowTalentHover;
            Panels.TalentUnhovered = EndTalentHover;
            _devTools = BuildDevTools();
            _mapView = new MapView();

            // PC: bench and tools left, map over the character in the centre, details right.
            // Left column: tools scroll at the top; gold and the bench sit at the bottom.
            _pcLeft = El("pc-left");
            _pcLeftScroll = new ScrollView(ScrollViewMode.Vertical);
            _pcLeftScroll.AddToClassList("pc-left-top");
            _pcLeftContent = El("pc-col-content");
            _pcLeftScroll.Add(_pcLeftContent);
            // Left column: bench (with gold) pinned at the top, character card at the bottom.
            _pcLeftHead = El("pc-left-head");
            _pcLeftFoot = El("pc-left-foot");
            _pcLeft.Add(_pcLeftHead);
            _pcLeft.Add(_pcLeftScroll);
            _pcLeft.Add(_pcLeftFoot);
            _pcCenter = El("pc-center");
            // Right column: encounter info scrolls at the top; item details are pinned to the bottom.
            _pcRight = El("pc-right");
            _pcRightScroll = new ScrollView(ScrollViewMode.Vertical);
            _pcRightScroll.AddToClassList("pc-right-top");
            _pcRightContent = El("pc-col-content");
            _pcRightScroll.Add(_pcRightContent);
            _pcRightFoot = El("pc-right-foot");
            _pcRight.Add(_pcRightScroll);
            _pcRight.Add(_pcRightFoot);
            // The merchant takes over the map area on PC.
            _shopArea = El("shop-area");
            screens.Add(_boardScreen);
            ArrangePc();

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
                _lootInspect = null;
                Render();
            };
            _board.Selected += r =>
            {
                _selected = r;
                _inspectEnemy = null;
                _shopInspect = null;
                _lootInspect = null;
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
                Btn("+5 XP", null, () => { var n = _run.Clone(); n.xp += 5; Commit(n); Render(); }),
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

        private const float PcRightWidth = 380;

        /// <summary>Put the shared pieces into the layout: map in the centre, bench left, details right, and the
        /// character grid in the bottom dock.</summary>
        private void ArrangePc()
        {
            _boardScreen.Clear();
            _boardScreen.AddToClassList("pc");
            _pcLeftHead.Add(_benchZone);
            _pcCenter.Add(_mapView.Root);
            _pcCenter.Add(_shopArea);
            foreach (var e in new[] { _path, _devTools }) _pcRightContent.Add(e);
            _pcTop.Add(_pcLeft);
            _pcTop.Add(_pcCenter);
            _pcTop.Add(_pcRight);
            _dockLeft.Add(_charInfo);
            _dockRight.Add(_details);
            _pcDock.Add(_dockLeft);
            _pcDock.Add(_gridZone);
            _pcDock.Add(_dockRight);
            _boardScreen.Add(_pcTop);
            _boardScreen.Add(_pcDock);
            _pcRight.style.width = PcRightWidth;
            _dockRight.style.width = PcRightWidth;
        }

        private void UpdateLayout()
        {
            if (MeasureLayout() && !_inBattle) Render();
        }

        /// <summary>Fit the cell sizes and columns to the window and the run's grid and bench. True if a cell size changed.</summary>
        private bool MeasureLayout()
        {
            var content = _app.contentRect;
            float w = content.width, h = content.height;
            if (float.IsNaN(w) || w <= 0 || h <= 0) return false;
            int benchW = Math.Max(_run?.board.bench.width ?? Run.BenchWidth, Run.BenchWidth);
            // The right column is fixed; the left one is as wide as the bench. The bottom dock (character grid)
            // takes at most ~36% of the height, so the map and encounter above keep most of the screen.
            float cell = Mathf.Min(76, (h * 0.36f - 52) / Board.GridHeight, (w - PcRightWidth - 96) / (Board.MaxGridWidth + benchW));
            cell = Mathf.Max(30, Mathf.Floor(cell));
            // Battle: the player's grid fills the left ~40% of the screen, beside the 3D stage.
            float battleCell = Mathf.Max(36, Mathf.Floor(Mathf.Min(96, (w * 0.4f - 64) / Math.Max(6, _run?.board.grid.width ?? 0), h * 0.5f / Board.GridHeight)));
            // Previews use the same tile treatment as the board, so they need a similar cell size.
            float mini = Mathf.Max(48, Mathf.Floor(Mathf.Min(56, cell * 0.85f)));
            bool changed = Math.Abs(cell - _cell) > 0.5f || Math.Abs(battleCell - _battleCell) > 0.5f;
            _pcLeft.style.width = benchW * cell + 40;
            _dockLeft.style.width = benchW * cell + 40;
            // The dock is exactly as tall as the character grid (plus its label): item details and the
            // character card scroll or clip inside it instead of pushing the map up.
            _pcDock.style.height = Board.GridHeight * cell + 52;
            _cell = cell;
            _battleCell = battleCell;
            _miniCell = mini;
            return changed;
        }

        // ---------------------------------------------------------------------------
        // Rendering
        // ---------------------------------------------------------------------------

        private enum ScreenId { Board, Battle, Summary, Hub }

        private void ShowScreen(ScreenId s)
        {
            Show(_boardScreen, s == ScreenId.Board);
            Show(_battle.Root, s == ScreenId.Battle);
            // The battle's 3D stage shows through the UI.
            _app.EnableInClassList("in-battle", s == ScreenId.Battle);
            Show(_summaryScreen, s == ScreenId.Summary);
            Show(_hubScreen, s == ScreenId.Hub);
        }

        private void RenderGold()
        {
            _goldAmount.text = _run.gold.ToString();
            UpdateBenchSell();
        }

        /// <summary>Rebuild the UI from the current state.</summary>
        public void Render()
        {
            if (_run == null) return;
            MeasureLayout(); // a new run can have a bigger bench
            RenderGold();
            if (_inHub)
            {
                Panels.HideOverlay(_overlay);
                Panels.Hub(_hubScreen, _meta, _hubMsg, GetDef, _hubSel, new Panels.HubHandlers
                {
                    OpenUnlocks = () => { _unlocksOpen = true; _unlockSel = null; _hubMsg = ""; Render(); },
                    StartAdventure = StartNewRun,
                    MakeBoard = MakeHubBoard,
                    ResetProgress = ResetProgress,
                });
                if (_unlocksOpen)
                    UnlockPanel.Show(_overlay, _meta, _unlockSel, GetDef, new UnlockPanel.Handlers
                    {
                        Select = id => { _unlockSel = id; Render(); },
                        Buy = id => ApplyMeta(Meta.BuyUnlock(_meta, id)),
                        Close = () => { _unlocksOpen = false; Render(); },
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
            if (_growFrom.HasValue && !_inBattle)
            {
                AnimateGrowth(_growFrom.Value);
                _growFrom = null;
            }
            Panels.CharacterInfo(_charInfo, _run, GetDef, OpenTalents);
            RenderDetails();


            var pathHandlers = new Panels.PathHandlers
            {
                Select = i => { _pathSel = i; _mapPeek = null; _inspectEnemy = null; Render(); },
                Go = Go,
                InspectEnemyItem = (enemy, i) => { _inspectEnemy = (enemy, i); _selected = null; _shopInspect = null; Render(); },
            };
            int currentStep = (_run.act - 1) * Run.StepsPerAct + _run.step;
            if (_pathSel < 0 || !Run.CanReach(_run, _pathSel)) _pathSel = Run.FirstReachable(_run);
            var mapSel = _mapPeek ?? (currentStep, _pathSel);
            _mapView.Render(_run, mapSel.step, mapSel.index, (s, i) =>
                {
                    if (s == currentStep) { _pathSel = i; _mapPeek = null; }
                    else _mapPeek = (s, i);
                    _inspectEnemy = null;
                    Render();
                });

            bool looting = _run.phase == RunPhase.Loot && _run.loot.Count > 0;
            // PC: the shop and the reward choice take the map's place (where the enemy grid was in the fight).
            bool pcCenter = _run.phase == RunPhase.Shop || looting;
            Show(_mapView.Root, !pcCenter);
            Show(_shopArea, pcCenter);
            if (_run.phase == RunPhase.Shop) RenderShop();
            else
            {
                if (!looting) { _lootInspect = null; _lootMsg = ""; }
                else if (_lootInspect >= _run.loot.Count) _lootInspect = null;
                if (looting) Panels.LootInline(_shopArea, _run, GetDef, _cell, _lootInspect, _lootMsg, LootHandlers());
                // While choosing the reward, show the fight just won; otherwise the selected map node.
                if (!(looting && Panels.Defeated(_path, _run, GetDef, _miniCell, pathHandlers)))
                    Panels.Encounter(_path, _run, mapSel.step, mapSel.index, GetDef, _miniCell, pathHandlers);
            }

            Panels.HideOverlay(_overlay);
            if (_talentsOpen)
                TalentPanel.Show(_overlay, _run, _talentSel, GetDef, new TalentPanel.Handlers
                {
                    Select = id => { _talentSel = id; Render(); },
                    Learn = id => { Commit(Run.LearnTalent(_run, id)); _talentSel = id; Render(); },
                    Close = () => { _talentsOpen = false; Render(); },
                });
            bool canGrow = Board.CanGrow(_run.board);
            _growLeft.SetEnabled(canGrow);
            _growRight.SetEnabled(canGrow);
        }

        /// <summary>Mousing over an item shows its details until the pointer leaves; the selected item's own tile is left alone.</summary>
        private void ShowHover(Tile t)
        {
            if (_inBattle || t.Root.ClassListContains("selected")) return;
            var target = _inHub ? _hubScreen.Q(className: "hub-details") : _details;
            if (target == null || target.panel == null || !(target.userData is Action)) return;
            Panels.ItemDetails(target, t.Def, t.Preview, null, t.Level);
            target.AddToClassList("hover-preview");
            _hoverTarget = target;
            _hoverTile = t;
        }

        /// <summary>Mousing over a talent square shows it in the details panel until the pointer leaves.</summary>
        private void ShowTalentHover(string id)
        {
            if (_inBattle || _inHub || _details == null || !(_details.userData is Action)) return;
            Panels.TalentDetails(_details, id, _run, GetDef);
            _details.AddToClassList("hover-preview");
            _talentHover = true;
        }

        private void EndTalentHover()
        {
            if (!_talentHover) return;
            _talentHover = false;
            _details.RemoveFromClassList("hover-preview");
            if (_details.userData is Action restore) restore();
        }

        private bool _talentHover;

        private void EndHover(Tile t)
        {
            if (t != _hoverTile || _hoverTarget == null) return;
            var target = _hoverTarget;
            _hoverTarget = null;
            _hoverTile = null;
            target.RemoveFromClassList("hover-preview");
            if (target.userData is Action restore) restore();
        }

        private void OpenTalents(string id)
        {
            if (_inBattle || _run == null || Run.IsOver(_run)) return;
            _talentsOpen = true;
            _talentSel = id;
            Render();
        }

        private void RenderDetails()
        {
            _details.RemoveFromClassList("hover-preview");
            var shopItem = _shopInspect.HasValue && _run.HasShop && _shopInspect.Value < _run.shop.items.Count ? _run.shop.items[_shopInspect.Value] : null;
            if (shopItem != null)
            {
                Panels.ItemDetails(_details, GetDef(shopItem.defId), null, $"Merchant's stock · {shopItem.price} gold");
                return;
            }
            if (_lootInspect.HasValue && _run.phase == RunPhase.Loot && _lootInspect.Value < _run.loot.Count)
            {
                int li = _lootInspect.Value;
                var o = _run.loot[li];
                bool merges = Visuals.WouldMerge(_run.board, o.defId);
                var take = Btn(merges ? "Take ^^" : "Take", "primary d-take", () => TakeLoot(li));
                string note = (o.IsDrop ? $"Reward · dropped by {o.droppedBy}" : o.HasNote ? $"Reward · {o.note}" : "Reward")
                    + (merges ? " · merges with yours into Level 2" : "");
                Panels.ItemDetails(_details, GetDef(o.defId), null, note, 1, take);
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
            var levelled = ItemLevels.ForItem(item, GetDef);
            // Square Sell button beside the name, with the sale value underneath.
            var sell = new Button(SellSelected);
            sell.AddToClassList("sell-btn");
            sell.Add(Lbl("Sell", "sell-word"));
            sell.Add(Lbl($"+{Run.SellPrice(levelled)} g", "sell-value"));
            Panels.ItemDetails(_details, levelled, preview, onGrid ? null : "On the bench: inactive in combat.", item.Level, sell);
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
            var handlers = new Panels.ShopHandlers
            {
                Inspect = i => { _shopInspect = i; _selected = null; _inspectEnemy = null; Render(); },
                BuyItem = i => Attempt(Run.BuyItem(_run, i, GetDef), ok => { Commit(ok.Run); _selected = ok.Ref; _shopInspect = null; }),
                Heal = () => Attempt(Run.BuyHeal(_run, GetDef), ok => Commit(ok.Run)),
                Leave = () => { Commit(Run.LeaveShop(_run)); _shopInspect = null; _shopMsg = ""; Render(); },
            };
            Panels.ShopPc(_shopArea, _path, _run, _shopInspect, _shopMsg, GetDef, _miniCell, handlers);
        }

        private void TakeLoot(int i) => FinishTakeLoot(i, Run.TakeLoot(_run, i, GetDef));

        private void FinishTakeLoot(int i, (RunState run, ItemRef where)? t)
        {
            if (t == null)
            {
                _lootInspect = i;
                _lootMsg = "No room for that. Rearrange or sell something first.";
                Render();
                return;
            }
            Commit(t.Value.run);
            _selected = t.Value.where;
            _inspectEnemy = null;
            _lootInspect = null;
            _lootMsg = "";
            Render();
        }

        private Panels.LootHandlers LootHandlers() => new Panels.LootHandlers
        {
            Inspect = i => { _lootInspect = i; _lootMsg = ""; _selected = null; _inspectEnemy = null; _shopInspect = null; Render(); },
            Take = TakeLoot,
            Reroll = () => { Commit(Run.RerollLoot(_run, GetDef, Run.Pool(_run, Items.All))); _lootInspect = null; _lootMsg = ""; Render(); },
            Pass = () => { Commit(Run.PassLoot(_run)); _lootInspect = null; _lootMsg = ""; Render(); },
            Dragger = i => new RewardDragger(_board, _run.loot[i].defId,
                () => { _lootInspect = i; _lootMsg = ""; _selected = null; _inspectEnemy = null; _shopInspect = null; Render(); },
                (c, x, y) => FinishTakeLoot(i, Run.TakeLootAt(_run, i, c, x, y, GetDef))),
        };

        // ---------------------------------------------------------------------------
        // Actions
        // ---------------------------------------------------------------------------

        /// <summary>Landing-screen board: the starting grid and backpack, with drag and drop between them.</summary>
        private BoardView MakeHubBoard(VisualElement startEl, VisualElement packEl)
        {
            var view = new BoardView(startEl, packEl, _dragLayer, GetDef) { Move = Meta.TryMove };
            var layout = Meta.Layout(_meta, GetDef);
            if (_hubSel.Owned.HasValue && Board.GetItem(layout, _hubSel.Owned.Value) == null) _hubSel = new Panels.HubSelection();
            view.Moved += result =>
            {
                _hubSel = new Panels.HubSelection { Owned = result.Ref };
                ApplyMeta(Meta.SetLayout(_meta, result.State));
            };
            view.Selected += r =>
            {
                _hubSel = new Panels.HubSelection { Owned = r };
                _hubMsg = "";
                Render();
            };
            view.Render(layout, _hubSel.Owned, Panels.HubCell);
            return view;
        }

        /// <summary>Start over: a fresh profile and no saved run.</summary>
        private void ResetProgress()
        {
            _meta = Meta.New();
            SaveMeta();
            ClearRun();
            _hubSel = new Panels.HubSelection();
            _hubMsg = "Progress reset.";
            Render();
        }

        private void ApplyMeta(MetaState meta)
        {
            _hubMsg = "";
            _meta = meta;
            SaveMeta();
            Render();
        }

        private void Go(MapNode node)
        {
            if (_run.phase != RunPhase.Map || !Run.CanReach(_run, node)) return;
            _pathSel = -1; // picked after the move: the first reachable node
            _mapPeek = null;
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
                Commit(Run.Rest(_run, GetDef, node));
                _devMsg.text = $"Rested: +{_run.hp - before} HP.";
                Render();
                return;
            }
            // Resolve and save first: quitting mid-animation can't undo the outcome.
            var r = Run.ResolveFight(_run, node, GetDef, Run.Pool(_run, Items.All));
            Commit(r.Run);
            Panels.HideOverlay(_overlay);
            _inBattle = true;
            _talentsOpen = false;
            ShowScreen(ScreenId.Battle);
            int widthBefore = _run.board.grid.width - (r.Grew ? 1 : 0);
            UpdateLayout(); // the grid may have widened since the last resize
            _battle.Play(r.Result, new[] { r.Player, r.Enemy }, _battleCell, () =>
            {
                _inBattle = false;
                if (r.Grew)
                {
                    _growFrom = widthBefore;
                }
                Render();
            });
        }

        public void StartNewRun() => StartNewRun(Adventures.Inferno);

        public void StartNewRun(string adventure)
        {
            if (!Meta.IsAdventureOpen(_meta, adventure)) return;
            _inHub = false;
            _unlocksOpen = false;
            Commit(Run.New(Seeds.Random(), Meta.RunSetup(_meta, Items.All, adventure)));
            _selected = null;
            _inspectEnemy = null;
            _pathSel = -1; // picked after the move: the first reachable node
            _mapPeek = null;
            Render();
        }

        private void GoToCamp()
        {
            _inHub = true;
            _hubMsg = "";
            // Camp opens fresh after a run: nothing in the details panel, overlays closed.
            _hubSel = new Panels.HubSelection();
            _unlocksOpen = false;
            _talentsOpen = false;
            _talentSel = null;
            ClearRun();
            Render();
        }

        /// <summary>The new column's cells pop in one by one, with a "+1 column" toast over the grid.</summary>
        private void AnimateGrowth(int oldWidth)
        {
            var grid = _board.ContainerEl(ContainerId.Grid);
            float edge = oldWidth * _cell - 0.5f;
            int n = 0;
            foreach (var child in grid.Children())
            {
                if (!child.ClassListContains("cell") || child.style.left.value.value < edge) continue;
                var cell = child;
                cell.AddToClassList("cell-new");
                cell.style.opacity = 0;
                cell.style.scale = new Scale(new Vector2(0.3f, 0.3f));
                int delay = 250 + 140 * n++;
                cell.schedule.Execute(() =>
                    cell.experimental.animation.Start(0f, 1f, 420, (e, v) =>
                    {
                        e.style.opacity = Mathf.Clamp01(v * 1.5f);
                        float s = Mathf.LerpUnclamped(0.3f, 1f, v);
                        e.style.scale = new Scale(new Vector2(s, s));
                    }).Ease(UnityEngine.UIElements.Experimental.Easing.OutBack)).StartingIn(delay);
            }

            var toast = Lbl($"+1 column · +{Run.GrowthMaxHp} Max HP", "grow-toast");
            toast.pickingMode = PickingMode.Ignore;
            _gridZone.Add(toast);
            toast.experimental.animation.Start(0f, 1f, (int)(GrowAnimSeconds * 1000), (e, v) =>
            {
                e.style.opacity = v < 0.15f ? v / 0.15f : v > 0.75f ? (1 - v) / 0.25f : 1f;
                e.style.translate = new Translate(Length.Percent(-50), -18f * v);
            }).OnCompleted(() => toast.RemoveFromHierarchy());
        }

        private void UpdateBenchSell()
        {
            var item = _selected.HasValue && !Run.IsOver(_run) ? Board.GetItem(_run.board, _selected.Value) : null;
            if (item == null)
            {
                _benchSell.text = "Sell: select an item";
                _benchSell.SetEnabled(false);
                return;
            }
            var def = ItemLevels.ForItem(item, GetDef);
            _benchSell.text = $"Sell {def.Name}  ·  +{Run.SellPrice(def)} g";
            _benchSell.SetEnabled(true);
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
