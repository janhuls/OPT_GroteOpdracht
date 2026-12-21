using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

public sealed record MissedOrderOpportunity(
    int AddressId,
    PlanSkipReason? SkipReason,
    double AvoidedPenaltyMinutes,
    double EstimatedStandaloneCostMinutes)
{
    public double EstimatedNetBenefitMinutes => AvoidedPenaltyMinutes - EstimatedStandaloneCostMinutes;
}

public static class MissedOrderOpportunityAnalyzer
{
    public static IReadOnlyList<MissedOrderOpportunity> Rank(
        ProblemInstance problem,
        CollectionPlan plan)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(plan);

        var visitedIds = plan.Routes
            .SelectMany(route => route.IntermediateAddressIds)
            .Where(addressId => addressId != 0)
            .ToHashSet();

        return problem.AddressesById.Values
            .Where(address => !visitedIds.Contains(address.Id))
            .Select(address => CreateOpportunity(problem, plan, address))
            .OrderByDescending(opportunity => opportunity.EstimatedNetBenefitMinutes)
            .ThenByDescending(opportunity => opportunity.AvoidedPenaltyMinutes)
            .ToArray();
    }

    private static MissedOrderOpportunity CreateOpportunity(
        ProblemInstance problem,
        CollectionPlan plan,
        Address address)
    {
        var avoidedPenalty = problem.Rules.IncorrectServicePenaltyMultiplier
            * address.RequiredVisitsPerWeek
            * address.ServiceDuration.TotalMinutes;
        var standaloneWeeklyCost = EstimateStandaloneCost(problem, address);
        plan.SkippedAddressReasons.TryGetValue(address.Id, out var reason);

        return new MissedOrderOpportunity(
            address.Id,
            plan.SkippedAddressReasons.ContainsKey(address.Id) ? reason : null,
            avoidedPenalty,
            standaloneWeeklyCost);
    }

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
