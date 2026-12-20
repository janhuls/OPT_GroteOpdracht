namespace OPT_GroteOpdracht.Domain;

/// <summary>Het volledige weekplan met routes en adressen die niet worden bezocht.</summary>
public sealed class CollectionPlan
{
    /// <summary>De routes per werkdag en vuilnisauto.</summary>
    public List<CollectionRoute> Routes { get; } = [];

    /// <summary>Adressen die bewust niet in een route zijn opgenomen.</summary>
    public HashSet<int> SkippedAddressIds { get; } = [];

    /// <summary>Maakt een onafhankelijke kopie van de routes en overgeslagen adressen.</summary>
    public CollectionPlan DeepCopy()
    {
        var copy = new CollectionPlan();

        foreach (var route in Routes)
        {
            copy.Routes.Add(route with
            {
                IntermediateMatrixNodeIds = new List<int>(route.IntermediateMatrixNodeIds)
            });
        }

        copy.SkippedAddressIds.UnionWith(SkippedAddressIds);
        return copy;
    }
}