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

        foreach (var address in problem.AddressesById.Values)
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
                plan.SkippedAddressIds.Add(address.Id);
                continue;
            }

            var assignments = new List<(CollectionDay Day, int TruckId, bool StartNewTrip)>();
            var canScheduleAllVisits = true;

            foreach (var day in pattern)
            {
                var truckId = SelectTruck(plan, problem, day, address);
                if (truckId is null)
                {
                    canScheduleAllVisits = false;
                    break;
                }

                assignments.Add((day, truckId.Value.TruckId, truckId.Value.StartNewTrip));
            }

            if (!canScheduleAllVisits)
            {
                plan.SkippedAddressIds.Add(address.Id);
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
            }
        }

        return plan;
    }

    private static (int TruckId, bool StartNewTrip)? SelectTruck(
        CollectionPlan plan,
        ProblemInstance problem,
        CollectionDay day,
        Address address)
    {
        var addressVolume = address.WasteVolumeLitresPerVisit
            * problem.Rules.WasteCompressionRatio;
        if (addressVolume > problem.Rules.TruckCapacityLitresAfterCompaction)
        {
            return null;
        }

        (int TruckId, bool StartNewTrip, double Duration)? bestOption = null;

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
            var duration = RouteTimeCalculator.GetDurationMinutes(problem, candidateRoute);
            if (duration <= RouteTimeCalculator.GetMaximumShiftMinutes(problem)
                && (bestOption is null || duration < bestOption.Value.Duration))
            {
                bestOption = (truckId, startNewTrip, duration);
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
}