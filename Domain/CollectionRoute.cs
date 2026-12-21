namespace OPT_GroteOpdracht.Domain;

/// <summary>Order-ID's van één truckdag; ID 0 markeert een tussentijdse stortstop.</summary>
public sealed record CollectionRoute(
    CollectionDay Day,
    int TruckId,
    List<int> IntermediateAddressIds);