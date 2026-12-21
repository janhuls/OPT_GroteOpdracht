using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

internal static class RouteTimeCalculator
{
    public static double GetDurationMinutes(ProblemInstance problem, CollectionRoute route)
    {
        var durationMinutes = 0d;
        var previousNodeId = problem.Rules.DepotNodeId;
        var hasStops = false;
        var endsAtDump = false;

        foreach (var addressId in route.IntermediateAddressIds)
        {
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
                previousNodeId,
                problem.Rules.DepotNodeId);
            durationMinutes += problem.Rules.DumpDuration.TotalMinutes;
        }

        return durationMinutes;
    }

    public static double GetMaximumShiftMinutes(ProblemInstance problem)
    {
        return (problem.Rules.ShiftEnd.ToTimeSpan() - problem.Rules.ShiftStart.ToTimeSpan()).TotalMinutes;
    }

    public static bool IsWithinShift(ProblemInstance problem, CollectionRoute route)
    {
        return GetDurationMinutes(problem, route) <= GetMaximumShiftMinutes(problem);
    }
}
