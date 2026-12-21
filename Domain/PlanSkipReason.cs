namespace OPT_GroteOpdracht.Domain;

public enum PlanSkipReason
{
    NoAllowedPickupPattern,
    ExceedsTruckCapacity,
    ExceedsDailyShift,
    RemovedBySearch
}
