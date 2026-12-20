using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Application;

/// <summary>Genereert wijzigingen uit de buurruimte van een bestaand plan.</summary>
public interface IPlanMoveFactory
{
    /// <summary>Kiest met de opgegeven generator een willekeurige wijziging voor het huidige plan.</summary>
    IPlanMove CreateRandomMove(
        ProblemInstance problem,
        CollectionPlan currentPlan,
        Random random);
}