using System.Numerics;
using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

/// <summary>Berekent de totale operationele tijd en strafkosten van een plan.</summary>
public sealed class ObjectiveFunction : IObjectiveFunction
{
    public PlanScore Evaluate(ProblemInstance problem, CollectionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(plan);

        var operatingTime = 0d;

        foreach (var route in plan.Routes)
        {
            // Een route start bij het depot; iedere volgende afstand gebruikt de echte rijrichting.
            var previousNode = problem.Rules.DepotNodeId;

            foreach (var addressId in route.IntermediateAddressIds)
            {
                var nodeId = addressId == 0
                    ? problem.Rules.DepotNodeId
                    : problem.AddressesById[addressId].MatrixNodeId;
                operatingTime += problem.Distances.GetDistanceMinutes(previousNode, nodeId);

                if (addressId == 0)
                {
                    // Het depot kan ook midden in de stoplijst staan wanneer de truck tussendoor lost.
                    operatingTime += problem.Rules.DumpDuration.TotalMinutes;
                }
                else
                {
                    operatingTime += problem.AddressesById[addressId].ServiceDuration.TotalMinutes;
                }

                previousNode = nodeId;
            }

            operatingTime += problem.Distances.GetDistanceMinutes(
                previousNode,
                problem.Rules.DepotNodeId);
            operatingTime += problem.Rules.DumpDuration.TotalMinutes;
        }

        var serviceByAddress = new Dictionary<int, (int Visits, int DayMask)>();
        foreach (var route in plan.Routes)
        {
            foreach (var addressId in route.IntermediateAddressIds)
            {
                if (addressId == 0)
                {
                    continue;
                }

                serviceByAddress.TryGetValue(addressId, out var service);
                serviceByAddress[addressId] = (
                    service.Visits + 1,
                    service.DayMask | (1 << (int)route.Day));
            }
        }

        var missedServicePenalty = 0d;

        foreach (var address in problem.AddressesById.Values)
        {
            serviceByAddress.TryGetValue(address.Id, out var service);

            var frequencyRule = problem.Rules.PickupFrequencyRules
                .FirstOrDefault(rule => rule.VisitsPerWeek == address.RequiredVisitsPerWeek);

            var allowedPattern = frequencyRule?.AllowedPatterns.Any(pattern =>
                pattern.Days.Count == BitOperations.PopCount((uint)service.DayMask)
                && pattern.Days.All(day => (service.DayMask & (1 << (int)day)) != 0)) == true;

            // Een onjuist aantal of patroon krijgt de opdrachtstraf; het adres wordt niet dubbel bestraft.
            if (service.Visits != address.RequiredVisitsPerWeek || !allowedPattern)
            {
                missedServicePenalty += problem.Rules.IncorrectServicePenaltyMultiplier
                    * address.RequiredVisitsPerWeek
                    * address.ServiceDuration.TotalMinutes;
            }
        }

        return new PlanScore(operatingTime, missedServicePenalty);
    }
}