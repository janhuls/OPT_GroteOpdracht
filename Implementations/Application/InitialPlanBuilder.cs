using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

/// <summary>Bouwt een toegestane startplan voordat simulated annealing begint.</summary>
public sealed class InitialPlanBuilder : IInitialPlanBuilder
{
    public CollectionPlan Build(ProblemInstance problem)
    {
        ArgumentNullException.ThrowIfNull(problem);

        var plan = new CollectionPlan();

        var orderedAddresses = problem.AddressesById.Values
            .OrderByDescending(address =>
                MissedOrderOpportunityAnalyzer.EstimateStandaloneNetBenefit(problem, address))
            .ThenBy(address => address.Id);

        foreach (var address in orderedAddresses)
        {
            // Zoek alleen patronen met precies de gevraagde frequentie en toegestane werkdagen.
            var rule = problem.Rules.PickupFrequencyRules
                .FirstOrDefault(item => item.VisitsPerWeek == address.RequiredVisitsPerWeek);

            var pattern = rule?.AllowedPatterns
                .Select(item => item.Days
                    .Where(problem.Rules.OperatingDays.Contains)
                    .ToArray())
                .FirstOrDefault(days => days.Length == address.RequiredVisitsPerWeek);

            if (pattern is null)
            {
                MarkSkipped(plan, address.Id, PlanSkipReason.NoAllowedPickupPattern);
                continue;
            }

            var assignments = new List<(CollectionDay Day, int TruckId, bool StartNewTrip)>();
            var canScheduleAllVisits = true;
            var failureReason = PlanSkipReason.ExceedsDailyShift;

            foreach (var day in pattern)
            {
                var truckAssignment = SelectTruck(plan, problem, day, address, out failureReason);
                if (truckAssignment is null)
                {
                    canScheduleAllVisits = false;
                    break;
                }

                assignments.Add((day, truckAssignment.Value.TruckId, truckAssignment.Value.StartNewTrip));
            }

            if (!canScheduleAllVisits)
            {
                MarkSkipped(plan, address.Id, failureReason);
                continue;
            }

            foreach (var (day, truckId, startNewTrip) in assignments)
            {
                var route = plan.Routes.FirstOrDefault(item =>
                    item.Day == day && item.TruckId == truckId);

                if (route is null)
                {
                    route = new CollectionRoute(day, truckId, []);
                    plan.Routes.Add(route);
                }

                if (startNewTrip)
                {
                    route.IntermediateAddressIds.Add(0);
                }

                route.IntermediateAddressIds.Add(address.Id);
                RouteSequenceOptimizer.ReorderNearestNeighbor(problem, route);
            }
        }

        foreach (var route in plan.Routes)
        {
            RouteSequenceOptimizer.Improve(problem, route);
        }

        return plan;
    }

    private static (int TruckId, bool StartNewTrip)? SelectTruck(
        CollectionPlan plan,
        ProblemInstance problem,
        CollectionDay day,
        Address address,
        out PlanSkipReason failureReason)
    {
        failureReason = PlanSkipReason.ExceedsDailyShift;
        var addressVolume = address.WasteVolumeLitresPerVisit
            * problem.Rules.WasteCompressionRatio;
        if (addressVolume > problem.Rules.TruckCapacityLitresAfterCompaction)
        {
            failureReason = PlanSkipReason.ExceedsTruckCapacity;
            return null;
        }

        (int TruckId, bool StartNewTrip, double AddedDuration)? bestOption = null;

        for (var truckId = 0; truckId < problem.Rules.TruckCount; truckId++)
        {
            var route = plan.Routes.FirstOrDefault(item =>
                item.Day == day && item.TruckId == truckId);

            var volume = route is null ? 0 : GetCurrentTripVolume(problem, route);
            var startNewTrip = volume + addressVolume > problem.Rules.TruckCapacityLitresAfterCompaction;

            var candidateStops = route is null
                ? new List<int>()
                : new List<int>(route.IntermediateAddressIds);
            if (startNewTrip)
            {
                candidateStops.Add(0);
            }

            candidateStops.Add(address.Id);
            var candidateRoute = new CollectionRoute(day, truckId, candidateStops);
            RouteSequenceOptimizer.ReorderNearestNeighbor(problem, candidateRoute);
            var duration = RouteTimeCalculator.GetDurationMinutes(problem, candidateRoute);
            var existingDuration = route is null
                ? 0
                : RouteTimeCalculator.GetDurationMinutes(problem, route);
            var addedDuration = duration - existingDuration;
            if (duration <= RouteTimeCalculator.GetMaximumShiftMinutes(problem)
                && (bestOption is null || addedDuration < bestOption.Value.AddedDuration))
            {
                bestOption = (truckId, startNewTrip, addedDuration);
            }
        }

        return bestOption is null
            ? null
            : (bestOption.Value.TruckId, bestOption.Value.StartNewTrip);
    }

    private static double GetCurrentTripVolume(ProblemInstance problem, CollectionRoute route)
    {
        var volume = 0d;
        for (var index = route.IntermediateAddressIds.Count - 1; index >= 0; index--)
        {
            var addressId = route.IntermediateAddressIds[index];
            if (addressId == 0)
            {
                break;
            }

            volume += problem.AddressesById[addressId].WasteVolumeLitresPerVisit
                * problem.Rules.WasteCompressionRatio;
        }

        return volume;
    }

    private static void MarkSkipped(CollectionPlan plan, int addressId, PlanSkipReason reason)
    {
        plan.SkippedAddressIds.Add(addressId);
        plan.SkippedAddressReasons[addressId] = reason;
    }
}