using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Implementations.Application.Moves;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

/// <summary>Kiest een willekeurige eenvoudige buurbeweging voor een plan.</summary>
public sealed class RandomPlanMoveFactory : IPlanMoveFactory
{
    public IPlanMove CreateRandomMove(
        ProblemInstance problem,
        CollectionPlan currentPlan,
        Random random)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(currentPlan);
        ArgumentNullException.ThrowIfNull(random);

        var addresses = problem.AddressesById.Values.ToArray();
        if (addresses.Length == 0)
        {
            return new NoOpMove();
        }

        var usableRoutes = currentPlan.Routes
            .Where(route => problem.Rules.OperatingDays.Contains(route.Day))
            .ToArray();

        if (usableRoutes.Length == 0)
        {
            return new NoOpMove();
        }

        var removableStops = usableRoutes
            .SelectMany(route => route.IntermediateAddressIds
                .Select((addressId, position) => (route, position, addressId)))
            .Where(stop => stop.addressId != 0
                && !(stop.position > 0
                    && stop.position + 1 < stop.route.IntermediateAddressIds.Count
                    && stop.route.IntermediateAddressIds[stop.position - 1] == 0
                    && stop.route.IntermediateAddressIds[stop.position + 1] == 0))
            .ToArray();
        var removableAddressIds = removableStops
            .Select(stop => stop.addressId)
            .Distinct()
            .Where(addressId => removableStops
                .Where(stop => stop.addressId == addressId)
                .All(stop => !(stop.position > 0
                    && stop.position + 1 < stop.route.IntermediateAddressIds.Count
                    && stop.route.IntermediateAddressIds[stop.position - 1] == 0
                    && stop.route.IntermediateAddressIds[stop.position + 1] == 0)))
            .ToArray();

        var actions = new List<IPlanMove>();
        if (TryCreateInsert(problem, currentPlan, addresses, usableRoutes, random) is { } insertMove)
        {
            actions.Add(insertMove);
        }

        if (removableAddressIds.Length > 0)
        {
            var addressId = removableAddressIds[random.Next(removableAddressIds.Length)];
            var visits = usableRoutes
                .SelectMany(route => route.IntermediateAddressIds
                    .Select((candidateId, position) => (Route: route, Position: position, AddressId: candidateId)))
                .Where(visit => visit.AddressId == addressId)
                .Select(visit => (visit.Route, visit.Position))
                .ToArray();
            actions.Add(new RemoveAddressVisitsMove(addressId, visits));
        }

        if (TryCreateRelocate(problem, currentPlan, usableRoutes, removableStops, random) is { } relocateMove)
        {
            actions.Add(relocateMove);
        }

        if (TryCreateTwoOpt(usableRoutes, random) is { } twoOptMove)
        {
            actions.Add(twoOptMove);
        }

