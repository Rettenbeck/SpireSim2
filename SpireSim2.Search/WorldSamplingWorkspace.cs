using SpireSim2.Core;

namespace SpireSim2.Search;

// One workspace per serial search/worker. Sample returns a borrowed mutable state
// valid until the next call. It may be simulated in place but must not be stored
// in a tree, result or evaluator. Public CombatObservation.Sample remains owned.
internal sealed class WorldSamplingWorkspace
{
    private readonly CombatState working = new();
    private int[] shuffle = Array.Empty<int>();

    internal CombatState Sample(CombatObservation observation, ulong seed)
    {
        if (shuffle.Length < observation.DrawCount)
            Array.Resize(ref shuffle, observation.DrawCount);
        observation.SampleInto(seed, working, shuffle);
        return working;
    }
}
