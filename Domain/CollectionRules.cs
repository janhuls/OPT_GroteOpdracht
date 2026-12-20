namespace OPT_GroteOpdracht.Domain;

/// <summary>De vaste regels en beperkingen die voor het hele planningsprobleem gelden.</summary>
public sealed record CollectionRules(
    int DepotNodeId,
    int TruckCount,
    double TruckCapacityLitresAfterCompaction,
    double WasteCompressionRatio,
    TimeSpan DumpDuration,
    TimeOnly ShiftStart,
    TimeOnly ShiftEnd,
    IReadOnlySet<CollectionDay> OperatingDays,
    double IncorrectServicePenaltyMultiplier,
    IReadOnlyList<PickupFrequencyRule> PickupFrequencyRules);