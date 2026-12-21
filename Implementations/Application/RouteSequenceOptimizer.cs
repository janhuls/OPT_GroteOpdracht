using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

internal static class RouteSequenceOptimizer
{
    public static void Improve(ProblemInstance problem, CollectionRoute route)
    {
        ReorderNearestNeighbor(problem, route);
        ImproveByTwoOpt(problem, route);
    }

    public static void ReorderNearestNeighbor(ProblemInstance problem, CollectionRoute route)
    {
        var originalStops = new List<int>(route.IntermediateAddressIds);
        var originalDuration = RouteTimeCalculator.GetDurationMinutes(problem, route);
        var optimizedStops = new List<int>();
        var tripAddressIds = new List<int>();

        foreach (var addressId in originalStops)
        {
            if (addressId == 0)
            {
                AppendNearestNeighborOrder(problem, tripAddressIds, optimizedStops);
                optimizedStops.Add(0);
                tripAddressIds.Clear();
            }
            else
            {
                tripAddressIds.Add(addressId);
            }
        }

        AppendNearestNeighborOrder(problem, tripAddressIds, optimizedStops);

        route.IntermediateAddressIds.Clear();
        route.IntermediateAddressIds.AddRange(optimizedStops);

        var optimizedDuration = RouteTimeCalculator.GetDurationMinutes(problem, route);
        if (optimizedDuration > RouteTimeCalculator.GetMaximumShiftMinutes(problem)
            || optimizedDuration >= originalDuration)
        {
            route.IntermediateAddressIds.Clear();
            route.IntermediateAddressIds.AddRange(originalStops);
        }
    }

    private static void AppendNearestNeighborOrder(
        ProblemInstance problem,
        List<int> remainingAddressIds,
        List<int> orderedAddressIds)
    {
        var candidates = new List<int>(remainingAddressIds);
        var previousNodeId = problem.Rules.DepotNodeId;

        while (candidates.Count > 0)
        {
            var bestIndex = 0;
            var bestTravelMinutes = double.PositiveInfinity;

            for (var index = 0; index < candidates.Count; index++)
            {
                var nodeId = problem.AddressesById[candidates[index]].MatrixNodeId;
                var travelMinutes = problem.Distances.GetDistanceMinutes(previousNodeId, nodeId);
                if (travelMinutes < bestTravelMinutes)
                {
                    bestIndex = index;
                    bestTravelMinutes = travelMinutes;
                }
            }

            var selectedAddressId = candidates[bestIndex];
            orderedAddressIds.Add(selectedAddressId);
            previousNodeId = problem.AddressesById[selectedAddressId].MatrixNodeId;
            candidates.RemoveAt(bestIndex);
        }
    }

    private static void ImproveByTwoOpt(ProblemInstance problem, CollectionRoute route)
    {
        for (var pass = 0; pass < 100; pass++)
        {
            var bestDuration = RouteTimeCalculator.GetDurationMinutes(problem, route);
            var bestStart = -1;
            var bestEnd = -1;
            var tripStart = 0;

            for (var position = 0; position <= route.IntermediateAddressIds.Count; position++)
            {
                if (position < route.IntermediateAddressIds.Count
                    && route.IntermediateAddressIds[position] != 0)
                {
                    continue;
                }

                var tripEnd = position - 1;
                for (var start = tripStart; start < tripEnd; start++)
                {
                    for (var end = start + 1; end <= tripEnd; end++)
                    {
                        route.IntermediateAddressIds.Reverse(start, end - start + 1);
                        var candidateDuration = RouteTimeCalculator.GetDurationMinutes(problem, route);
                        route.IntermediateAddressIds.Reverse(start, end - start + 1);

                        if (candidateDuration < bestDuration)
                        {
                            bestDuration = candidateDuration;
                            bestStart = start;
                            bestEnd = end;
                        }
                    }
                }

                tripStart = position + 1;
            }

            if (bestStart < 0)
            {
                return;
            }

            route.IntermediateAddressIds.Reverse(bestStart, bestEnd - bestStart + 1);
        }
    }
}
