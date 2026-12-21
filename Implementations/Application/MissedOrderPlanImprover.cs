using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

public sealed class MissedOrderPlanImprover
{
    private sealed record VisitPlacement(
        CollectionDay Day,
        int TruckId,
        CollectionRoute? ExistingRoute,
        List<int> Stops,
        double AddedMinutes);

    public int InsertProfitableMissedOrders(ProblemInstance problem, CollectionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(plan);

        var candidates = problem.AddressesById.Values
            .Where(address => !IsCorrectlyServed(problem, plan, address))
            .OrderByDescending(address => GetAvoidedPenalty(problem, address))
            .ToArray();
        var insertedCount = 0;

        foreach (var address in candidates)
        {
            var currentDays = GetVisitedDays(plan, address.Id);
            var bestPlacements = FindBestPatternPlacements(problem, plan, address, currentDays);
            if (bestPlacements is null)
            {
                continue;
            }

            var totalAddedMinutes = bestPlacements.Sum(placement => placement.AddedMinutes);
            if (totalAddedMinutes >= GetAvoidedPenalty(problem, address))
            {
                continue;
            }

            foreach (var placement in bestPlacements)
            {
                var route = placement.ExistingRoute;
                if (route is null)
                {
                    route = new CollectionRoute(placement.Day, placement.TruckId, []);
                    plan.Routes.Add(route);
                }

                route.IntermediateAddressIds.Clear();
                route.IntermediateAddressIds.AddRange(placement.Stops);
            }

            plan.SkippedAddressIds.Remove(address.Id);
            plan.SkippedAddressReasons.Remove(address.Id);
            insertedCount++;
        }

        return insertedCount;
    }

    private static IReadOnlyList<VisitPlacement>? FindBestPatternPlacements(
        ProblemInstance problem,
        CollectionPlan plan,
        Address address,
        IReadOnlySet<CollectionDay> currentDays)
    {
        var frequencyRule = problem.Rules.PickupFrequencyRules
            .FirstOrDefault(rule => rule.VisitsPerWeek == address.RequiredVisitsPerWeek);
        if (frequencyRule is null)
        {
            return null;
        }

        IReadOnlyList<VisitPlacement>? bestPattern = null;
        var bestPatternCost = double.PositiveInfinity;

        foreach (var pattern in frequencyRule.AllowedPatterns)
        {
            if (!currentDays.IsSubsetOf(pattern.Days))
            {
                continue;
            }

            var placements = new List<VisitPlacement>();
            var feasible = true;
            foreach (var day in pattern.Days.Except(currentDays).Order())
            {
                var placement = FindBestPlacement(problem, plan, address, day);
                if (placement is null)
                {
                    feasible = false;
                    break;
                }

                placements.Add(placement);
            }

            if (feasible && placements.Sum(placement => placement.AddedMinutes) < bestPatternCost)
            {
                bestPattern = placements;
                bestPatternCost = placements.Sum(placement => placement.AddedMinutes);
            }
        }

        return bestPattern;
    }

    private static VisitPlacement? FindBestPlacement(
        ProblemInstance problem,
        CollectionPlan plan,
        Address address,
        CollectionDay day)
    {
        VisitPlacement? bestPlacement = null;

        for (var truckId = 0; truckId < problem.Rules.TruckCount; truckId++)
        {
            var route = plan.Routes.FirstOrDefault(candidate =>
                candidate.Day == day && candidate.TruckId == truckId);
            var originalStops = route is null
                ? []
                : new List<int>(route.IntermediateAddressIds);
            var originalDuration = route is null
                ? 0
                : RouteTimeCalculator.GetDurationMinutes(problem, route);
            var insertionPositions = GetSamplePositions(originalStops.Count);

            foreach (var position in insertionPositions)
            {
                Consider(position, false);
                if (position > 0 && originalStops[position - 1] != 0)
                {
                    Consider(position, true);
                }
            }

            void Consider(int position, bool startNewTrip)
            {
                var stops = new List<int>(originalStops);
                if (startNewTrip)
                {
                    stops.Insert(position, 0);
                    stops.Insert(position + 1, address.Id);
                }
                else
                {
                    stops.Insert(position, address.Id);
                }

                if (!HasValidTripCapacity(problem, stops))
                {
                    return;
                }

                var candidateRoute = new CollectionRoute(day, truckId, stops);
                var duration = RouteTimeCalculator.GetDurationMinutes(problem, candidateRoute);
                if (duration > RouteTimeCalculator.GetMaximumShiftMinutes(problem))
                {
                    return;
                }

                var addedMinutes = duration - originalDuration;
                if (bestPlacement is null || addedMinutes < bestPlacement.AddedMinutes)
                {
                    bestPlacement = new VisitPlacement(day, truckId, route, stops, addedMinutes);
                }
            }
        }

        return bestPlacement;
    }

    private static int[] GetSamplePositions(int stopCount)
    {
        var positions = new SortedSet<int> { 0, stopCount };
        var samples = Math.Min(8, stopCount + 1);
        for (var sample = 1; sample < samples; sample++)
        {
            positions.Add((int)Math.Round((double)sample * stopCount / samples));
        }

        return positions.ToArray();
    }

    private static bool HasValidTripCapacity(ProblemInstance problem, IReadOnlyList<int> stops)
    {
        var tripVolume = 0d;
        foreach (var addressId in stops)
        {
            if (addressId == 0)
            {
                if (tripVolume > problem.Rules.TruckCapacityLitresAfterCompaction)
                {
                    return false;
                }

                tripVolume = 0;
                continue;
            }

            tripVolume += problem.AddressesById[addressId].WasteVolumeLitresPerVisit
                * problem.Rules.WasteCompressionRatio;
            if (tripVolume > problem.Rules.TruckCapacityLitresAfterCompaction)
            {
                return false;
            }
        }

        return true;
    }

    private static double GetAvoidedPenalty(ProblemInstance problem, Address address)
    {
        return problem.Rules.IncorrectServicePenaltyMultiplier
            * address.RequiredVisitsPerWeek
            * address.ServiceDuration.TotalMinutes;
    }

    private static HashSet<int> GetVisitedIds(CollectionPlan plan)
    {
        return plan.Routes
            .SelectMany(route => route.IntermediateAddressIds)
            .Where(addressId => addressId != 0)
            .ToHashSet();
    }

    private static bool IsCorrectlyServed(
        ProblemInstance problem,
        CollectionPlan plan,
        Address address)
    {
        var visitCount = plan.Routes
            .Sum(route => route.IntermediateAddressIds.Count(id => id == address.Id));
        if (visitCount != address.RequiredVisitsPerWeek)
        {
            return false;
        }

        var visitedDays = GetVisitedDays(plan, address.Id);
        var rule = problem.Rules.PickupFrequencyRules
            .FirstOrDefault(item => item.VisitsPerWeek == address.RequiredVisitsPerWeek);

        return rule?.AllowedPatterns.Any(pattern => visitedDays.SetEquals(pattern.Days)) == true;
    }

    private static HashSet<CollectionDay> GetVisitedDays(CollectionPlan plan, int addressId)
    {
        return plan.Routes
            .Where(route => route.IntermediateAddressIds.Contains(addressId))
            .Select(route => route.Day)
            .ToHashSet();
    }
}
