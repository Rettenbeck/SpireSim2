using System.Globalization;
using Microsoft.Win32;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using SpireSim2.Core;

namespace SpireSim2.Workbench.Wpf;

public partial class MainWindow : Window
{
    private readonly CombatSession session = new(ScenarioId.Starter, 50);
    private CombatView? view;
    private bool refreshing;
    private SearchWindow? searchWindow;
    private StatisticsWindow? statisticsWindow;

    public MainWindow()
    {
        InitializeComponent();
        SyncScenarioPicker();
        Refresh();
        StatusText.Text = "Select a legal action or open action analysis. Synthetic test enemies.";
    }

    private void Refresh()
    {
        var zone = (ZonePicker.SelectedItem as ZoneView)?.Pile ?? PileType.Draw;
        refreshing = true;
        try
        {
            view = session.GetView(RevealDraw.IsChecked == true);
            var p = view.Player;
            HpText.Text = $"{p.Hp} / {p.MaxHp} HP";
            HpBar.Maximum = Math.Max(1, p.MaxHp);
            HpBar.Value = Math.Clamp(p.Hp, 0, Math.Max(1, p.MaxHp));
            ResourceText.Text = $"Energy   {p.Energy}\nBlock   {p.Block}\nStrength   {p.Strength}\nDexterity   {p.Dexterity}\nStars   {p.Stars}";
            PlayerDetailText.Text = p.Detail;
            EnemyList.ItemsSource = view.Enemies;
            NoEnemiesText.Visibility = view.Enemies.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            HandTitle.Text = $"Hand ({view.Hand.Count})";
            HandGrid.ItemsSource = view.Hand;
            HandDetailText.Text = "Select a card to inspect definition effects. Costs are printed, not calculated.";
            ZonePicker.ItemsSource = view.Zones;
            ZonePicker.SelectedItem = view.Zones.Single(z => z.Pile == zone);
            ZoneGrid.ItemsSource = ((ZoneView)ZonePicker.SelectedItem).Cards;
            ZoneDetailText.Text = "Definition effects are raw simulator data; draw order is hidden by default.";
            ActionList.ItemsSource = view.Actions;
            ActionList.SelectedIndex = -1;
            ExecuteButton.IsEnabled = false;
            EndTurnButton.IsEnabled = view.Actions.Any(a => a.Action.Type == ActionType.EndTurn);
            DecisionText.Text = view.DecisionText;
            if (view.Pending.Type != DecisionType.None)
                DecisionText.Text += $"\n{view.QueuedEffects} queued effects";
            if (view.Outcome == CombatOutcome.Ongoing && view.Actions.Count == 0)
                DecisionText.Text += "\nNo legal actions (unexpected stable state). Reset or load.";
            OutcomeText.Text = view.Outcome == CombatOutcome.Ongoing
                ? (view.Pending.Type == DecisionType.None ? $"Turn {view.Turn}" : $"Turn {view.Turn} · Selection")
                : view.Outcome.ToString();
            ContextText.Text = $"{session.ScenarioName} · Seed {view.Seed} · Turn {view.Turn}";
            SaveScenarioButton.IsEnabled = session.CanExportScenario;
            RefreshHistory();
        }
        finally { refreshing = false; }
        searchWindow?.Synchronize();
        statisticsWindow?.Synchronize();
    }

