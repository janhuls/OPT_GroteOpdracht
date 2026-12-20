using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Application;

/// <summary>Leest order- en afstandsbestanden in als een probleeminstantie.</summary>
public interface IProblemDataLoader
{
    /// <summary>Laadt de invoerbestanden en koppelt matrixindices aan hun locatie-ID's.</summary>
    ProblemInstance Load(string ordersPath, string distancesPath);
}