using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Application;

/// <summary>Een omkeerbare wijziging waarmee een buurplan kan worden onderzocht.</summary>
public interface IPlanMove
{
    /// <summary>Routes whose state can change when this move is applied.</summary>
    IReadOnlyCollection<CollectionRoute> AffectedRoutes { get; }

    /// <summary>Past deze wijziging toe op het plan.</summary>
    void Apply(CollectionPlan plan);

    /// <summary>Maakt deze wijziging ongedaan en herstelt het plan.</summary>
    void Undo(CollectionPlan plan);
}