    private void Load_Click(object sender, RoutedEventArgs e)
    {
        if (ScenarioPicker.SelectedItem is not ScenarioInfo scenario ||
            !ulong.TryParse(SeedInput.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
        {
            StatusText.Text = "Choose a scenario and enter a non-negative integer seed (UInt64).";
            return;
        }
        try
        {
            if (scenario.Id == ScenarioId.Custom)
                session.Load(session.GetInitialScenario() with { Seed = seed });
            else
                session.Load(scenario.Id, seed);
            SyncScenarioPicker();
            Refresh();
            StatusText.Text = scenario.Description;
        }
        catch (Exception ex) { StatusText.Text = $"Unable to load scenario: {ex.Message}"; }
    }

    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        session.Reset();
        SyncScenarioPicker();
        Refresh();
        StatusText.Text = "Restored the original started state, including RNG and pending choices.";
    }

    private void SyncScenarioPicker()
    {
        var options = ScenarioCatalog.All.ToList();
        if (session.Scenario == ScenarioId.Custom)
            options.Add(new ScenarioInfo(ScenarioId.Custom, session.ScenarioName, "Custom initial scenario."));
        ScenarioPicker.ItemsSource = options;
        ScenarioPicker.SelectedItem = options.Single(s => s.Id == session.Scenario);
        SeedInput.Text = session.Seed.ToString(CultureInfo.InvariantCulture);
    }

    private void ShowEditor(ScenarioDefinition template, string? notice = null)
    {
        var editor = new ScenarioEditor(template, notice) { Owner = this };
        if (editor.ShowDialog() != true || editor.Result is not ScenarioDefinition scenario) return;
        session.Load(scenario);
        SyncScenarioPicker();
        Refresh();
        StatusText.Text = "Started custom scenario. Reset restores this opening state.";
    }

    private void EditScenario_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            // Edit the loaded recipe, not any live combat mutation or unsaved
            // dropdown/seed text. The pending fixture isn't an initial recipe.
            if (session.CanExportScenario)
                ShowEditor(session.GetInitialScenario());
            else
                ShowEditor(ScenarioCatalog.CreateEditable(ScenarioId.D, session.Seed),
                    "DPending is an interrupted fight; editing starts from the ordinary D initial recipe instead.");
        }
        catch (Exception ex) { StatusText.Text = $"Scenario editor failed: {ex.Message}"; }
    }

    private void OpenScenario_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog
            {
                Filter = "SpireSim2 scenario (*.scenario.json)|*.scenario.json|JSON files (*.json)|*.json",
                CheckFileExists = true
            };
            if (dialog.ShowDialog(this) != true) return;
            ShowEditor(ScenarioJson.LoadFile(dialog.FileName), "Review the loaded scenario, then Start combat. Cancel leaves the active fight intact.");
        }
        catch (Exception ex) { StatusText.Text = $"Unable to open scenario: {ex.Message}"; }
    }

    private void SaveScenario_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var scenario = session.GetInitialScenario();
            var dialog = ScenarioEditor.ScenarioSaveDialog();
            if (dialog.ShowDialog(this) != true) return;
            ScenarioJson.SaveFile(dialog.FileName, scenario);
            StatusText.Text = $"Saved initial recipe: {Path.GetFileName(dialog.FileName)} (not current fight).";
        }
        catch (Exception ex) { StatusText.Text = $"Unable to save scenario: {ex.Message}"; }
    }

    private const string SnapshotFilter = "SpireSim2 combat snapshot (*.combat.json)|*.combat.json|JSON files (*.json)|*.json";

    private void OpenSnapshot_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog { Filter = SnapshotFilter, CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return;
            session.LoadSnapshot(CombatSnapshotJson.LoadFile(dialog.FileName));
            SyncScenarioPicker();
            Refresh();
            StatusText.Text = $"Loaded exact combat: {Path.GetFileName(dialog.FileName)}. Reset checkpoint restored; timeline cleared.";
        }
        catch (Exception ex) { StatusText.Text = $"Unable to open combat snapshot: {ex.Message}"; }
    }

    private void SaveSnapshot_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Filter = SnapshotFilter, DefaultExt = ".combat.json", AddExtension = true,
                FileName = "combat.combat.json", OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != true) return;
            CombatSnapshotJson.SaveFile(dialog.FileName, session.CaptureSnapshot());
            StatusText.Text = $"Saved exact current combat and Reset checkpoint: {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex) { StatusText.Text = $"Unable to save combat snapshot: {ex.Message}"; }
    }

    private void OpenStatistics_Click(object sender, RoutedEventArgs e)
    {
        if (statisticsWindow is not null)
        {
            statisticsWindow.Activate();
            return;
        }
        var window = new StatisticsWindow(session) { Owner = this };
        statisticsWindow = window;
        window.Closed += (_, _) => { if (ReferenceEquals(statisticsWindow, window)) statisticsWindow = null; };
        window.Show();
    }

    private void OpenSearch_Click(object sender, RoutedEventArgs e)
    {
        if (searchWindow is not null)
        {
            searchWindow.Activate();
            return;
        }
        var window = new SearchWindow(session, ApplyRecommendation, RecordAutomaticStep) { Owner = this };
        searchWindow = window;
        window.Closed += (_, _) => { if (ReferenceEquals(searchWindow, window)) searchWindow = null; };
        window.Show(); // modeless: MainWindow remains interactive
    }

    private void ApplyRecommendation(CombatSearchReport report)
    {
        var row = view?.Actions.FirstOrDefault(a => a.Action == report.Recommendation);
        if (!session.IsCurrent(report) || row is null)
        {
            StatusText.Text = "Search recommendation is no longer applicable.";
            return;
        }
        Apply(row, report);
    }

    private void Hand_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || view is null || HandGrid.SelectedItem is not CardView card) return;
        HandDetailText.Text = card.Detail.Length == 0 ? "No listed definition effects." : card.Detail;
        // Selecting a card is just navigation. The user must confirm the exact
        // legal action (and target) from the list; no gameplay on selection.
        var choice = view.Actions.FirstOrDefault(a => a.Action.CardId == card.Id);
        ActionList.SelectedItem = choice;
        if (choice is not null) ActionList.ScrollIntoView(choice);
    }

    private void Zone_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || view is null || ZonePicker.SelectedItem is not ZoneView zone) return;
        ZoneGrid.ItemsSource = zone.Cards;
        ZoneDetailText.Text = "Select a card to inspect its definition.";
    }

    private void ZoneCard_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || view is null || ZoneGrid.SelectedItem is not CardView card) return;
        ZoneDetailText.Text = card.Detail.Length == 0 ? "No listed definition effects." : card.Detail;
        var choice = view.Actions.FirstOrDefault(a => a.Action.Type == ActionType.SelectCard && a.Action.CardId == card.Id);
        if (choice is not null)
        {
            ActionList.SelectedItem = choice;
            ActionList.ScrollIntoView(choice);
        }
    }

    private void RevealDraw_Changed(object sender, RoutedEventArgs e)
    {
        if (view is not null && !refreshing) Refresh();
    }

    private void Action_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!refreshing && view is not null)
            ExecuteButton.IsEnabled = ActionList.SelectedItem is ActionView;
    }

    private void Execute_Click(object sender, RoutedEventArgs e)
    {
        if (ActionList.SelectedItem is ActionView action) Apply(action);
    }

    private void EndTurn_Click(object sender, RoutedEventArgs e)
    {
        if (view?.Actions.FirstOrDefault(a => a.Action.Type == ActionType.EndTurn) is ActionView action)
            Apply(action);
    }

    private void Apply(ActionView row, CombatSearchReport? recommendation = null)
    {
        try
        {
            if (!(recommendation is null ? session.TryApply(row.Action) : session.TryApplyRecommendation(recommendation)))
            {
                Refresh();
                StatusText.Text = "The action is no longer legal. State unchanged.";
                return;
            }
            RecordAction(row.Label);
        }
        catch (Exception ex)
        {
            Refresh();
            StatusText.Text = $"Action failed: {ex.Message}";
        }
    }
    private void RecordAutomaticStep(CombatAutoStep step) =>
        RecordAction(step.Label);

    private void RecordAction(string label)
    {
        Refresh();
        StatusText.Text = label;
    }

    private void RefreshHistory()
    {
        var rows = session.GetHistory();
        HistoryList.ItemsSource = rows;
        HistoryList.SelectedIndex = session.HistoryPosition - 1;
        if (HistoryList.SelectedItem is CombatHistoryRow row) HistoryList.ScrollIntoView(row);
        UndoButton.IsEnabled = session.CanUndo;
        RedoButton.IsEnabled = session.CanRedo;
        JumpButton.IsEnabled = false;
        HistoryPositionText.Text = $"Position {session.HistoryOmittedPrefix + session.HistoryPosition} / " +
            $"{session.HistoryOmittedPrefix + session.HistoryCount}" +
            (session.HistoryOmittedPrefix > 0 ? $" · earlier {session.HistoryOmittedPrefix} omitted" : "") +
            (session.CanRedo ? $" · {session.HistoryCount - session.HistoryPosition} redo available" : "");
    }

    private void History_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (refreshing || JumpButton is null) return;
        JumpButton.IsEnabled = HistoryList.SelectedItem is CombatHistoryRow row &&
            row.Position != session.HistoryPosition;
    }

    private void HistoryMoved()
    {
        Refresh(); // revision changed, so any detached search is invalidated
        StatusText.Text = "Restored exact decision boundary. Playing a new action discards the redo branch.";
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (session.TryUndo()) HistoryMoved();
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (session.TryRedo()) HistoryMoved();
    }

    private void Jump_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryList.SelectedItem is CombatHistoryRow row &&
            session.TryNavigateHistory(row.Position)) HistoryMoved();
    }

    private const string ReplayFilter = "SpireSim2 combat replay (*.replay.json)|*.replay.json|JSON files (*.json)|*.json";

    private void OpenReplay_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new OpenFileDialog { Filter = ReplayFilter, CheckFileExists = true };
            if (dialog.ShowDialog(this) != true) return;
            session.LoadReplay(CombatReplayJson.LoadFile(dialog.FileName));
            SyncScenarioPicker();
            Refresh();
            StatusText.Text = $"Loaded retained decision timeline: {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex) { StatusText.Text = $"Unable to open combat replay: {ex.Message}"; }
    }

    private void SaveReplay_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var dialog = new SaveFileDialog
            {
                Filter = ReplayFilter, DefaultExt = ".replay.json", AddExtension = true,
                FileName = "combat.replay.json", OverwritePrompt = true
            };
            if (dialog.ShowDialog(this) != true) return;
            CombatReplayJson.SaveFile(dialog.FileName, session.CaptureReplay());
            StatusText.Text = $"Saved retained timeline, redo branch and reset checkpoint: {Path.GetFileName(dialog.FileName)}.";
        }
        catch (Exception ex) { StatusText.Text = $"Unable to save combat replay: {ex.Message}"; }
    }

}
