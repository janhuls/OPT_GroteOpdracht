namespace OPT_GroteOpdracht.Domain;

/// <summary>Alle adres-, afstands- en regeldata die nodig zijn om één weekplan te beoordelen.</summary>
public sealed record ProblemInstance(
    IReadOnlyDictionary<int, Address> AddressesById,
    DistanceMatrix Distances,
    CollectionRules Rules);