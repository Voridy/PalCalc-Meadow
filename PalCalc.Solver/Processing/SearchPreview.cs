using PalCalc.Solver.PalReference;

namespace PalCalc.Solver.Processing;

// No UI objects, parent instances or collections are retained by a preview.
// A sample is a pair under consideration, not necessarily the final parents.
internal sealed record PairSample(string Left, string Right);
internal sealed record RouteSample(int Steps, TimeSpan Effort, PairSample Parents);

internal sealed class SearchPreview
{
    private int requested;
    internal volatile PairSample Pair;
    internal volatile RouteSample Best;
    internal bool Requested => Volatile.Read(ref requested) != 0;

    internal void Reset()
    {
        Best = null;
        Pair = null;
        Volatile.Write(ref requested, 0);
    }

    internal void Request(bool newPass = false)
    {
        if (newPass) Pair = null;
        Volatile.Write(ref requested, 1);
    }

    // At most one allocation per solver status interval, across all workers.
    internal void Sample(IPalReference a, IPalReference b)
    {
        if (Interlocked.Exchange(ref requested, 0) == 1)
            Pair = new(a.Pal.InternalName, b.Pal.InternalName);
    }

    // Only the coordinator advances the terminal accumulator. The final
    // validation and pruning stages can still discard this provisional route.
    internal void Observe(IPalReference candidate)
    {
        var previous = Best;
        var effort = candidate.BreedingEffort;
        if (previous != null && (previous.Effort < effort ||
            previous.Effort == effort && previous.Steps <= candidate.NumTotalBreedingSteps)) return;
        PairSample parents = candidate is BredPalReference bred
            ? new(bred.Parent1.Pal.InternalName, bred.Parent2.Pal.InternalName)
            : null;
        Best = new(candidate.NumTotalBreedingSteps, effort, parents);
    }
}
