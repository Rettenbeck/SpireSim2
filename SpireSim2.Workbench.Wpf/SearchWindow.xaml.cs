using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using SpireSim2.Core;

namespace SpireSim2.Workbench.Wpf;

/// <summary>Modeless analysis UI. All session access is on the Dispatcher;
/// only a detached PreparedCombatSearch runs on the worker.</summary>
public partial class SearchWindow : Window
{
    public sealed record ModeChoice(CombatSearchMode Mode, string Label);
    private readonly CombatSession session;
    private readonly Action<CombatSearchReport> apply;
    private readonly Action<CombatAutoStep> onAutoStep;
    private CombatAutoRun? autoRun;
    public sealed record AutoChoice(CombatAutoMode Mode, string Label);
    private CancellationTokenSource? active;
    private CombatSearchReport? report;
    private long observedRevision = -1;
    private bool ready, closed, canSearch;

    public SearchWindow(CombatSession session, Action<CombatSearchReport> apply, Action<CombatAutoStep> onAutoStep)
    {
        this.session = session;
        this.apply = apply;
        this.onAutoStep = onAutoStep;
        InitializeComponent();
        ModePicker.ItemsSource = new ModeChoice[]
        {
            new(CombatSearchMode.InformationVisits, "ISMCTS · Visits (restricted)"),
            new(CombatSearchMode.InformationMean, "ISMCTS · Mean fitness (restricted)"),
            new(CombatSearchMode.PimcWorldMean, "PIMC · WorldMean (restricted)"),
            new(CombatSearchMode.PimcVisits, "PIMC · Visits (restricted)"),
            new(CombatSearchMode.PerfectVisits, "MCTS · Visits (PRIVILEGED / exact world)"),
            new(CombatSearchMode.PerfectIncumbent, "MCTS · Incumbent (PRIVILEGED / exact world)")
        };
        ModePicker.SelectedIndex = 0;
        AutoModePicker.ItemsSource = new AutoChoice[]
        {
            new(CombatAutoMode.OneAction, "One action"),
            new(CombatAutoMode.UntilNextTurn, "Next turn"),
            new(CombatAutoMode.UntilCombatEnd, "Combat end")
        };
        AutoModePicker.SelectedIndex = 0;
        ready = true;
        Synchronize();
    }

    private CombatSearchMode Mode => (ModePicker.SelectedItem as ModeChoice)?.Mode ?? CombatSearchMode.InformationVisits;
    private bool IsPimc => Mode is CombatSearchMode.PimcWorldMean or CombatSearchMode.PimcVisits;

    public void Synchronize()
    {
        if (closed || observedRevision == session.Revision) return;
        bool first = observedRevision < 0;
        observedRevision = session.Revision;
        var view = session.GetView();
        canSearch = view.Outcome == CombatOutcome.Ongoing && view.Actions.Count > 0;
        PositionText.Text = $"{session.ScenarioName} · Turn {view.Turn} · {view.Actions.Count} legal actions · " +
            (view.Outcome != CombatOutcome.Ongoing ? view.Outcome.ToString() :
             view.Pending.Type != DecisionType.None ? "Pending selection" : "Player decision");
        // Own commits have already advanced ExpectedRevision. Never cancel our
        // own loop from MainWindow.Refresh, but invalidate any external edit.
        if (autoRun is not null && session.Revision == autoRun.ExpectedRevision)
        {
            UpdateControls();
            return;
        }
        autoRun?.ObserveSession();
        active?.Cancel();
        ClearReport(first ? "Ready. Analyze without changing combat." : "Combat changed. Previous analysis invalidated.");
        if (active is not null) StatusText.Text = "Combat changed; cancelling previous search…";
        if (!canSearch && active is null) StatusText.Text = "No decision to analyze.";
        UpdateControls();
    }

    private void ClearReport(string status)
    {
        report = null;
        RootGrid.ItemsSource = null;
        RecommendationText.Text = "No recommendation yet.";
        ResultDetails.Text = "Run a search to compare legal actions.";
        StatusText.Text = status;
    }

    private void UpdateControls()
    {
        if (closed) return;
        bool busy = active is not null;
        SettingsPanel.IsEnabled = !busy;
        WorldInput.IsEnabled = IsPimc;
        FallbackInput.IsEnabled = Mode == CombatSearchMode.PimcWorldMean;
        AnalyzeButton.IsEnabled = !busy && canSearch;
        AutoButton.IsEnabled = !busy && canSearch;
        CancelButton.IsEnabled = busy && active?.IsCancellationRequested == false;
        ApplyButton.IsEnabled = !busy && report is { Recommendation: not null, Cancelled: false } && session.IsCurrent(report);
        BusyBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ModeNotice.Text = Mode is CombatSearchMode.PerfectVisits or CombatSearchMode.PerfectIncumbent
            ? "PRIVILEGED: reads exact draw order and future RNG. Diagnostic reference only; not a fair recommendation."
            : "Restricted: samples unknown draw order and RNG. Existing observation limits apply; no known draw positions assumed.";
        if (IsPimc) ModeNotice.Text += " Total iterations split equally (rounded down); time cap covers all worlds.";
        ModeNotice.Text += " Weight 1 = uniform; 0 ms disables that time cap. Automatic play searches again after every real action.";
    }

