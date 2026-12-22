using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

public static class MissedOrderOpportunityAnalyzer
{
    public static double EstimateStandaloneNetBenefit(ProblemInstance problem, Address address)
    {
        var avoidedPenalty = problem.Rules.IncorrectServicePenaltyMultiplier
            * address.RequiredVisitsPerWeek
            * address.ServiceDuration.TotalMinutes;

        return avoidedPenalty - EstimateStandaloneCost(problem, address);
    }

    private static double EstimateStandaloneCost(ProblemInstance problem, Address address)
    {
        var depotToAddress = problem.Distances.GetDistanceMinutes(
            problem.Rules.DepotNodeId,
            address.MatrixNodeId);
        var addressToDepot = problem.Distances.GetDistanceMinutes(
            address.MatrixNodeId,
            problem.Rules.DepotNodeId);
        var standaloneVisitCost = depotToAddress
            + address.ServiceDuration.TotalMinutes
            + addressToDepot
            + problem.Rules.DumpDuration.TotalMinutes;

        return standaloneVisitCost * address.RequiredVisitsPerWeek;
    }
}
