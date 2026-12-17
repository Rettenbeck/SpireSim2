using SpireSim2.Core;
using SpireSim2.GameData;
using SpireSim2.Search;

internal static class InformationDiagnosticsExperiment
{
    // Same 12-card deck and enemy stats as D; the pending case is a controlled setup,
    // not a claim about a naturally drawn opening. No actual combat policy evaluation.
    internal static CombatState Create(CombatSimulator sim, ulong world, bool pending)
    {
        var root = new CombatState(world);
        root.CreateCreature(EntityType.Player, 0, 80);
        for (int i = 0; i < 3; i++) root.CreateCreature(EntityType.Enemy, 0, 40);
        int pact = -1;
        foreach (var id in new[] { CardId.Strike, CardId.Strike, CardId.Strike, CardId.Strike,
            CardId.Defend, CardId.Defend, CardId.Defend, CardId.Bash, CardId.ShrugItOff,
            CardId.BurningPact, CardId.SwordBoomerang, CardId.FeelNoPain })
        {
            int card = root.CreateCard((int)id, PileType.Draw);
            if (id == CardId.BurningPact) pact = card;
        }
        root.ShuffleDrawPile();
        if (pending) { root.MoveCard(pact, PileType.None); root.MoveCard(pact, PileType.Draw); }
        sim.StartCombat(root);
        if (pending) sim.ApplyAction(root, new(ActionType.PlayCard, pact));
        if (!InformationKey.Supports(root) || pending != (root.PendingDecision.Type != DecisionType.None))
            throw new InvalidOperationException("Unexpected diagnostic context");
        return root;
    }

    public static void Run(string[] args)
    {
        bool quick = args.Contains("--quick");
        bool reference = args.Contains("--reference-key");
        var mode = reference ? InformationKeyMode.ReferenceString : InformationKeyMode.Compact;
        bool fresh = args.Contains("--fresh-sampling");
        var sampling = fresh ? WorldSamplingMode.FreshClone : WorldSamplingMode.Reusable;
        string suffix = (reference ? "-reference" : "") + (fresh ? "-fresh" : "") + (quick ? "-quick" : "");
        using var summary = new StreamWriter($"information-diagnostics{suffix}.csv");
        using var depths = new StreamWriter($"information-depths{suffix}.csv");
        using var edges = new StreamWriter($"information-root-edges{suffix}.csv");
        summary.WriteLine("Context,WorldSeed,SearchSeed,Budget,RootLegalActions,RootDrawCount,Completed,Incomplete,StopReason,Wins,Losses,RecommendationType,RecommendationCardId,RecommendationTargetId,MeanFitness,Nodes,SearchActions,Samples,TreeActions,RolloutActions,KeyCalls,KeyHits,KeyMisses,KeyCharacters,TerminalTransitions,UnsupportedTransitions,RolloutCalls,MaxTreeDepth,ZeroVisitNodes,OneVisitNodes,ProjectionEligible,IdentityGroups,UnorderedHandGroups,PlainMs,InstrumentedMs,ProjectionRunMs,SampleMs,TreeActionMs,KeyMs,LookupMs,ExpansionMs,RolloutMs,KeyMode,KeyIntegers,SamplingMode");
        depths.WriteLine("Context,WorldSeed,SearchSeed,Budget,Depth,Nodes,ZeroVisitNodes,OneVisitNodes,NodeVisits,Edges,VisitedEdges,EdgeVisits,Outcomes,MultiOutcomeEdges,MaxOutcomesPerEdge,MaxNodeVisits,ProjectionEligible,IdentityGroups,UnorderedHandGroups");
        edges.WriteLine("Context,WorldSeed,SearchSeed,Budget,ActionType,CardId,CardDefinition,TargetId,Visits,MeanFitness,Outcomes,MaxOutcomeVisits,ProjectionEligible,IdentityGroups,UnorderedHandGroups");

        var sim = new CombatSimulator(StarterData.Create());
        var search = new InformationSetMonteCarloTreeSearch(sim);
        var eval = new HpEvaluator();
        const ulong searchSeed = 123;
        foreach (int world in Enumerable.Range(50, quick ? 1 : 2))
        foreach (bool pending in new[] { false, true })
        {
            string context = pending ? "Pending" : "Opening";
            var root = Create(sim, (ulong)world, pending);
            var observation = new CombatObservation(sim, root);
            var warm = new InformationSearchRequest(observation, new(64), eval, searchSeed) { KeyMode = mode, SamplingMode = sampling };
            search.Search(warm); search.SearchWithDiagnostics(warm); search.SearchWithDiagnostics(warm, true);
            foreach (int budget in quick ? new[] { 600 } : new[] { 600, 6000, 30000 })
            {
                var request = new InformationSearchRequest(observation, new(budget, MaxActions: 512L * budget), eval, searchSeed) { KeyMode = mode, SamplingMode = sampling };
                var plain = search.Search(request);
                var timed = search.SearchWithDiagnostics(request);
                var projected = search.SearchWithDiagnostics(request, inspectCardIdentity: true);
                CheckEqual(plain, timed.Result); CheckEqual(plain, projected.Result);
                CheckAccounting(timed); CheckAccounting(projected);
                if (timed.KeyCalls != projected.KeyCalls || timed.KeyHits != projected.KeyHits ||
                    timed.TreeActions != projected.TreeActions || timed.RolloutActions != projected.RolloutActions)
                    throw new InvalidOperationException("Projection changed search work");
                var d = timed;
                var r = plain;
                var row = FormattableString.Invariant($"{context},{world},{searchSeed},{budget}");
                summary.WriteLine(row + "," + FormattableString.Invariant($"{observation.LegalActions.Length},{observation.DrawCount},{r.CompletedIterations},{r.IncompleteIterations},{r.StopReason},{r.Wins},{r.Losses},{r.Recommendation?.Type},{r.Recommendation?.CardId},{r.Recommendation?.TargetId},{r.MeanFitness:R},{r.Nodes},{r.Actions},{d.Samples},{d.TreeActions},{d.RolloutActions},{d.KeyCalls},{d.KeyHits},{d.KeyMisses},{d.KeyCharacters},{d.TerminalTransitions},{d.UnsupportedTransitions},{d.RolloutCalls},{d.MaxTreeDepth},{projected.Depths.Sum(x => x.ZeroVisitNodes)},{projected.Depths.Sum(x => x.OneVisitNodes)},{projected.Depths.Sum(x => x.ProjectionEligible)},{projected.Depths.Sum(x => x.IdentityGroups)},{projected.Depths.Sum(x => x.UnorderedHandGroups)},{r.Elapsed.TotalMilliseconds:R},{d.Result.Elapsed.TotalMilliseconds:R},{projected.Result.Elapsed.TotalMilliseconds:R},{d.SampleTime.TotalMilliseconds:R},{d.TreeActionTime.TotalMilliseconds:R},{d.KeyTime.TotalMilliseconds:R},{d.LookupTime.TotalMilliseconds:R},{d.ExpansionTime.TotalMilliseconds:R},{d.RolloutTime.TotalMilliseconds:R},{d.KeyMode},{d.KeyIntegers},{d.SamplingMode}"));
                foreach (var x in projected.Depths)
                    depths.WriteLine(row + "," + FormattableString.Invariant($"{x.Depth},{x.Nodes},{x.ZeroVisitNodes},{x.OneVisitNodes},{x.NodeVisits},{x.Edges},{x.VisitedEdges},{x.EdgeVisits},{x.Outcomes},{x.MultiOutcomeEdges},{x.MaxOutcomesPerEdge},{x.MaxNodeVisits},{x.ProjectionEligible},{x.IdentityGroups},{x.UnorderedHandGroups}"));
                foreach (var x in projected.RootEdges)
                {
                    string card = x.Action.CardId == CombatState.InvalidEntityId ? "" : ((CardId)root.GetEntity(x.Action.CardId).DefinitionId).ToString();
                    edges.WriteLine(row + "," + FormattableString.Invariant($"{x.Action.Type},{x.Action.CardId},{card},{x.Action.TargetId},{x.Visits},{x.MeanFitness:R},{x.Outcomes},{x.MaxOutcomeVisits},{x.ProjectionEligible},{x.IdentityGroups},{x.UnorderedHandGroups}"));
                }
                summary.Flush(); depths.Flush(); edges.Flush();
                System.Console.WriteLine($"Information diagnostics: {context} world={world} budget={budget}, completed={r.CompletedIterations}, nodes={r.Nodes}, hits={d.KeyHits}/{d.KeyCalls}, depth={d.MaxTreeDepth}, stop={r.StopReason}, same results in all three modes");
            }
        }
        System.Console.WriteLine($"CSV: information-diagnostics{suffix}.csv, information-depths{suffix}.csv, information-root-edges{suffix}.csv");
    }

