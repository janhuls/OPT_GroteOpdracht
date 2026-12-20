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
            .Where(stop => stop.addressId != 0)
            .ToArray();

        // De move types wijzigen elk een klein deel van het plan, zodat de solver die kan terugdraaien.
        var action = random.Next(3);

        if (action == 0)
        {
            var address = addresses[random.Next(addresses.Length)];
            var route = usableRoutes[random.Next(usableRoutes.Length)];
            var position = random.Next(route.IntermediateAddressIds.Count + 1);
            return new InsertAddressMove(route, position, address.Id, address.Id);
        }

        if (action == 1 && removableStops.Length > 0)
        {
            var stop = removableStops[random.Next(removableStops.Length)];
            return new RemoveAddressMove(stop.route, stop.position, stop.addressId, stop.addressId);
        }

        if (removableStops.Length > 0)
        {
            // Een relocate verplaatst een bestaand bezoek naar een willekeurige routepositie.
            var source = removableStops[random.Next(removableStops.Length)];
            var target = usableRoutes[random.Next(usableRoutes.Length)];
            var targetPosition = random.Next(target.IntermediateAddressIds.Count + 1);
            return new RelocateAddressMove(
                source.route,
                source.position,
                target,
                targetPosition,
                source.addressId);
        }

        return new NoOpMove();
    }
}