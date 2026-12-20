using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Application;

/// <summary>Zoekt met simulated annealing naar een plan met lage kosten.</summary>
public interface ISimulatedAnnealingSolver
{
    /// <summary>Voert de zoekmethode uit en retourneert het beste gevonden plan.</summary>
    CollectionPlan Solve(
        ProblemInstance problem,
        SimulatedAnnealingOptions options);
}