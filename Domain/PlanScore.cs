namespace OPT_GroteOpdracht.Domain;

/// <summary>De operationele tijd en eventuele strafkosten van een plan.</summary>
public sealed record PlanScore(
    double OperatingTimeMinutes,
    double MissedServicePenaltyMinutes)
{
    /// <summary>De totale te minimaliseren kosten, uitgedrukt in minuten.</summary>
    public double TotalCostMinutes => OperatingTimeMinutes + MissedServicePenaltyMinutes;
}