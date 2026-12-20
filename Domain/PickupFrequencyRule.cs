namespace OPT_GroteOpdracht.Domain;

/// <summary>De toegestane weekpatronen voor een gegeven aantal bezoeken per week.</summary>
public sealed record PickupFrequencyRule(
    int VisitsPerWeek,
    IReadOnlyList<WeeklyPickupPattern> AllowedPatterns);