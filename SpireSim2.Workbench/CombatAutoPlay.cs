using SpireSim2.Core;

namespace SpireSim2.Workbench;

public enum CombatAutoMode { OneAction, UntilNextTurn, UntilCombatEnd }

public enum CombatAutoStopReason
{
    Running, SingleAction, TurnChanged, Victory, Defeat, DecisionLimit, TimeLimit,
    Cancelled, StateChanged, DecisionUnavailable, NoRecommendation,
    SearchFailed, InvalidReport, RejectedRecommendation, ActionFailed
}

public sealed record CombatAutoOptions
{
    public CombatSearchOptions Search { get; init; } = new();
    public CombatAutoMode Mode { get; init; } = CombatAutoMode.OneAction;
    public int MaxDecisions { get; init; } = 200;
    public int TotalTimeLimitMilliseconds { get; init; } = 60_000; // 0 = decision cap only

    internal void Validate()
    {
        ArgumentNullException.ThrowIfNull(Search);
        Search.Validate();
        if (!Enum.IsDefined(Mode)) throw new ArgumentOutOfRangeException(nameof(Mode));
        if (MaxDecisions is < 1 or > 10_000) throw new ArgumentOutOfRangeException(nameof(MaxDecisions));
        if (TotalTimeLimitMilliseconds is < 0 or > 3_600_000)
            throw new ArgumentOutOfRangeException(nameof(TotalTimeLimitMilliseconds));
    }
}

public sealed record CombatAutoStep(int Turn, CombatAction Action, string Label, CombatSearchReport Report);

/// <summary>Owner-thread-only orchestration of real decisions. Prepare on the owner,
/// run the detached request on a worker, accept on the owner. Never retain a search
/// tree, choose actions from hidden state, or execute a simulated trajectory.</summary>
public sealed class CombatAutoRun
{
    private readonly CombatSession session;
    private readonly CancellationToken cancellation;
    private readonly TimeProvider clock;
    private readonly long started;
    private readonly int initialTurn;
    private PreparedCombatSearch? pending;
    private TimeSpan? finishedElapsed;

    public CombatAutoOptions Options { get; }
    public long ExpectedRevision { get; private set; }
    public CombatAutoStopReason StopReason { get; private set; } = CombatAutoStopReason.Running;
    public string Detail { get; private set; } = "";
    public bool IsRunning => StopReason == CombatAutoStopReason.Running;
    public int CommittedDecisions { get; private set; }
    public int SearchesStarted { get; private set; }
    public long CompletedIterations { get; private set; }
    public long SimulatedActions { get; private set; }
    public int VisitsFallbacks { get; private set; }
    public TimeSpan Elapsed => finishedElapsed ?? clock.GetElapsedTime(started);

    public CombatAutoRun(CombatSession session, CombatAutoOptions options,
        CancellationToken cancellation = default, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        this.session = session;
        Options = options;
        this.cancellation = cancellation;
        this.clock = clock ?? TimeProvider.System;
        started = this.clock.GetTimestamp();
        initialTurn = session.Turn;
        ExpectedRevision = session.Revision;
        ObserveSession();
    }

    private bool Stop(CombatAutoStopReason reason, string detail = "")
    {
        if (IsRunning)
        {
            finishedElapsed = clock.GetElapsedTime(started);
            StopReason = reason;
            Detail = detail;
            pending = null;
        }
        return false;
    }

    public int RemainingMilliseconds => Options.TotalTimeLimitMilliseconds == 0 ? int.MaxValue :
        (int)Math.Max(0, Math.Floor(Options.TotalTimeLimitMilliseconds - Elapsed.TotalMilliseconds));

    public void Cancel() => Stop(CombatAutoStopReason.Cancelled);

