namespace OPT_GroteOpdracht.Domain;

/// <summary>Het volledige weekplan met routes en adressen die niet worden bezocht.</summary>
public sealed class CollectionPlan
{
    /// <summary>De routes per werkdag en vuilnisauto.</summary>
    public List<CollectionRoute> Routes { get; } = [];

    /// <summary>Reden waarom een adres niet volledig is ingepland.</summary>
    public Dictionary<int, PlanSkipReason> SkippedAddressReasons { get; } = [];
}