    internal static void CheckEqual(MctsResult a, MctsResult b)
    {
        if (a.Recommendation != b.Recommendation || a.MeanFitness != b.MeanFitness ||
            !a.RootActions.SequenceEqual(b.RootActions) || a.CompletedIterations != b.CompletedIterations ||
            a.IncompleteIterations != b.IncompleteIterations || a.Actions != b.Actions || a.Nodes != b.Nodes ||
            a.Wins != b.Wins || a.Losses != b.Losses || a.StopReason != b.StopReason)
            throw new InvalidOperationException("Deterministic search results differ");
    }

    internal static void CheckAccounting(InformationSearchDiagnostics d)
    {
        if (d.Samples != d.Result.CompletedIterations + d.Result.IncompleteIterations ||
            d.TreeActions + d.RolloutActions != d.Result.Actions ||
            d.KeyCalls + d.TerminalTransitions + d.UnsupportedTransitions != d.TreeActions ||
            d.KeyHits + d.KeyMisses != d.KeyCalls || d.KeyMisses != d.Result.Nodes - 1 ||
            d.Depths.Sum(x => x.Nodes) != d.Result.Nodes || d.Depths.Sum(x => x.Outcomes) != d.KeyMisses ||
            d.RootEdges.Sum(x => x.Visits) != d.Result.CompletedIterations ||
            d.Depths.Any(x => x.UnorderedHandGroups > x.IdentityGroups || x.IdentityGroups > x.ProjectionEligible || x.ProjectionEligible > x.Outcomes))
            throw new InvalidOperationException("Diagnostic count mismatch");
    }
    internal static void CheckTreeAgreement(InformationSearchDiagnostics a, InformationSearchDiagnostics b)
    {
        CheckEqual(a.Result, b.Result);
        CheckAccounting(a);
        CheckAccounting(b);
        if (a.Samples != b.Samples || a.TreeActions != b.TreeActions || a.RolloutActions != b.RolloutActions ||
            a.KeyCalls != b.KeyCalls || a.KeyHits != b.KeyHits || a.KeyMisses != b.KeyMisses ||
            a.TerminalTransitions != b.TerminalTransitions || a.UnsupportedTransitions != b.UnsupportedTransitions ||
            a.RolloutCalls != b.RolloutCalls || a.MaxTreeDepth != b.MaxTreeDepth ||
            !a.Depths.SequenceEqual(b.Depths) || !a.RootEdges.SequenceEqual(b.RootEdges))
            throw new InvalidOperationException("Deterministic tree statistics differ");
    }
}
