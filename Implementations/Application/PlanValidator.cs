using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

public sealed class PlanValidator
{
    public IReadOnlyList<string> Validate(ProblemInstance problem, CollectionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(plan);

        var errors = new List<string>();
        var visitedOrdersByDay = new HashSet<(int AddressId, CollectionDay Day)>();
        var maximumShiftMinutes = RouteTimeCalculator.GetMaximumShiftMinutes(problem);

        foreach (var route in plan.Routes)
        {
            if (route.TruckId < 0 || route.TruckId >= problem.Rules.TruckCount)
            {
                errors.Add($"Ongeldig trucknummer {route.TruckId} op {route.Day}.");
            }

            if (!problem.Rules.OperatingDays.Contains(route.Day))
            {
                errors.Add($"Truck {route.TruckId + 1} rijdt op niet-toegestane dag {route.Day}.");
            }

            var tripVolume = 0d;
            var previousWasDepot = false;

            foreach (var addressId in route.IntermediateAddressIds)
            {
                if (addressId == 0)
                {
                    if (previousWasDepot)
                    {
                        errors.Add($"Twee opeenvolgende stortstops in de route van truck {route.TruckId + 1} op {route.Day}.");
                    }

                    CheckTripCapacity(problem, route, tripVolume, errors);
                    tripVolume = 0;
                    previousWasDepot = true;
                    continue;
                }

                previousWasDepot = false;
                if (!problem.AddressesById.TryGetValue(addressId, out var address))
                {
                    errors.Add($"Onbekend order-ID {addressId} in de route van truck {route.TruckId + 1} op {route.Day}.");
                    continue;
                }

                if (!visitedOrdersByDay.Add((addressId, route.Day)))
                {
                    errors.Add($"Order {addressId} wordt meer dan eens bezocht op {route.Day}.");
                }

                tripVolume += address.WasteVolumeLitresPerVisit * problem.Rules.WasteCompressionRatio;
            }

            CheckTripCapacity(problem, route, tripVolume, errors);

            var durationMinutes = RouteTimeCalculator.GetDurationMinutes(problem, route);
            if (durationMinutes > maximumShiftMinutes)
            {
                errors.Add(
                    $"Truck {route.TruckId + 1} op {route.Day}: {durationMinutes:F2} minuten is langer dan de limiet van {maximumShiftMinutes:F2} minuten.");
            }
        }

        CheckVisitPatterns(problem, plan, errors);
        return errors;
    }

    // De checker keurt een order af die wel, maar niet volgens een toegestaan patroon wordt bezocht.
    private static void CheckVisitPatterns(ProblemInstance problem, CollectionPlan plan, ICollection<string> errors)
    {
        var daysByAddress = plan.Routes
            .SelectMany(route => route.IntermediateAddressIds.Select(addressId => (addressId, route.Day)))
            .Where(visit => problem.AddressesById.ContainsKey(visit.addressId))
            .ToLookup(visit => visit.addressId, visit => visit.Day);

        foreach (var visits in daysByAddress)
        {
            var frequency = problem.AddressesById[visits.Key].RequiredVisitsPerWeek;
            var rule = problem.Rules.PickupFrequencyRules.FirstOrDefault(item => item.VisitsPerWeek == frequency);
            if (visits.Count() != frequency
                || rule?.AllowedPatterns.Any(pattern => pattern.Days.SetEquals(visits)) != true)
            {
                errors.Add($"Order {visits.Key} ({frequency}x per week) is ingepland op: {string.Join(", ", visits)}.");
            }
        }
    }

    private static void CheckTripCapacity(
        ProblemInstance problem,
        CollectionRoute route,
        double tripVolume,
        ICollection<string> errors)
    {
        if (tripVolume > problem.Rules.TruckCapacityLitresAfterCompaction)
        {
            errors.Add(
                $"Truck {route.TruckId + 1} op {route.Day}: trip heeft {tripVolume:F0} liter gecomprimeerd afval; maximum is {problem.Rules.TruckCapacityLitresAfterCompaction:F0} liter.");
        }
    }
}
