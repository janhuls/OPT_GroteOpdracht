using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Application;

/// <summary>Berekent de kosten van een plan aan de hand van de opdrachtregels.</summary>
public interface IObjectiveFunction
{
    /// <summary>Berekent de operationele tijd en strafkosten van het plan.</summary>
    PlanScore Evaluate(ProblemInstance problem, CollectionPlan plan);
}