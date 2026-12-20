using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Application;

/// <summary>Maakt de beginoplossing waarmee de zoekmethode start.</summary>
public interface IInitialPlanBuilder
{
    /// <summary>Maakt een beginplan voor de opgegeven probleemdata.</summary>
    CollectionPlan Build(ProblemInstance problem);
}