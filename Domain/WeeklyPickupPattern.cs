namespace OPT_GroteOpdracht.Domain;

/// <summary>Een toegestane verzameling ophaaldagen binnen één week.</summary>
public sealed record WeeklyPickupPattern(IReadOnlySet<CollectionDay> Days);