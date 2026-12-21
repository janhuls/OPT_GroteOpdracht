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
    private bool _wasSkipped;
    private bool _hadPreviousReason;
    private PlanSkipReason _previousReason;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];

    public void Apply(CollectionPlan plan)
    {
        _wasSkipped = plan.SkippedAddressIds.Remove(addressId);
        _hadPreviousReason = plan.SkippedAddressReasons.Remove(addressId, out _previousReason);

        // De opgeslagen positie maakt dezelfde insert later exact ongedaan.
        if (startNewTrip)
        {
            route.IntermediateAddressIds.Insert(position, 0);
        }

        route.IntermediateAddressIds.Insert(position + (startNewTrip ? 1 : 0), addressIdToInsert);
    }

    public void Undo(CollectionPlan plan)
    {
        // Verwijder op de originele positie en herstel de skipped-set.
        route.IntermediateAddressIds.RemoveAt(position + (startNewTrip ? 1 : 0));
        if (startNewTrip)
        {
            route.IntermediateAddressIds.RemoveAt(position);
        }

        if (_wasSkipped)
        {
            plan.SkippedAddressIds.Add(addressId);
        }

        if (_hadPreviousReason)
        {
            plan.SkippedAddressReasons[addressId] = _previousReason;
        }
    }
}

public sealed class RemoveAddressMove(
    CollectionRoute route,
    int position,
    int addressId,
    int addressIdToRestore) : IPlanMove
{
    private bool _wasSkipped;
    private bool _hadPreviousReason;
    private PlanSkipReason _previousReason;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];

    public void Apply(CollectionPlan plan)
    {
        // De adres-id wordt apart bijgehouden voor de strafkosten en move-generatie.
        route.IntermediateAddressIds.RemoveAt(position);
        _wasSkipped = plan.SkippedAddressIds.Add(addressId);
        _hadPreviousReason = plan.SkippedAddressReasons.Remove(addressId, out _previousReason);
        plan.SkippedAddressReasons[addressId] = PlanSkipReason.RemovedBySearch;
    }

    public void Undo(CollectionPlan plan)
    {
        // Herstel zowel de stop als de status vóór de verwijdering.
        route.IntermediateAddressIds.Insert(position, addressIdToRestore);
        if (!_wasSkipped)
        {
            plan.SkippedAddressIds.Remove(addressId);
        }

        plan.SkippedAddressReasons.Remove(addressId);
        if (_hadPreviousReason)
        {
            plan.SkippedAddressReasons[addressId] = _previousReason;
        }
    }
}

public sealed class RemoveAddressVisitsMove(
    int addressId,
    IReadOnlyList<(CollectionRoute Route, int Position)> visits) : IPlanMove
{
    private bool _addedSkippedId;
    private bool _hadPreviousReason;
    private PlanSkipReason _previousReason;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => visits
        .Select(visit => visit.Route)
        .Distinct()
        .ToArray();

    public void Apply(CollectionPlan plan)
    {
        foreach (var visit in visits.OrderByDescending(visit => visit.Position))
        {
            visit.Route.IntermediateAddressIds.RemoveAt(visit.Position);
        }

        _addedSkippedId = plan.SkippedAddressIds.Add(addressId);
        _hadPreviousReason = plan.SkippedAddressReasons.Remove(addressId, out _previousReason);
        plan.SkippedAddressReasons[addressId] = PlanSkipReason.RemovedBySearch;
    }

    public void Undo(CollectionPlan plan)
    {
        foreach (var visit in visits.OrderBy(visit => visit.Position))
        {
            visit.Route.IntermediateAddressIds.Insert(visit.Position, addressId);
        }

        if (_addedSkippedId)
        {
            plan.SkippedAddressIds.Remove(addressId);
        }

        plan.SkippedAddressReasons.Remove(addressId);
        if (_hadPreviousReason)
        {
            plan.SkippedAddressReasons[addressId] = _previousReason;
        }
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