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

        var insertableAddresses = addresses
            .Where(address => address.WasteVolumeLitresPerVisit * problem.Rules.WasteCompressionRatio
                <= problem.Rules.TruckCapacityLitresAfterCompaction)
            .ToArray();

        var availableActions = new List<int>();
        if (insertableAddresses.Length > 0 && usableRoutes.Length > 0)
        {
            availableActions.Add(0);
        }

        if (removableStops.Length > 0)
        {
            availableActions.Add(1);
        }

        if (removableStops.Length > 0 && usableRoutes.Length > 1)
        {
            availableActions.Add(2);
        }

        if (availableActions.Count == 0)
        {
            return new NoOpMove();
        }

        // De move types wijzigen elk een klein deel van het plan, zodat de solver die kan terugdraaien.
        var action = availableActions[random.Next(availableActions.Count)];

        if (action == 0)
        {
            var address = insertableAddresses[random.Next(insertableAddresses.Length)];
            var route = usableRoutes[random.Next(usableRoutes.Length)];
            var addressVolume = address.WasteVolumeLitresPerVisit
                * problem.Rules.WasteCompressionRatio;
            var insertStartsNewTrip = GetCurrentTripVolume(problem, route) + addressVolume
                > problem.Rules.TruckCapacityLitresAfterCompaction;
            var position = route.IntermediateAddressIds.Count;
            return new InsertAddressMove(route, position, address.Id, address.Id, insertStartsNewTrip);
        }

        if (action == 1 && removableStops.Length > 0)
        {
            var stop = removableStops[random.Next(removableStops.Length)];
            return new RemoveAddressMove(stop.route, stop.position, stop.addressId, stop.addressId);
        }

        // Kies een andere route; start daarin zo nodig een verse trip.
        var source = removableStops[random.Next(removableStops.Length)];
        var destinations = usableRoutes
            .Where(route => !ReferenceEquals(route, source.route))
            .ToArray();
        var target = destinations[random.Next(destinations.Length)];
        var relocatedAddressVolume = problem.AddressesById[source.addressId].WasteVolumeLitresPerVisit
            * problem.Rules.WasteCompressionRatio;
        var relocateStartsNewTrip = GetCurrentTripVolume(problem, target) + relocatedAddressVolume
            > problem.Rules.TruckCapacityLitresAfterCompaction;
        var targetPosition = target.IntermediateAddressIds.Count;
        return new RelocateAddressMove(
            source.route,
            source.position,
            target,
            targetPosition,
            source.addressId,
            relocateStartsNewTrip);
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