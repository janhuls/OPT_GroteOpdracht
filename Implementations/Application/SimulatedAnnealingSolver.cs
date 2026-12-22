using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

/// <summary>Simulated annealing; de buurbewegingen zelf staan in <see cref="LocalSearchState"/>.</summary>
public sealed class SimulatedAnnealingSolver(IInitialPlanBuilder initialPlanBuilder) : ISimulatedAnnealingSolver
{
    public int LastIterationCount { get; private set; }

    /// <summary>Zoekt naar een goedkoop plan en retourneert het beste geldige plan van de hele run.</summary>
    public CollectionPlan Solve(
        ProblemInstance problem,
        SimulatedAnnealingOptions options)
    {
        ValidateOptions(options);

        // Met een seed is dezelfde run opnieuw uit te voeren; zonder seed varieert de random search.
        var random = options.RandomSeed is int seed ? new Random(seed) : new Random();
        var search = new LocalSearchState(problem, initialPlanBuilder.Build(problem), random)
        {
            Temperature = options.InitialTemperature
        };
        var iterationsAtTemperature = 0;
        var iteration = 0;

        for (; iteration < options.MaximumIterations && search.Temperature > options.MinimumTemperature; iteration++)
        {
            var choice = random.Next(100);
            if (choice < AddChance)
            {
                search.TryAdd();
            }
            else if (choice < AddChance + RemoveChance)
            {
                search.TryRemove();
            }
            else
            {
                search.TryShift();
            }

            if (++iterationsAtTemperature >= options.IterationsPerTemperature)
            {
                // Cooling: na een vast aantal pogingen daalt de kans om slechtere plannen te accepteren.
                search.Temperature *= options.CoolingRate;
                iterationsAtTemperature = 0;
            }
        }

        LastIterationCount = iteration;
        return search.BestPlan();
    }

    private const int AddChance = 10;
    private const int RemoveChance = 5;

    private static void ValidateOptions(SimulatedAnnealingOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        // Ongeldige instellingen kunnen anders een oneindige of betekenisloze zoekrun veroorzaken.
        if (!double.IsFinite(options.InitialTemperature) || options.InitialTemperature <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options.InitialTemperature));
        }

        if (!double.IsFinite(options.MinimumTemperature)
            || options.MinimumTemperature < 0
            || options.MinimumTemperature >= options.InitialTemperature)
        {
            throw new ArgumentOutOfRangeException(nameof(options.MinimumTemperature));
        }

        if (!double.IsFinite(options.CoolingRate)
            || options.CoolingRate <= 0
            || options.CoolingRate >= 1)
        {
            throw new ArgumentOutOfRangeException(nameof(options.CoolingRate));
        }

        if (options.IterationsPerTemperature <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options.IterationsPerTemperature));
        }

        if (options.MaximumIterations <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options.MaximumIterations));
        }
    }
}