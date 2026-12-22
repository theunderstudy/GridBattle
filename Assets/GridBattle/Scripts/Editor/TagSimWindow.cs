using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using GridBattle.Content;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace GridBattle.EditorTools
{
    /// <summary>
    /// Tag Sim (design note 25): plays the adventure with <see cref="TagBot"/> for every set of three tags, a few fixed
    /// seeds each, and shows how far each set gets. Pick a set to see its runs, a run to see its steps and grid.
    /// </summary>
    public class TagSimWindow : EditorWindow
    {
        [Serializable]
        private class SetResult
        {
            public Tag[] tags;
            public List<BotRun> runs = new List<BotRun>();
            public int Wins => runs.Count(r => r.Won);
            public float AvgSteps => runs.Count == 0 ? 0 : (float)runs.Average(r => r.StepsCleared);
            public int BestSteps => runs.Count == 0 ? 0 : runs.Max(r => r.StepsCleared);
            public float AvgFights => runs.Count == 0 ? 0 : (float)runs.Average(r => r.FightsWon);
            public float AvgMatching => runs.Count == 0 ? 0 : (float)runs.Average(r => r.MatchingItems);
            public string CommonDeath => runs.Where(r => !r.Won).GroupBy(r => r.DiedAt).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "";
            public float Rank => Wins * 1000 + AvgSteps;
        }

        private enum SortKey { Rank, Tags, Wins, Avg, Best, Fights, Matching }

        [SerializeField] private int _seeds = 12;
        [SerializeField] private int _firstSeed = 1;
        [SerializeField] private string _adventure = Adventures.Inferno;
        [SerializeField] private bool _allUnlocks;
        [SerializeField] private List<Tag> _excluded = new List<Tag>();
        [SerializeField] private List<SetResult> _results = new List<SetResult>();
        [SerializeField] private SortKey _sort = SortKey.Rank;
        [SerializeField] private bool _sortAsc;
        [SerializeField] private int _set = -1, _run = -1, _step = -1;
        [SerializeField] private List<Tag> _filter = new List<Tag>();
        [SerializeField] private float _lastSeconds;

        // Running
        private Queue<(int set, uint seed)> _queue;
        private int _total;
        private Stopwatch _clock;

        // UI
        private VisualElement _tagToggles, _byTag, _detail;
        private ListView _sets, _runs;
        private Label _status, _filterLabel, _runsHead;
        private ProgressBar _progress;
        private Button _runButton, _stopButton;
        private readonly List<int> _shown = new List<int>();

        private static readonly Color Dim = new Color(.6f, .6f, .6f), Good = new Color(.45f, .8f, .45f), Bad = new Color(.9f, .45f, .4f),
            Bar = new Color(.35f, .55f, .85f), BarBack = new Color(1, 1, 1, .06f), Row = new Color(1, 1, 1, .03f);

        [MenuItem("GridBattle/Tag Sim %#t")]
        public static void Open() => GetWindow<TagSimWindow>("Tag Sim");

        private static int TotalSteps => Run.Acts * Run.StepsPerAct;

        private static List<Tag> UsedTags()
        {
            GameDatabase.ApplyIfPresent();
            return Items.All.SelectMany(d => d.Tags ?? new Tag[0]).Distinct().OrderBy(t => (int)t).ToList();
        }

        private void OnDisable() => Stop();

        // =====================================================================
        // Layout
        // =====================================================================

        public void CreateGUI()
        {
            var root = rootVisualElement;
            root.style.paddingLeft = root.style.paddingRight = 6;
            root.style.paddingTop = 4;

            // ---- toolbar ----
            var bar = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, flexWrap = Wrap.Wrap } };
            var seeds = new IntegerField("Seeds per set") { value = _seeds, style = { width = 140 } };
            seeds.labelElement.style.minWidth = 85;
            seeds.RegisterValueChangedCallback(e => { _seeds = Mathf.Clamp(e.newValue, 1, 50); seeds.SetValueWithoutNotify(_seeds); UpdateStatus(); });
            var first = new IntegerField("First seed") { value = _firstSeed, style = { width = 120 } };
            first.labelElement.style.minWidth = 65;
            first.RegisterValueChangedCallback(e => { _firstSeed = Mathf.Max(1, e.newValue); first.SetValueWithoutNotify(_firstSeed); });
            var names = Adventures.All.Select(a => a.ActNames[0]).ToList();
            var act = new DropdownField(names, Mathf.Max(0, Array.FindIndex(Adventures.All, a => a.Id == _adventure))) { tooltip = "Which adventure the bot plays", style = { width = 80 } };
            act.RegisterValueChangedCallback(e => _adventure = Adventures.All[names.IndexOf(e.newValue)].Id);
            var unlocks = new Toggle("All unlocks") { value = _allUnlocks, tooltip = "Start runs from a profile that has bought everything at camp: 3 grid slots, bonus XP and the powerful items", style = { marginLeft = 6, marginRight = 6 } };
            unlocks.labelElement.style.minWidth = 0;
            unlocks.RegisterValueChangedCallback(e => _allUnlocks = e.newValue);
            _runButton = new Button(StartAll) { text = "Run all sets" };
            _stopButton = new Button(Stop) { text = "Stop" };
            var csv = new Button(CopyCsv) { text = "Copy CSV" };
            _progress = new ProgressBar { style = { flexGrow = 1, minWidth = 120, marginLeft = 6 } };
            _status = new Label { style = { marginLeft = 6, color = Dim } };
            bar.Add(seeds); bar.Add(first); bar.Add(act); bar.Add(unlocks); bar.Add(_runButton); bar.Add(_stopButton); bar.Add(csv); bar.Add(_progress);
            root.Add(bar);
            root.Add(_status);

            root.Add(Heading("TAGS IN PLAY", "Untick tags to leave them out of the sets. The bot ranks items by how many of its three tags they have, then level, then rarity."));
            _tagToggles = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap, marginBottom = 4 } };
            root.Add(_tagToggles);
            BuildTagToggles();

            // ---- body ----
            var split = new TwoPaneSplitView(0, 620, TwoPaneSplitViewOrientation.Horizontal) { style = { flexGrow = 1 } };
            root.Add(split);

            var left = new VisualElement { style = { flexGrow = 1, paddingRight = 4 } };
            left.Add(Heading("BY TAG", "Average steps cleared by the sets that include each tag. Click tags to show only sets with them."));
            _byTag = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            left.Add(_byTag);
            _filterLabel = new Label { style = { color = Dim, marginTop = 2 } };
            left.Add(_filterLabel);
            left.Add(Heading("TAG SETS", null));
            left.Add(SetHeader());
            _sets = new ListView { fixedItemHeight = 22, selectionType = SelectionType.Single, style = { flexGrow = 1 }, itemsSource = _shown };
            _sets.makeItem = MakeSetRow;
            _sets.bindItem = BindSetRow;
            _sets.selectionChanged += _ => { if (_sets.selectedIndex >= 0 && _sets.selectedIndex < _shown.Count) SelectSet(_shown[_sets.selectedIndex]); };
            left.Add(_sets);
            split.Add(left);

            var right = new TwoPaneSplitView(0, 190, TwoPaneSplitViewOrientation.Vertical);
            var runsPane = new VisualElement { style = { paddingLeft = 6 } };
            _runsHead = new Label { style = { unityFontStyleAndWeight = FontStyle.Bold, marginTop = 6, marginBottom = 2 } };
            runsPane.Add(_runsHead);
            _runs = new ListView { fixedItemHeight = 22, selectionType = SelectionType.Single, style = { flexGrow = 1 } };
            _runs.makeItem = MakeRunRow;
            _runs.bindItem = BindRunRow;
            _runs.selectionChanged += _ => { _run = _runs.selectedIndex; _step = -1; ShowDetail(); };
            runsPane.Add(_runs);
            right.Add(runsPane);
            var detailScroll = new ScrollView { style = { paddingLeft = 6, paddingTop = 4 } };
            _detail = detailScroll.contentContainer;
            right.Add(detailScroll);
            split.Add(right);

            Refresh();
        }

        private static VisualElement Heading(string text, string hint)
        {
            var box = new VisualElement { style = { marginTop = 8, marginBottom = 3 } };
            box.Add(new Label(text) { style = { unityFontStyleAndWeight = FontStyle.Bold, color = new Color(.75f, .75f, .75f) } });
            if (!string.IsNullOrEmpty(hint)) box.Add(new Label(hint) { style = { color = Dim, whiteSpace = WhiteSpace.Normal, fontSize = 11 } });
            return box;
        }

        private void BuildTagToggles()
        {
            _tagToggles.Clear();
            foreach (var t in UsedTags())
            {
                var tag = t;
                var tg = new Toggle(t.ToString()) { value = !_excluded.Contains(t), style = { marginRight = 10 } };
                tg.labelElement.style.minWidth = 0;
                tg.labelElement.style.color = TagColor(t);
                tg.RegisterValueChangedCallback(e => { if (e.newValue) _excluded.Remove(tag); else if (!_excluded.Contains(tag)) _excluded.Add(tag); UpdateStatus(); });
                _tagToggles.Add(tg);
            }
        }

        // =====================================================================
        // Running
        // =====================================================================

        private List<Tag> IncludedTags() => UsedTags().Where(t => !_excluded.Contains(t)).ToList();

        private void StartAll()
        {
            var tags = IncludedTags();
            if (tags.Count < 3) { EditorUtility.DisplayDialog("Tag Sim", "Tick at least 3 tags.", "OK"); return; }
            Stop();
            GameDatabase.ApplyIfPresent();
            _results = TagBot.Triples(tags).Select(t => new SetResult { tags = t }).ToList();
            _queue = new Queue<(int, uint)>();
            for (int s = 0; s < _results.Count; s++)
                for (int k = 0; k < _seeds; k++)
                    _queue.Enqueue((s, (uint)(_firstSeed + k)));
            _total = _queue.Count;
            _setup = SetupFor(_adventure, _allUnlocks);
            _set = _run = _step = -1;
            _filter.Clear();
            _clock = Stopwatch.StartNew();
            EditorApplication.update += Tick;
            Refresh();
        }

        private void Stop()
        {
            EditorApplication.update -= Tick;
            if (_queue != null && _clock != null) _lastSeconds = (float)_clock.Elapsed.TotalSeconds;
            _queue = null;
            if (_runButton != null) Refresh();
        }

        private bool Running => _queue != null;

        private RunSetup _setup;

        /// <summary>What a run takes from the camp: a new profile, or one that has bought every unlock.</summary>
        private static RunSetup SetupFor(string adventure, bool allUnlocks)
        {
            var meta = Meta.New();
            if (allUnlocks) meta.unlocks = MetaData.Unlocks.SelectMany(u => Enumerable.Repeat(u.Id, u.Max)).ToList();
            return Meta.RunSetup(meta, Items.All, adventure);
        }

        private void Tick()
        {
            if (_queue == null) { EditorApplication.update -= Tick; return; }
            var budget = Stopwatch.StartNew();
            var all = Items.All;
            while (_queue.Count > 0 && budget.ElapsedMilliseconds < 60)
            {
                var (set, seed) = _queue.Dequeue();
                var tags = _results[set].tags;
                BotRun r;
                try { r = TagBot.Play(seed, tags, Items.Lookup, all, _setup); }
                catch (Exception e) { r = new BotRun { Tags = tags, Seed = seed, DiedAt = "Error: " + e.Message }; UnityEngine.Debug.LogException(e); }
                _results[set].runs.Add(r);
            }
            if (_queue.Count == 0) { Stop(); return; }
            _progress.value = 100f * (_total - _queue.Count) / _total;
            _progress.title = $"{_total - _queue.Count} / {_total} runs";
            if (Time.realtimeSinceStartup % 1f < 0.1f) RefreshTable();
        }

        // =====================================================================
        // Views
        // =====================================================================

        private void Refresh()
        {
            UpdateStatus();
            RefreshTable();
            ShowRuns();
        }

        private void UpdateStatus()
        {
            if (_status == null) return;
            int n = IncludedTags().Count;
            int sets = n * (n - 1) * (n - 2) / 6;
            _runButton.SetEnabled(!Running);
            _stopButton.SetEnabled(Running);
            if (Running) _status.text = $"Running {_results.Count} sets × {_seeds} seeds…";
            else if (_results.Count > 0)
            {
                int runs = _results.Sum(r => r.runs.Count);
                int wins = _results.Sum(r => r.Wins);
                _status.text = $"{_results.Count} sets, {runs} runs, {wins} wins ({(runs == 0 ? 0 : 100f * wins / runs):0.#}%). Took {_lastSeconds:0.#}s. " +
                               $"Next run: {sets} sets × {_seeds} seeds = {sets * _seeds} runs.";
                _progress.value = 100; _progress.title = "Done";
            }
            else
            {
                _status.text = $"{n} tags → {sets} sets × {_seeds} seeds = {sets * _seeds} runs. Seeds {_firstSeed}–{_firstSeed + _seeds - 1}, same for every set.";
                _progress.value = 0; _progress.title = "";
            }
        }

        private void RefreshTable()
        {
            if (_sets == null) return;
            // By tag
            _byTag.Clear();
            var done = _results.Where(r => r.runs.Count > 0).ToList();
            var tagStats = done.SelectMany(r => r.tags.Select(t => (t, r))).GroupBy(x => x.t)
                .Select(g => (tag: g.Key, avg: g.Average(x => x.r.AvgSteps), wins: g.Sum(x => x.r.Wins)))
                .OrderByDescending(x => x.wins).ThenByDescending(x => x.avg).ToList();
            foreach (var s in tagStats)
            {
                var tag = s.tag;
                bool on = _filter.Contains(tag);
                var cell = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, width = 196, height = 18, marginRight = 6, marginBottom = 2,
                    backgroundColor = on ? new Color(1, 1, 1, .12f) : Color.clear, borderTopLeftRadius = 3, borderTopRightRadius = 3, borderBottomLeftRadius = 3, borderBottomRightRadius = 3 } };
                cell.Add(new Label(tag.ToString()) { style = { width = 66, color = TagColor(tag), unityFontStyleAndWeight = on ? FontStyle.Bold : FontStyle.Normal } });
                cell.Add(ProgressBarEl(s.avg / TotalSteps, 80, TagColor(tag)));
                cell.Add(new Label($"{s.avg:0.0}" + (s.wins > 0 ? $"  {s.wins}W" : "")) { style = { marginLeft = 4, color = s.wins > 0 ? Good : Dim, fontSize = 11 } });
                cell.RegisterCallback<ClickEvent>(_ => { if (_filter.Contains(tag)) _filter.Remove(tag); else _filter.Add(tag); RefreshTable(); });
                cell.tooltip = $"{tag}: sets with it clear {s.avg:0.0} of {TotalSteps} steps on average; {s.wins} wins.";
                _byTag.Add(cell);
            }
            _filterLabel.text = _filter.Count == 0 ? "" : $"Showing sets with {string.Join(" + ", _filter)}. Click a tag again to clear it.";

            // Sets
            _shown.Clear();
            var idx = Enumerable.Range(0, _results.Count).Where(i => _filter.All(t => _results[i].tags.Contains(t)));
            Func<int, IComparable> key = _sort switch
            {
                SortKey.Tags => i => string.Join(",", _results[i].tags),
                SortKey.Wins => i => _results[i].Wins * 1000f + _results[i].AvgSteps,
                SortKey.Avg => i => _results[i].AvgSteps,
                SortKey.Best => i => _results[i].BestSteps * 1000f + _results[i].AvgSteps,
                SortKey.Fights => i => _results[i].AvgFights,
                SortKey.Matching => i => _results[i].AvgMatching,
                _ => i => _results[i].Rank,
            };
            _shown.AddRange(_sortAsc ? idx.OrderBy(key) : idx.OrderByDescending(key));
            _sets.itemsSource = _shown;
            _sets.Rebuild();
            int sel = _shown.IndexOf(_set);
            _sets.SetSelectionWithoutNotify(sel >= 0 ? new[] { sel } : new int[0]);
            UpdateStatus();
        }

        // ---- set table ----

        private static readonly (string title, float width, SortKey key, string tip)[] SetColumns =
        {
            ("#", 34, SortKey.Rank, "Rank: wins first, then average steps cleared"),
            ("Tags", 230, SortKey.Tags, "The bot's three tags"),
            ("Wins", 46, SortKey.Wins, "Runs that beat Lucifer"),
            ("Avg steps", 120, SortKey.Avg, "Average map steps cleared"),
            ("Best", 40, SortKey.Best, "Most steps cleared in one run"),
            ("Fights", 46, SortKey.Fights, "Average fights won"),
            ("Tag items", 62, SortKey.Matching, "Average grid items with at least one of the tags at the end"),
        };

        private VisualElement SetHeader()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, height = 20, borderBottomWidth = 1, borderBottomColor = new Color(1, 1, 1, .15f) } };
            foreach (var c in SetColumns)
            {
                var col = c;
                string arrow = _sort == col.key ? (_sortAsc ? " ▲" : " ▼") : "";
                var b = new Label(col.title + arrow) { tooltip = col.tip, style = { width = col.width, unityFontStyleAndWeight = FontStyle.Bold, color = new Color(.8f, .8f, .8f), unityTextAlign = TextAnchor.MiddleLeft } };
                b.RegisterCallback<ClickEvent>(_ =>
                {
                    if (_sort == col.key) _sortAsc = !_sortAsc; else { _sort = col.key; _sortAsc = col.key == SortKey.Tags; }
                    var parent = row.parent; int at = parent.IndexOf(row);
                    parent.RemoveAt(at); parent.Insert(at, SetHeader());
                    RefreshTable();
                });
                row.Add(b);
            }
            row.Add(new Label("Most deaths at") { tooltip = "The step where this set's runs died most often", style = { unityFontStyleAndWeight = FontStyle.Bold, color = new Color(.8f, .8f, .8f), flexGrow = 1, unityTextAlign = TextAnchor.MiddleLeft } });
            return row;
        }

        private VisualElement MakeSetRow()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, height = 22 } };
            row.Add(new Label { style = { width = SetColumns[0].width, color = Dim } });
            var chips = new VisualElement { style = { width = SetColumns[1].width, flexDirection = FlexDirection.Row } };
            for (int i = 0; i < 3; i++) chips.Add(Chip());
            row.Add(chips);
            row.Add(new Label { style = { width = SetColumns[2].width } });
            var avg = new VisualElement { style = { width = SetColumns[3].width, flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            avg.Add(ProgressBarEl(0, 70, Bar));
            avg.Add(new Label { style = { marginLeft = 4 } });
            row.Add(avg);
            for (int i = 4; i < SetColumns.Length; i++) row.Add(new Label { style = { width = SetColumns[i].width } });
            row.Add(new Label { style = { flexGrow = 1, color = Dim, overflow = Overflow.Hidden } });
            return row;
        }

        private void BindSetRow(VisualElement row, int i)
        {
            var r = _results[_shown[i]];
            row.style.backgroundColor = i % 2 == 0 ? Row : Color.clear;
            int rank = _results.Count(o => o.Rank > r.Rank) + 1;
            ((Label)row[0]).text = rank.ToString();
            for (int k = 0; k < 3; k++) SetChip((Label)row[1][k], r.tags[k]);
            var wins = (Label)row[2];
            wins.text = r.runs.Count == 0 ? "…" : $"{r.Wins}/{r.runs.Count}";
            wins.style.color = r.Wins > 0 ? Good : Dim;
            SetBar(row[3][0], r.AvgSteps / TotalSteps);
            ((Label)row[3][1]).text = r.runs.Count == 0 ? "" : $"{r.AvgSteps:0.0}/{TotalSteps}";
            ((Label)row[4]).text = r.runs.Count == 0 ? "" : r.BestSteps.ToString();
            ((Label)row[5]).text = r.runs.Count == 0 ? "" : $"{r.AvgFights:0.0}";
            ((Label)row[6]).text = r.runs.Count == 0 ? "" : $"{r.AvgMatching:0.0}";
            ((Label)row[7]).text = r.CommonDeath;
        }

        private void SelectSet(int set)
        {
            _set = set;
            _run = -1;
            _step = -1;
            ShowRuns();
        }

        // ---- runs of a set ----

        private SetResult CurrentSet => _set >= 0 && _set < _results.Count ? _results[_set] : null;
        private BotRun CurrentRun => CurrentSet != null && _run >= 0 && _run < CurrentSet.runs.Count ? CurrentSet.runs[_run] : null;

        private void ShowRuns()
        {
            if (_runs == null) return;
            var s = CurrentSet;
            _runsHead.text = s == null ? "Pick a tag set to see its runs." : $"{string.Join(" + ", s.tags)}: {s.Wins} of {s.runs.Count} runs won, {s.AvgSteps:0.0} steps on average";
            _runs.itemsSource = s?.runs ?? new List<BotRun>();
            _runs.Rebuild();
            _runs.SetSelectionWithoutNotify(_run >= 0 ? new[] { _run } : new int[0]);
            ShowDetail();
        }

        private VisualElement MakeRunRow()
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, height = 22 } };
            row.Add(new Label { style = { width = 64 } });
            row.Add(ProgressBarEl(0, 90, Bar));
            row.Add(new Label { style = { width = 56, marginLeft = 6 } });
            row.Add(new Label { style = { flexGrow = 1, color = Dim } });
            return row;
        }

        private void BindRunRow(VisualElement row, int i)
        {
            var r = CurrentSet.runs[i];
            row.style.backgroundColor = i % 2 == 0 ? Row : Color.clear;
            ((Label)row[0]).text = $"Seed {r.Seed}";
            SetBar(row[1], (float)r.StepsCleared / TotalSteps, r.Won ? Good : Bar);
            var res = (Label)row[2];
            res.text = r.Won ? "Won" : $"{r.StepsCleared}/{TotalSteps}";
            res.style.color = r.Won ? Good : Color.white;
            ((Label)row[3]).text = r.Won
                ? $"{r.FightsWon} fights, {r.FinalHp}/{r.FinalMaxHp} HP left, {r.MatchingItems} tag items"
                : $"Died at {r.DiedAt}" + (string.IsNullOrEmpty(r.KilledBy) ? "" : $" to {r.KilledBy}") + $" · {r.FightsWon} fights · {r.MatchingItems} tag items";
        }

        // ---- one run ----

        private void ShowDetail()
        {
            if (_detail == null) return;
            _detail.Clear();
            var r = CurrentRun;
            if (r == null)
            {
                _detail.Add(new Label(CurrentSet == null ? "" : "Pick a run to see its steps and grid.") { style = { color = Dim, marginTop = 6 } });
                return;
            }

            var head = new Label(r.Won ? $"Seed {r.Seed}: beat Lucifer with {r.FinalHp}/{r.FinalMaxHp} HP and {r.Gold} gold"
                : $"Seed {r.Seed}: died at {r.DiedAt}" + (string.IsNullOrEmpty(r.KilledBy) ? "" : $" to {r.KilledBy}") + $" ({r.StepsCleared}/{TotalSteps} steps)")
                { style = { fontSize = 14, unityFontStyleAndWeight = FontStyle.Bold, color = r.Won ? Good : Bad, marginBottom = 4, whiteSpace = WhiteSpace.Normal } };
            _detail.Add(head);

            var chips = new VisualElement { style = { flexDirection = FlexDirection.Row, marginBottom = 6 } };
            foreach (var t in r.Tags) { var c = Chip(); SetChip(c, t); chips.Add(c); }
            _detail.Add(chips);

            // Grid: the final one, or the selected step's.
            var step = _step >= 0 && _step < r.Steps.Count ? r.Steps[_step] : null;
            var gridTitle = step == null ? "FINAL GRID" : $"GRID AFTER STEP {_step + 1}: {step.Label}";
            var gridHead = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
            gridHead.Add(new Label(gridTitle) { style = { unityFontStyleAndWeight = FontStyle.Bold, color = new Color(.75f, .75f, .75f), marginRight = 8 } });
            if (step != null) gridHead.Add(new Button(() => { _step = -1; ShowDetail(); }) { text = "Show final grid" });
            _detail.Add(gridHead);
            _detail.Add(GridView(step?.Grid ?? r.FinalGrid, step?.GridWidth ?? r.FinalGridWidth, r.Tags));
            _detail.Add(new Label("Gold border = has one of the bot's tags. ^ marks = merge level. Click a step to see its grid.") { style = { color = Dim, fontSize = 11, marginBottom = 8 } });

            // Timeline
            if (r.Talents != null && r.Talents.Count > 0)
            {
                _detail.Add(new Label("TALENTS") { style = { unityFontStyleAndWeight = FontStyle.Bold, color = new Color(.75f, .75f, .75f), marginBottom = 2 } });
                _detail.Add(new Label(string.Join("  →  ", r.Talents)) { style = { whiteSpace = WhiteSpace.Normal, marginBottom = 8 } });
            }
            _detail.Add(new Label("STEPS") { style = { unityFontStyleAndWeight = FontStyle.Bold, color = new Color(.75f, .75f, .75f), marginBottom = 2 } });
            for (int i = 0; i < r.Steps.Count; i++) _detail.Add(StepRow(r, i));
        }

        private VisualElement StepRow(BotRun r, int i)
        {
            var s = r.Steps[i];
            bool fight = s.Node == "Fight" || s.Node == "Elite" || s.Node == "Boss";
            bool selected = i == _step;
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.FlexStart, paddingTop = 3, paddingBottom = 3,
                backgroundColor = selected ? new Color(.35f, .55f, .85f, .25f) : i % 2 == 0 ? Row : Color.clear } };
            int index = i;
            row.RegisterCallback<ClickEvent>(_ => { _step = _step == index ? -1 : index; ShowDetail(); });

            row.Add(new Label($"{i + 1}") { style = { width = 22, color = Dim } });
            var where = new VisualElement { style = { width = 170 } };
            where.Add(new Label(s.Label) { style = { unityFontStyleAndWeight = FontStyle.Bold } });
            string what = fight ? $"{s.Node}: {s.Enemy}" : s.Node;
            where.Add(new Label(what) { style = { color = s.Node == "Elite" ? new Color(.9f, .7f, .3f) : s.Node == "Boss" ? Bad : Dim, fontSize = 11 } });
            row.Add(where);

            var result = new Label(fight ? (s.Won ? "Won" : "Lost") : s.Node == "Rest" ? "Rested" : s.Healed ? "Healed" : "")
                { style = { width = 48, color = fight ? (s.Won ? Good : Bad) : Dim } };
            row.Add(result);

            var hp = new VisualElement { style = { width = 120 } };
            hp.Add(HpBar(s.HpBefore, s.HpAfter, s.MaxHp));
            hp.Add(new Label($"{s.HpBefore} → {Math.Max(0, s.HpAfter)} / {s.MaxHp}") { style = { fontSize = 10, color = Dim } });
            row.Add(hp);
            row.Add(new Label($"{s.GoldAfter}g") { style = { width = 36, color = new Color(.9f, .8f, .4f), marginLeft = 6 } });

            var items = new VisualElement { style = { flexGrow = 1, flexShrink = 1, flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            if (s.Offered.Count > 0)
            {
                items.Add(Small("Loot:"));
                foreach (var id in s.Offered) items.Add(ItemTag(id, r.Tags, id == s.Taken ? ItemMark.Taken : ItemMark.Passed));
                if (string.IsNullOrEmpty(s.Taken)) items.Add(Small("(passed)"));
            }
            if (s.Bought.Count > 0) { items.Add(Small("Bought:")); foreach (var id in s.Bought) items.Add(ItemTag(id, r.Tags, ItemMark.Taken)); }
            if (s.Sold.Count > 0) { items.Add(Small("Sold:")); foreach (var id in s.Sold) items.Add(ItemTag(id, r.Tags, ItemMark.Sold)); }
            row.Add(items);
            return row;
        }

        private enum ItemMark { Taken, Passed, Sold }

        private static Label Small(string text) => new Label(text) { style = { color = Dim, fontSize = 11, marginRight = 3, marginTop = 1 } };

        private static Label ItemTag(string id, Tag[] tags, ItemMark mark)
        {
            var d = Items.Exists(id) ? Items.Get(id) : null;
            int m = d == null ? 0 : TagBot.Matches(d, tags);
            var l = new Label(d?.Name ?? id)
            {
                tooltip = d == null ? id : $"{d.Name} ({d.Rarity}) {string.Join(", ", d.Tags)}\n{d.Description}",
                style =
                {
                    fontSize = 11, marginRight = 3, marginBottom = 2, paddingLeft = 4, paddingRight = 4,
                    borderTopLeftRadius = 3, borderTopRightRadius = 3, borderBottomLeftRadius = 3, borderBottomRightRadius = 3,
                    backgroundColor = mark == ItemMark.Taken ? new Color(1, 1, 1, .14f) : Color.clear,
                    color = mark == ItemMark.Sold ? Bad : mark == ItemMark.Passed ? Dim : (d == null ? Color.white : ItemCards.ColorOf(d.Rarity)),
                    unityFontStyleAndWeight = m > 0 ? FontStyle.Bold : FontStyle.Normal,
                    borderLeftWidth = m > 0 ? 2 : 0, borderLeftColor = new Color(.95f, .8f, .3f),
                },
            };
            return l;
        }

        private static VisualElement GridView(List<PlacedItem> items, int width, Tag[] tags)
        {
            const float cell = 58, gap = 3;
            int w = Math.Max(1, width), h = 3;
            var grid = new VisualElement { style = { width = w * (cell + gap) + gap, height = h * (cell + gap) + gap, backgroundColor = new Color(0, 0, 0, .25f), marginTop = 4, marginBottom = 4,
                borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4 } };
            for (int x = 0; x < w; x++)
                for (int y = 0; y < h; y++)
                    grid.Add(new VisualElement { style = { position = Position.Absolute, left = gap + x * (cell + gap), top = gap + y * (cell + gap), width = cell, height = cell, backgroundColor = new Color(1, 1, 1, .04f) } });
            foreach (var p in items)
            {
                var d = Items.Exists(p.defId) ? Items.Get(p.defId) : null;
                int iw = d?.W ?? 1, ih = d?.H ?? 1;
                bool match = d != null && TagBot.Matches(d, tags) > 0;
                var rc = d == null ? Color.gray : ItemCards.ColorOf(d.Rarity);
                var box = new VisualElement
                {
                    tooltip = d == null ? p.defId : $"{d.Name} (level {p.Level}, {d.Rarity})\n{string.Join(", ", d.Tags)}\n{d.Description}",
                    style =
                    {
                        position = Position.Absolute, left = gap + p.x * (cell + gap), top = gap + p.y * (cell + gap),
                        width = iw * cell + (iw - 1) * gap, height = ih * cell + (ih - 1) * gap,
                        backgroundColor = new Color(rc.r * .35f, rc.g * .35f, rc.b * .35f, 1),
                        borderTopWidth = 2, borderBottomWidth = 2, borderLeftWidth = 2, borderRightWidth = 2,
                        borderTopColor = match ? new Color(.95f, .8f, .3f) : rc, borderBottomColor = match ? new Color(.95f, .8f, .3f) : rc,
                        borderLeftColor = match ? new Color(.95f, .8f, .3f) : rc, borderRightColor = match ? new Color(.95f, .8f, .3f) : rc,
                        borderTopLeftRadius = 4, borderTopRightRadius = 4, borderBottomLeftRadius = 4, borderBottomRightRadius = 4,
                        paddingLeft = 3, paddingRight = 3, paddingTop = 2,
                    },
                };
                box.Add(new Label((d?.Name ?? p.defId) + (p.Level > 1 ? " " + new string('^', p.Level - 1) : "")) { style = { fontSize = 10, whiteSpace = WhiteSpace.Normal, color = Color.white } });
                grid.Add(box);
            }
            return grid;
        }

        // =====================================================================
        // Bits
        // =====================================================================

        private static Label Chip() => new Label
        {
            style =
            {
                marginRight = 4, paddingLeft = 5, paddingRight = 5, fontSize = 11, height = 16, unityTextAlign = TextAnchor.MiddleCenter,
                borderTopLeftRadius = 8, borderTopRightRadius = 8, borderBottomLeftRadius = 8, borderBottomRightRadius = 8,
            },
        };

        private static void SetChip(Label chip, Tag t)
        {
            var c = TagColor(t);
            chip.text = t.ToString();
            chip.style.backgroundColor = new Color(c.r * .3f, c.g * .3f, c.b * .3f, 1);
            chip.style.color = c;
        }

        private static VisualElement ProgressBarEl(float t, float width, Color color)
        {
            var back = new VisualElement { style = { width = width, height = 8, backgroundColor = BarBack, borderTopLeftRadius = 2, borderTopRightRadius = 2, borderBottomLeftRadius = 2, borderBottomRightRadius = 2 } };
            back.Add(new VisualElement { style = { height = 8, backgroundColor = color, borderTopLeftRadius = 2, borderBottomLeftRadius = 2, borderTopRightRadius = 2, borderBottomRightRadius = 2 } });
            SetBar(back, t);
            return back;
        }

        private static void SetBar(VisualElement back, float t, Color? color = null)
        {
            back[0].style.width = Length.Percent(Mathf.Clamp01(t) * 100);
            if (color.HasValue) back[0].style.backgroundColor = color.Value;
        }

        private static VisualElement HpBar(int before, int after, int max)
        {
            max = Math.Max(1, max);
            float b = Mathf.Clamp01((float)before / max), a = Mathf.Clamp01((float)Math.Max(0, after) / max);
            var back = new VisualElement { style = { flexDirection = FlexDirection.Row, height = 7, width = 110, backgroundColor = BarBack, marginTop = 3 } };
            back.Add(new VisualElement { style = { width = Length.Percent(Mathf.Min(a, b) * 100), backgroundColor = Good } });
            if (a < b) back.Add(new VisualElement { style = { width = Length.Percent((b - a) * 100), backgroundColor = Bad } });
            else if (a > b) back.Add(new VisualElement { style = { width = Length.Percent((a - b) * 100), backgroundColor = new Color(.6f, .95f, .6f) } });
            return back;
        }

        private static Color TagColor(Tag t) => t switch
        {
            Tag.Physical => new Color(.85f, .78f, .68f),
            Tag.Ranged => new Color(.6f, .85f, .55f),
            Tag.Blunt => new Color(.8f, .62f, .45f),
            Tag.Slashing => new Color(.9f, .55f, .55f),
            Tag.Piercing => new Color(.85f, .7f, .9f),
            Tag.Elemental => new Color(.55f, .8f, .95f),
            Tag.Fire => new Color(1f, .55f, .3f),
            Tag.Ice => new Color(.6f, .9f, 1f),
            Tag.Lightning => new Color(1f, .92f, .4f),
            Tag.Nature => new Color(.45f, .85f, .45f),
            Tag.Sulphur => new Color(.85f, .85f, .35f),
            Tag.Holy => new Color(1f, .95f, .7f),
            Tag.Demonic => new Color(.9f, .35f, .45f),
            Tag.Defensive => new Color(.6f, .7f, .85f),
            Tag.Shield => new Color(.55f, .65f, 1f),
            Tag.Armour => new Color(.7f, .7f, .75f),
            _ => new Color(.8f, .8f, .8f),
        };

        private void CopyCsv()
        {
            var sb = new StringBuilder("tag1,tag2,tag3,runs,wins,avg_steps,best_steps,avg_fights,avg_tag_items,most_deaths_at\n");
            foreach (var r in _results.OrderByDescending(r => r.Rank))
                sb.Append($"{r.tags[0]},{r.tags[1]},{r.tags[2]},{r.runs.Count},{r.Wins},{r.AvgSteps:0.00},{r.BestSteps},{r.AvgFights:0.00},{r.AvgMatching:0.00},\"{r.CommonDeath}\"\n");
            EditorGUIUtility.systemCopyBuffer = sb.ToString();
            ShowNotification(new GUIContent($"Copied {_results.Count} sets"));
        }
    }
}
