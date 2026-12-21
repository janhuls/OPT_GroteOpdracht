using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

public sealed class TwoOptMove(
    CollectionRoute route,
    int startPosition,
    int endPosition) : IPlanMove
{
    public IReadOnlyCollection<CollectionRoute> AffectedRoutes => [route];

    public IReadOnlyCollection<int> AffectedAddressIds => [];

    public void Apply(CollectionPlan plan)
    {
        route.IntermediateAddressIds.Reverse(
            startPosition,
            endPosition - startPosition + 1);
    }

    public void Undo(CollectionPlan plan)
    {
        Apply(plan);
    }
}