    /// <summary>Recheck safety gates even between decisions or after a worker returns.</summary>
    public bool ObserveSession()
    {
        if (!IsRunning) return false;
        if (session.Revision != ExpectedRevision) return Stop(CombatAutoStopReason.StateChanged);
        if (cancellation.IsCancellationRequested) return Stop(CombatAutoStopReason.Cancelled);
        if (session.Outcome == CombatOutcome.Victory) return Stop(CombatAutoStopReason.Victory);
        if (session.Outcome == CombatOutcome.Defeat) return Stop(CombatAutoStopReason.Defeat);
        if (Options.Mode == CombatAutoMode.OneAction && CommittedDecisions > 0)
            return Stop(CombatAutoStopReason.SingleAction);
        if (Options.Mode == CombatAutoMode.UntilNextTurn && session.Turn != initialTurn)
            return Stop(CombatAutoStopReason.TurnChanged);
        if (CommittedDecisions >= Options.MaxDecisions) return Stop(CombatAutoStopReason.DecisionLimit);
        if (RemainingMilliseconds == 0) return Stop(CombatAutoStopReason.TimeLimit);
        return true;
    }

    public PreparedCombatSearch? PrepareNext()
    {
        if (!ObserveSession()) return null;
        if (pending is not null) throw new InvalidOperationException("A search is already pending.");
        int remaining = RemainingMilliseconds;
        if (remaining == 0) { Stop(CombatAutoStopReason.TimeLimit); return null; }
        var search = Options.Search with
        {
            Seed = unchecked(Options.Search.Seed + (ulong)CommittedDecisions),
            TimeLimitMilliseconds = Options.TotalTimeLimitMilliseconds == 0
                ? Options.Search.TimeLimitMilliseconds
                : Math.Min(remaining, Options.Search.TimeLimitMilliseconds == 0
                    ? 120_000 : Options.Search.TimeLimitMilliseconds)
        };
        try
        {
            pending = session.PrepareSearch(search);
            if (!ObserveSession()) return null;
            SearchesStarted++;
            return pending;
        }
        catch (InvalidOperationException ex)
        {
            Stop(CombatAutoStopReason.DecisionUnavailable, ex.Message);
            return null;
        }
        catch (Exception ex)
        {
            Stop(CombatAutoStopReason.SearchFailed, ex.Message);
            return null;
        }
    }

    public void FailSearch(PreparedCombatSearch request, Exception error)
    {
        if (!ObserveSession()) return;
        Stop(ReferenceEquals(request, pending) ? CombatAutoStopReason.SearchFailed :
            CombatAutoStopReason.InvalidReport, error.Message);
    }

    public CombatAutoStep? Accept(CombatSearchReport result)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (!ObserveSession()) return null;
        if (pending is null || !pending.Owns(result) || !session.IsCurrent(result))
        {
            Stop(CombatAutoStopReason.InvalidReport);
            return null;
        }
        pending = null;
        CompletedIterations += result.CompletedIterations;
        SimulatedActions += result.Actions;
        if (result.Cancelled) { Stop(CombatAutoStopReason.Cancelled); return null; }
        if (result.Recommendation is not CombatAction action)
        {
            Stop(CombatAutoStopReason.NoRecommendation, result.StopReason);
            return null;
        }
        var row = result.RootActions.FirstOrDefault(r => r.Action == action && r.Recommended);
        if (row is null)
        {
            Stop(CombatAutoStopReason.InvalidReport);
            return null;
        }
        int turn = session.Turn;
        // Last gate before the atomic real action. An in-progress action is not interrupted.
        if (!ObserveSession()) return null;
        try
        {
            if (!session.TryApplyRecommendation(result, automatic: true))
            {
                Stop(CombatAutoStopReason.RejectedRecommendation);
                return null;
            }
        }
        catch (Exception ex)
        {
            Stop(CombatAutoStopReason.ActionFailed, ex.Message);
            return null;
        }
        ExpectedRevision = session.Revision;
        CommittedDecisions++;
        if (result.UsedVisitsFallback) VisitsFallbacks++;
        ObserveSession();
        return new CombatAutoStep(turn, action, row.Label, result);
    }
}
