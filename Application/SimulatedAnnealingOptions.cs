namespace OPT_GroteOpdracht.Application;

/// <summary>Instellingen die het temperatuurverloop en de omvang van de zoekrun bepalen.</summary>
public sealed record SimulatedAnnealingOptions(
    double InitialTemperature,
    double MinimumTemperature,
    double CoolingRate,
    int IterationsPerTemperature,
    int MaximumIterations,
    int? RandomSeed = null);