    private void SettingsChanged(object sender, RoutedEventArgs e)
    {
        if (!ready || closed || active is not null) return;
        AutoProgressText.Text = "";
        ClearReport("Settings changed. Analyze again.");
        UpdateControls();
    }

    private static int Int(string text, string label)
    {
        if (!int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int value))
            throw new ArgumentException($"{label}: enter a non-negative integer.");
        return value;
    }

    private CombatSearchOptions ReadOptions()
    {
        if (!ulong.TryParse(SearchSeedInput.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ulong seed))
            throw new ArgumentException("Search seed must be an unsigned 64-bit integer.");
        return new()
        {
            Mode = Mode,
            Iterations = Int(IterationInput.Text, "Iterations"),
            Worlds = IsPimc ? Int(WorldInput.Text, "Worlds") : 1,
            TimeLimitMilliseconds = Int(TimeInput.Text, "Time limit"),
            RolloutWeight = Int(WeightInput.Text, "Weight"),
            Seed = seed,
            AllowVisitsFallback = Mode == CombatSearchMode.PimcWorldMean && FallbackInput.IsChecked == true
        };
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        if (active is not null || closed) return;
        Synchronize();
        if (!canSearch) return;
        PreparedCombatSearch request;
        long revision = session.Revision;
        try { request = session.PrepareSearch(ReadOptions()); }
        catch (Exception ex)
        {
            ClearReport(ex.Message);
            UpdateControls();
            return;
        }
        AutoProgressText.Text = "";
        var cts = new CancellationTokenSource();
        active = cts;
        ClearReport("Searching in background… You can continue playing; changes invalidate this search.");
        UpdateControls();
        try
        {
            var result = await Task.Run(() => request.Run(cts.Token));
            if (closed) return;
            if (session.Revision != revision || !session.IsCurrent(result))
                ClearReport("Combat changed. Search result discarded.");
            else if (cts.IsCancellationRequested || result.Cancelled)
                ClearReport("Search cancelled. No recommendation applied.");
            else
                ShowResult(result);
        }
        catch (Exception ex)
        {
            if (!closed)
                ClearReport(session.Revision != revision ? "Combat changed. Search discarded." :
                    cts.IsCancellationRequested ? "Search cancelled." : $"Search failed: {ex.Message}");
        }
        finally
        {
            active = null;
            cts.Dispose();
            if (!closed) UpdateControls();
        }
    }

    private void ShowAutoProgress(CombatAutoRun run)
    {
        AutoProgressText.Text = $"{run.CommittedDecisions}/{run.Options.MaxDecisions} real actions · " +
            $"{run.SearchesStarted} searches · {run.CompletedIterations:N0} completed samples · " +
            $"{run.SimulatedActions:N0} simulated actions · {run.Elapsed.TotalSeconds:F2}s · " +
            $"{run.VisitsFallbacks} applied Visits fallbacks · {run.StopReason}";
        if (run.Detail.Length > 0) AutoProgressText.Text += ": " + run.Detail;
    }

    private async void Auto_Click(object sender, RoutedEventArgs e)
    {
        if (active is not null || closed) return;
        Synchronize();
        if (!canSearch) return;
        var cts = new CancellationTokenSource();
        CombatAutoRun run;
        int delay;
        try
        {
            delay = Int(AutoDelayInput.Text, "Step delay");
            if (delay > 5000) throw new ArgumentOutOfRangeException(nameof(delay), "Step delay must be 0–5000 ms.");
            run = new CombatAutoRun(session, new CombatAutoOptions
            {
                Search = ReadOptions(),
                Mode = (AutoModePicker.SelectedItem as AutoChoice)?.Mode ?? CombatAutoMode.OneAction,
                MaxDecisions = Int(AutoDecisionsInput.Text, "Max real actions"),
                TotalTimeLimitMilliseconds = Int(AutoTimeInput.Text, "Total time limit")
            }, cts.Token);
        }
        catch (Exception ex)
        {
            cts.Dispose();
            ClearReport(ex.Message);
            UpdateControls();
            return;
        }

        active = cts;
        autoRun = run;
        ClearReport("Automatic play started. Stop or change combat to cancel.");
        UpdateControls();
        try
        {
            while (run.IsRunning)
            {
                var request = run.PrepareNext();
                if (request is null) break;
                ShowAutoProgress(run);
                StatusText.Text = $"Searching for real action {run.CommittedDecisions + 1}…";
                CombatSearchReport result;
                try { result = await Task.Run(() => request.Run(cts.Token)); }
                catch (Exception ex)
                {
                    if (!closed) run.FailSearch(request, ex);
                    break;
                }
                if (closed) return;
                var step = run.Accept(result);
                if (step is null)
                {
                    if (run.StopReason == CombatAutoStopReason.NoRecommendation)
                        ShowResult(result);
                    else ClearReport("Unapplied search discarded.");
                    break;
                }

                ShowResult(result);
                RecommendationText.Text = "Executed: " + step.Label +
                    (result.Options.IsPrivileged ? " (PRIVILEGED)" : "") +
                    (result.UsedVisitsFallback ? " (Visits fallback)" : "");
                report = null; // table is historical; never reapply an executed action
                onAutoStep(step);
                ShowAutoProgress(run);
                StatusText.Text = "Last executed action shown. Next decision uses a fresh search.";
                if (run.IsRunning && delay > 0)
                    await Task.Delay(Math.Min(delay, run.RemainingMilliseconds), cts.Token);
            }
        }
        catch (OperationCanceledException) when (cts.IsCancellationRequested)
        {
            run.ObserveSession();
        }
        catch (Exception ex)
        {
            if (!closed)
            {
                run.Cancel();
                ClearReport("Automatic play interrupted: " + ex.Message);
            }
        }
        finally
        {
            active = null;
            autoRun = null;
            cts.Dispose();
            if (!closed)
            {
                report = null;
                ShowAutoProgress(run);
                if (run.StopReason != CombatAutoStopReason.Cancelled || !StatusText.Text.StartsWith("Automatic play interrupted:"))
                    StatusText.Text = $"Automatic play stopped: {run.StopReason}. No further actions will be applied.";
                UpdateControls();
            }
        }
    }

    private void ShowResult(CombatSearchReport result)
    {
        report = result;
        RootGrid.ItemsSource = result.RootActions;
        var selected = result.RootActions.FirstOrDefault(r => r.Recommended);
        RecommendationText.Text = selected is null ? "No recommendation" : $"Recommendation: {selected.Label}";
        if (result.Options.IsPrivileged) RecommendationText.Text = "PRIVILEGED · " + RecommendationText.Text;
        if (result.UsedVisitsFallback) RecommendationText.Text += " (Visits fallback)";
        int visited = result.RootActions.Count(r => r.Visits > 0);
        string details = $"{result.CompletedIterations:N0} / {result.Options.PlannedIterations:N0} completed · " +
            $"{result.IncompleteIterations:N0} incomplete · {result.Actions:N0} simulated actions · " +
            $"{result.Elapsed.TotalMilliseconds:N0} ms · {result.StopReason}\n" +
            $"Simulated wins {result.Wins:N0} / losses {result.Losses:N0} · root coverage {visited}/{result.RootActions.Count}";
        if (result.WorldsSearched is int worlds)
            details += $" · worlds {worlds}/{result.Options.Worlds} ({result.CompleteWorlds} iteration-complete)\n" +
                (result.AllWorldMeansComparable == true ? "World means cover all requested worlds." :
                    "World means cover different or incomplete world sets; not directly comparable.");
        else if (result.Nodes is int nodes) details += $" · nodes {nodes:N0}";
        if (result.BestFitness is double best) details += $" · best observed terminal fitness {best:F4}";
        ResultDetails.Text = details;
        if (result.UsedVisitsFallback)
            StatusText.Text = "Strict WorldMean unavailable. Explicit Visits fallback; coverage is limited.";
        else if (selected is null)
            StatusText.Text = result.Options.Mode == CombatSearchMode.PimcWorldMean
                ? "No strict WorldMean recommendation. Increase budget, reduce worlds, or explicitly enable Visits fallback."
                : "No completed recommendation. Increase budget or play manually.";
        else
            StatusText.Text = result.Options.IsPimc
                ? "Mean fitness averages covered worlds; Visits counts completed tree samples. Not a calibrated win probability."
                : "Mean fitness is an estimate from completed simulations, not a calibrated win probability.";
        if (selected is not null)
        {
            RootGrid.SelectedItem = selected;
            RootGrid.ScrollIntoView(selected);
        }
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        autoRun?.Cancel();
        active?.Cancel();
        ClearReport("Cancelling…");
        UpdateControls();
    }

    private void Apply_Click(object sender, RoutedEventArgs e)
    {
        var result = report;
        if (result is null || result.Recommendation is null || result.Cancelled ||
            active is not null || !session.IsCurrent(result)) return;
        apply(result); // common MainWindow application path, including revision and legality checks
        Synchronize();
    }

    protected override void OnClosed(EventArgs e)
    {
        closed = true;
        autoRun?.Cancel();
        active?.Cancel();
        base.OnClosed(e);
    }
}
