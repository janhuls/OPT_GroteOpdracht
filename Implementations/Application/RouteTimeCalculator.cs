using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

internal static class RouteTimeCalculator
{
    public static double GetDurationMinutes(ProblemInstance problem, CollectionRoute route)
        => GetDurationMinutesForStops(problem, route.IntermediateAddressIds);

    public static double GetDurationMinutesForStops(
        ProblemInstance problem,
        IReadOnlyList<int> stops)
    {
        var durationMinutes = 0d;
        var previousNodeId = problem.Rules.DepotNodeId;
        var hasStops = false;
        var endsAtDump = false;

        for (var i = 0; i < stops.Count; i++)
        {
            var addressId = stops[i];
            hasStops = true;
            endsAtDump = addressId == 0;
            var nodeId = addressId == 0
                ? problem.Rules.DepotNodeId
                : problem.AddressesById[addressId].MatrixNodeId;

            durationMinutes += problem.Distances.GetDistanceMinutes(previousNodeId, nodeId);
            durationMinutes += addressId == 0
                ? problem.Rules.DumpDuration.TotalMinutes
                : problem.AddressesById[addressId].ServiceDuration.TotalMinutes;
            previousNodeId = nodeId;
        }

        if (hasStops && !endsAtDump)
        {
            durationMinutes += problem.Distances.GetDistanceMinutes(
                previousNodeId, problem.Rules.DepotNodeId);
            durationMinutes += problem.Rules.DumpDuration.TotalMinutes;
        }

        return durationMinutes;
    }

    public static double GetMaximumShiftMinutes(ProblemInstance problem) =>
        (problem.Rules.ShiftEnd.ToTimeSpan() - problem.Rules.ShiftStart.ToTimeSpan()).TotalMinutes;

    public static bool IsWithinShift(ProblemInstance problem, CollectionRoute route)
        => GetDurationMinutes(problem, route) <= GetMaximumShiftMinutes(problem);

    public static bool IsWithinShift(ProblemInstance problem, IReadOnlyList<int> stops)
        => GetDurationMinutesForStops(problem, stops) <= GetMaximumShiftMinutes(problem);
}