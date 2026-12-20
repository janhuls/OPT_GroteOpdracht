using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Infrastructure;

/// <summary>Concrete parser voor de order- en afstandsbestanden van de opdracht.</summary>
public sealed class ProblemDataLoader : IProblemDataLoader
{
    public ProblemInstance Load(string ordersPath, string distancesPath)
    {
        // TODO: parseer de afgesproken bestandsformaten en behoud de matrixvolgorde en asymmetrie.
        throw new NotImplementedException("Het inlezen van de opdrachtdata moet nog worden uitgewerkt.");
    }
}