        return SelectWeightedMove(actions, random);
    }

    private static IPlanMove SelectWeightedMove(IReadOnlyList<IPlanMove> actions, Random random)
    {
        if (actions.Count == 0)
        {
            return new NoOpMove();
        }

        var totalWeight = actions.Sum(GetMoveWeight);
        var selection = random.Next(totalWeight);
        foreach (var action in actions)
        {
            selection -= GetMoveWeight(action);
            if (selection < 0)
            {
                return action;
            }
        }

        return actions[^1];
    }

    private static int GetMoveWeight(IPlanMove move) => move switch
    {
        RemoveAddressVisitsMove => 1,
        InsertAddressMove => 3,
        RelocateAddressMove => 2,
        TwoOptMove => 2,
        _ => 1
    };

    private static IPlanMove? TryCreateTwoOpt(CollectionRoute[] routes, Random random)
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            var route = routes[random.Next(routes.Length)];
            var tripRanges = new List<(int Start, int End)>();
            var tripStart = 0;

            for (var position = 0; position <= route.IntermediateAddressIds.Count; position++)
            {
                if (position < route.IntermediateAddressIds.Count
                    && route.IntermediateAddressIds[position] != 0)
                {
                    continue;
                }

                var tripEnd = position - 1;
                if (tripEnd - tripStart >= 1)
                {
                    tripRanges.Add((tripStart, tripEnd));
                }

                tripStart = position + 1;
            }

            if (tripRanges.Count == 0)
            {
                continue;
            }

            var (start, end) = tripRanges[random.Next(tripRanges.Count)];
            var firstPosition = random.Next(start, end);
            var lastPosition = random.Next(firstPosition + 1, end + 1);
            return new TwoOptMove(route, firstPosition, lastPosition);
        }

        return null;
    }

    private static IPlanMove? TryCreateInsert(
        ProblemInstance problem,
        CollectionPlan plan,
        Address[] addresses,
        CollectionRoute[] routes,
        Random random)
    {
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var address = addresses[random.Next(addresses.Length)];
            var route = routes[random.Next(routes.Length)];
            var currentVolume = address.WasteVolumeLitresPerVisit * problem.Rules.WasteCompressionRatio;
            if (currentVolume > problem.Rules.TruckCapacityLitresAfterCompaction
                || !CanAddVisitOnDay(problem, plan, address, route.Day))
            {
                continue;
            }

            var insertion = FindBestInsertion(problem, route, address, random);
            if (insertion is null)
            {
                continue;
            }

            return new InsertAddressMove(
                route,
                insertion.Value.Position,
                address.Id,
                address.Id,
                insertion.Value.StartNewTrip);
        }

        return null;
    }

    private static (int Position, bool StartNewTrip, double AddedMinutes)? FindBestInsertion(
        ProblemInstance problem,
        CollectionRoute route,
        Address address,
        Random random)
    {
        var best = ((int Position, bool StartNewTrip, double AddedMinutes)?)null;
        var originalMinutes = RouteTimeCalculator.GetDurationMinutes(problem, route);
        var addressVolume = address.WasteVolumeLitresPerVisit * problem.Rules.WasteCompressionRatio;

        var candidatePositions = new HashSet<int> { 0, route.IntermediateAddressIds.Count };
        for (var attempt = 0; attempt < 6; attempt++)
        {
            candidatePositions.Add(random.Next(route.IntermediateAddressIds.Count + 1));
        }

        foreach (var position in candidatePositions)
        {
            var ordinaryStops = new List<int>(route.IntermediateAddressIds);
            ordinaryStops.Insert(position, address.Id);
            ConsiderCandidate(ordinaryStops, position, false);

            if (position == 0 || route.IntermediateAddressIds[position - 1] != 0)
            {
                var newTripStops = new List<int>(route.IntermediateAddressIds);
                newTripStops.Insert(position, 0);
                newTripStops.Insert(position + 1, address.Id);
                ConsiderCandidate(newTripStops, position, true);
            }
        }

        return best;

        void ConsiderCandidate(List<int> stops, int position, bool startNewTrip)
        {
            if (!HasValidTripCapacity(problem, stops))
            {
                return;
            }

            var candidateRoute = route with { IntermediateAddressIds = stops };
            var duration = RouteTimeCalculator.GetDurationMinutes(problem, candidateRoute);
            if (duration > RouteTimeCalculator.GetMaximumShiftMinutes(problem))
            {
                return;
            }

            var addedMinutes = duration - originalMinutes;
            if (best is null || addedMinutes < best.Value.AddedMinutes)
            {
                best = (position, startNewTrip, addedMinutes);
            }
        }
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

    private static IPlanMove? TryCreateRelocate(
        ProblemInstance problem,
        CollectionPlan plan,
        CollectionRoute[] routes,
        (CollectionRoute route, int position, int addressId)[] stops,
        Random random)
    {
        if (routes.Length < 2 || stops.Length == 0)
        {
            return null;
        }

        for (var attempt = 0; attempt < 64; attempt++)
        {
            var source = stops[random.Next(stops.Length)];
            var target = routes[random.Next(routes.Length)];
            if (ReferenceEquals(source.route, target)
                || !CanRelocateVisitToDay(problem, plan, source, target.Day))
            {
                continue;
            }

            var addressVolume = problem.AddressesById[source.addressId].WasteVolumeLitresPerVisit
                * problem.Rules.WasteCompressionRatio;
            if (addressVolume > problem.Rules.TruckCapacityLitresAfterCompaction)
            {
                continue;
            }

            var startNewTrip = GetCurrentTripVolume(problem, target) + addressVolume
                > problem.Rules.TruckCapacityLitresAfterCompaction;
            return new RelocateAddressMove(
                source.route,
                source.position,
                target,
                target.IntermediateAddressIds.Count,
                source.addressId,
                startNewTrip);
        }

        return null;
    }

    private static bool CanAddVisitOnDay(
        ProblemInstance problem,
        CollectionPlan plan,
        Address address,
        CollectionDay newDay)
    {
        var existingRoutes = plan.Routes
            .Where(route => route.IntermediateAddressIds.Contains(address.Id))
            .ToArray();
        if (existingRoutes.Length >= address.RequiredVisitsPerWeek
            || existingRoutes.Any(route => route.Day == newDay))
        {
            return false;
        }

        var visitedDays = existingRoutes.Select(route => route.Day).Append(newDay).ToHashSet();
        var rule = problem.Rules.PickupFrequencyRules
            .FirstOrDefault(item => item.VisitsPerWeek == address.RequiredVisitsPerWeek);

        return rule?.AllowedPatterns.Any(pattern => visitedDays.All(pattern.Days.Contains)) == true;
    }

    private static bool CanRelocateVisitToDay(
        ProblemInstance problem,
        CollectionPlan plan,
        (CollectionRoute route, int position, int addressId) source,
        CollectionDay newDay)
    {
        var address = problem.AddressesById[source.addressId];
        var otherRoutes = plan.Routes
            .Where(route => !ReferenceEquals(route, source.route)
                && route.IntermediateAddressIds.Contains(source.addressId))
            .ToArray();
        if (otherRoutes.Any(route => route.Day == newDay))
        {
            return false;
        }

        var visitedDays = otherRoutes.Select(route => route.Day).Append(newDay).ToHashSet();
        var rule = problem.Rules.PickupFrequencyRules
            .FirstOrDefault(item => item.VisitsPerWeek == address.RequiredVisitsPerWeek);

        return rule?.AllowedPatterns.Any(pattern => visitedDays.All(pattern.Days.Contains)) == true;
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