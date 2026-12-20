namespace OPT_GroteOpdracht.Domain;

/// <summary>De stops van één vuilnisauto op één dag; de route begint en eindigt bij het depot.</summary>
public sealed record CollectionRoute(
    CollectionDay Day,
    int TruckId,
    List<int> IntermediateMatrixNodeIds);