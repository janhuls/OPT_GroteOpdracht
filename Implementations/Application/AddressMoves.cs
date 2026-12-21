using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application.Moves;

public sealed class InsertAddressMove(
    CollectionRoute route,
    int position,
    int addressId,
    int addressIdToInsert,
    bool startNewTrip = false) : IPlanMove
{
    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];

    public void Apply(CollectionPlan plan)
    {
        // De opgeslagen positie maakt dezelfde insert later exact ongedaan.
        if (startNewTrip)
        {
            route.IntermediateAddressIds.Insert(position, 0);
        }

        route.IntermediateAddressIds.Insert(position + (startNewTrip ? 1 : 0), addressIdToInsert);
        plan.SkippedAddressIds.Remove(addressId);
    }

    public void Undo(CollectionPlan plan)
    {
        // Verwijder op de originele positie en herstel de skipped-set.
        route.IntermediateAddressIds.RemoveAt(position + (startNewTrip ? 1 : 0));
        if (startNewTrip)
        {
            route.IntermediateAddressIds.RemoveAt(position);
        }

        plan.SkippedAddressIds.Add(addressId);
    }
}

public sealed class RemoveAddressMove(
    CollectionRoute route,
    int position,
    int addressId,
    int addressIdToRestore) : IPlanMove
{
    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];

    public void Apply(CollectionPlan plan)
    {
        // De adres-id wordt apart bijgehouden voor de strafkosten en move-generatie.
        route.IntermediateAddressIds.RemoveAt(position);
        plan.SkippedAddressIds.Add(addressId);
    }

    public void Undo(CollectionPlan plan)
    {
        // Herstel zowel de stop als de status vóór de verwijdering.
        route.IntermediateAddressIds.Insert(position, addressIdToRestore);
        plan.SkippedAddressIds.Remove(addressId);
    }
}

public sealed class RelocateAddressMove(
    CollectionRoute sourceRoute,
    int sourcePosition,
    CollectionRoute targetRoute,
    int targetPosition,
    int addressId,
    bool startNewTrip = false) : IPlanMove
{
    private int _adjustedTargetPosition = targetPosition;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes =>
        ReferenceEquals(sourceRoute, targetRoute)
            ? [sourceRoute]
            : [sourceRoute, targetRoute];

    public void Apply(CollectionPlan plan)
    {
        sourceRoute.IntermediateAddressIds.RemoveAt(sourcePosition);

        if (ReferenceEquals(sourceRoute, targetRoute)
            && _adjustedTargetPosition > sourcePosition)
        {
            _adjustedTargetPosition--;
        }

        if (startNewTrip)
        {
            targetRoute.IntermediateAddressIds.Insert(_adjustedTargetPosition, 0);
        }

        targetRoute.IntermediateAddressIds.Insert(
            _adjustedTargetPosition + (startNewTrip ? 1 : 0),
            addressId);
    }

    public void Undo(CollectionPlan plan)
    {
        targetRoute.IntermediateAddressIds.RemoveAt(
            _adjustedTargetPosition + (startNewTrip ? 1 : 0));
        if (startNewTrip)
        {
            targetRoute.IntermediateAddressIds.RemoveAt(_adjustedTargetPosition);
        }

        sourceRoute.IntermediateAddressIds.Insert(sourcePosition, addressId);
    }
}
public sealed class NoOpMove : IPlanMove
{
    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [];

    public void Apply(CollectionPlan plan) { }
    public void Undo(CollectionPlan plan) { }
}