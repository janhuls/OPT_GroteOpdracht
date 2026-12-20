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

            foreach (var day in pattern)
            {
                // Elk bezoek komt op een aparte dag uit het toegestane weekpatroon.
                var truckId = SelectTruck(plan, problem, day, address);
                var route = plan.Routes.FirstOrDefault(item =>
                    item.Day == day && item.TruckId == truckId);

                if (route is null)
                {
                    route = new CollectionRoute(day, truckId, []);
                    plan.Routes.Add(route);
                }

                route.IntermediateMatrixNodeIds.Add(address.MatrixNodeId);
            }
        }

        return plan;
    }

    private static int SelectTruck(
        CollectionPlan plan,
        ProblemInstance problem,
        CollectionDay day,
        Address address)
    {
        for (var truckId = 0; truckId < problem.Rules.TruckCount; truckId++)
        {
            var route = plan.Routes.FirstOrDefault(item =>
                item.Day == day && item.TruckId == truckId);

            if (route is null)
            {
                return truckId;
            }

            // De capaciteit geldt voor gecomprimeerd afval; de compressiefactor wordt per bezoek toegepast.
            var volume = route.IntermediateMatrixNodeIds.Sum(nodeId =>
                problem.AddressesById.Values
                    .FirstOrDefault(item => item.MatrixNodeId == nodeId)?.WasteVolumeLitresPerVisit
                    * problem.Rules.WasteCompressionRatio ?? 0d);

            if (volume + address.WasteVolumeLitresPerVisit * problem.Rules.WasteCompressionRatio
                <= problem.Rules.TruckCapacityLitresAfterCompaction)
            {
                return truckId;
            }
        }

        return 0;
    }
}