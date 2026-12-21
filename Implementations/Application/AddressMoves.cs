using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

public sealed class InsertAddressMove(
    CollectionRoute route,
    int position,
    int addressId,
    int addressIdToInsert,
    bool startNewTrip = false) : IPlanMove
{
    private readonly List<int> _originalStops = [.. route.IntermediateAddressIds];
    private bool _wasSkipped;
    private bool _hadPreviousReason;
    private PlanSkipReason _previousReason;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];
    public IReadOnlyCollection<int> AffectedAddressIds => [addressId];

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
        RouteStopNormalizer.Normalize(route);
    }

    public void Undo(CollectionPlan plan)
    {
        // Verwijder op de originele positie en herstel de skipped-set.
        RouteMoveHelpers.RestoreStops(route, _originalStops);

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
    int addressId) : IPlanMove
{
    private readonly List<int> _originalStops = [.. route.IntermediateAddressIds];
    private bool _wasSkipped;
    private bool _hadPreviousReason;
    private PlanSkipReason _previousReason;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];
    
    public IReadOnlyCollection<int> AffectedAddressIds => [addressId];

    public void Apply(CollectionPlan plan)
    {
        // De adres-id wordt apart bijgehouden voor de strafkosten en move-generatie.
        route.IntermediateAddressIds.RemoveAt(position);
        RouteStopNormalizer.Normalize(route);
        _wasSkipped = plan.SkippedAddressIds.Add(addressId);
        _hadPreviousReason = plan.SkippedAddressReasons.Remove(addressId, out _previousReason);
        plan.SkippedAddressReasons[addressId] = PlanSkipReason.RemovedBySearch;
    }

    public void Undo(CollectionPlan plan)
    {
        // Herstel zowel de stop als de status vóór de verwijdering.
        RouteMoveHelpers.RestoreStops(route, _originalStops);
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
    private readonly Dictionary<CollectionRoute, List<int>> _originalRouteStops = visits
        .Select(visit => visit.Route)
        .Distinct()
        .ToDictionary(route => route, route => new List<int>(route.IntermediateAddressIds));
    private bool _addedSkippedId;
    private bool _hadPreviousReason;
    private PlanSkipReason _previousReason;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => _originalRouteStops.Keys.ToArray();

    public IReadOnlyCollection<int> AffectedAddressIds => [addressId];

    public void Apply(CollectionPlan plan)
    {
        foreach (var visit in visits.OrderByDescending(visit => visit.Position))
        {
            visit.Route.IntermediateAddressIds.RemoveAt(visit.Position);
        }

        foreach (var route in _originalRouteStops.Keys)
        {
            RouteStopNormalizer.Normalize(route);
        }

        _addedSkippedId = plan.SkippedAddressIds.Add(addressId);
        _hadPreviousReason = plan.SkippedAddressReasons.Remove(addressId, out _previousReason);
        plan.SkippedAddressReasons[addressId] = PlanSkipReason.RemovedBySearch;
    }

    public void Undo(CollectionPlan plan)
    {
        foreach (var (route, originalStops) in _originalRouteStops)
        {
            RouteMoveHelpers.RestoreStops(route, originalStops);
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
    private Dictionary<CollectionRoute, List<int>>? _originalRouteStops;

    public IReadOnlyCollection<CollectionRoute> AffectedRoutes =>
        ReferenceEquals(sourceRoute, targetRoute)
            ? [sourceRoute]
            : [sourceRoute, targetRoute];

    public IReadOnlyCollection<int> AffectedAddressIds => [addressId];

    public void Apply(CollectionPlan plan)
    {
        _originalRouteStops = AffectedRoutes.ToDictionary(
            route => route,
            route => new List<int>(route.IntermediateAddressIds));

        sourceRoute.IntermediateAddressIds.RemoveAt(sourcePosition);

        var adjustedTargetPosition = targetPosition;
        if (ReferenceEquals(sourceRoute, targetRoute) && adjustedTargetPosition > sourcePosition)
        {
            adjustedTargetPosition--;
        }

        if (startNewTrip)
        {
            targetRoute.IntermediateAddressIds.Insert(adjustedTargetPosition, 0);
        }

        targetRoute.IntermediateAddressIds.Insert(
            adjustedTargetPosition + (startNewTrip ? 1 : 0),
            addressId);

        foreach (var route in AffectedRoutes)
        {
            RouteStopNormalizer.Normalize(route);
        }
    }

    public void Undo(CollectionPlan plan)
    {
        if (_originalRouteStops is not null)
        {
            foreach (var (route, originalStops) in _originalRouteStops)
            {
                RouteMoveHelpers.RestoreStops(route, originalStops);
            }
        }
    }
}
public sealed class NoOpMove : IPlanMove
{
    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [];
    public IReadOnlyCollection<int> AffectedAddressIds => [];

    public void Apply(CollectionPlan plan) { }
    public void Undo(CollectionPlan plan) { }
}

internal static class RouteMoveHelpers
{
    public static void RestoreStops(CollectionRoute route, IReadOnlyCollection<int> originalStops)
    {
        route.IntermediateAddressIds.Clear();
        route.IntermediateAddressIds.AddRange(originalStops);
    }
}