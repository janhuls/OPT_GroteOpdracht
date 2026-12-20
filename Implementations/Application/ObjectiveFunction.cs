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

            foreach (var nodeId in route.IntermediateMatrixNodeIds)
            {
                operatingTime += problem.Distances.GetDistanceMinutes(previousNode, nodeId);

                if (nodeId == problem.Rules.DepotNodeId)
                {
                    // Het depot kan ook midden in de stoplijst staan wanneer de truck tussendoor lost.
                    operatingTime += problem.Rules.DumpDuration.TotalMinutes;
                }
                else if (problem.AddressesById.Values.FirstOrDefault(address => address.MatrixNodeId == nodeId) is { } address)
                {
                    operatingTime += address.ServiceDuration.TotalMinutes;
                }

                previousNode = nodeId;
            }

            operatingTime += problem.Distances.GetDistanceMinutes(
                previousNode,
                problem.Rules.DepotNodeId);
        }

        var visitsByAddress = plan.Routes
            .SelectMany(route => route.IntermediateMatrixNodeIds)
            .Where(nodeId => nodeId != problem.Rules.DepotNodeId)
            .GroupBy(nodeId => nodeId)
            .ToDictionary(group => group.Key, group => group.Count());

        var missedServicePenalty = 0d;

        foreach (var address in problem.AddressesById.Values)
        {
            visitsByAddress.TryGetValue(address.MatrixNodeId, out var visitCount);

            var visitedDays = plan.Routes
                .Where(route => route.IntermediateMatrixNodeIds.Contains(address.MatrixNodeId))
                .Select(route => route.Day)
                .Distinct()
                .ToHashSet();

            var frequencyRule = problem.Rules.PickupFrequencyRules
                .FirstOrDefault(rule => rule.VisitsPerWeek == address.RequiredVisitsPerWeek);

            var allowedPattern = frequencyRule?.AllowedPatterns.Any(pattern =>
                visitedDays.SetEquals(pattern.Days)) == true;

            // Een onjuist aantal of patroon krijgt de opdrachtstraf; het adres wordt niet dubbel bestraft.
            if (visitCount != address.RequiredVisitsPerWeek || !allowedPattern)
            {
                missedServicePenalty += problem.Rules.IncorrectServicePenaltyMultiplier
                    * address.RequiredVisitsPerWeek
                    * address.ServiceDuration.TotalMinutes;
            }
        }

        return new PlanScore(operatingTime, missedServicePenalty);
    }
}