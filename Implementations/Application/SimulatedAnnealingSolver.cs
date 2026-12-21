using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

/// <summary>Voert simulated annealing uit met de opgegeven beginoplossing, moves en doelfunctie.</summary>
public sealed class SimulatedAnnealingSolver : ISimulatedAnnealingSolver
{
    private readonly IInitialPlanBuilder _initialPlanBuilder;
    private readonly IPlanMoveFactory _moveFactory;
    private readonly IObjectiveFunction _objectiveFunction;

    public int LastIterationCount { get; private set; }

    public SimulatedAnnealingSolver(
        IInitialPlanBuilder initialPlanBuilder,
        IPlanMoveFactory moveFactory,
        IObjectiveFunction objectiveFunction)
    {
        _initialPlanBuilder = initialPlanBuilder;
        _moveFactory = moveFactory;
        _objectiveFunction = objectiveFunction;
    }

    /// <summary>Zoekt naar een goedkoop plan en retourneert het beste gevonden plan.</summary>
    public CollectionPlan Solve(
        ProblemInstance problem,
        SimulatedAnnealingOptions options)
    {
        ValidateOptions(options);
        LastIterationCount = 0;

        // Met een seed is dezelfde run opnieuw uit te voeren; zonder seed varieert de random search.
        var random = options.RandomSeed is int seed ? new Random(seed) : new Random();
        var currentPlan = _initialPlanBuilder.Build(problem);
        var currentScore = _objectiveFunction.Evaluate(problem, currentPlan);
        // Current mag tijdelijk slechter worden, maar best blijft de beste oplossing van de hele run.
        var bestPlan = currentPlan.DeepCopy();
        var bestCost = currentScore.TotalCostMinutes;
        var temperature = options.InitialTemperature;
        var iterationsAtTemperature = 0;

        for (var iteration = 0;
             iteration < options.MaximumIterations && temperature > options.MinimumTemperature;
             iteration++)
        {
            LastIterationCount = iteration + 1;
            var move = _moveFactory.CreateRandomMove(problem, currentPlan, random);
            move.Apply(currentPlan);

            if (move.AffectedRoutes.Any(route => !RouteTimeCalculator.IsWithinShift(problem, route)))
            {
                move.Undo(currentPlan);
                iterationsAtTemperature++;
                if (iterationsAtTemperature >= options.IterationsPerTemperature)
                {
                    temperature *= options.CoolingRate;
                    iterationsAtTemperature = 0;
                }

                continue;
            }

            var candidateScore = _objectiveFunction.Evaluate(problem, currentPlan);
            var costDifference = candidateScore.TotalCostMinutes - currentScore.TotalCostMinutes;
            // Verbeteringen accepteren we altijd; een slechtere candidate krijgt kans exp(-delta / T).
            var acceptCandidate = costDifference <= 0
                || random.NextDouble() < Math.Exp(-costDifference / temperature);

            if (acceptCandidate)
            {
                currentScore = candidateScore;

                if (currentScore.TotalCostMinutes < bestCost)
                {
                    bestCost = currentScore.TotalCostMinutes;
                    bestPlan = currentPlan.DeepCopy();
                }
            }
            else
            {
                move.Undo(currentPlan);
            }

            iterationsAtTemperature++;
            if (iterationsAtTemperature >= options.IterationsPerTemperature)
            {
                // Cooling: na een vast aantal pogingen daalt de kans om slechtere plannen te accepteren.
                temperature *= options.CoolingRate;
                iterationsAtTemperature = 0;
            }
        }

        // TODO: voeg een optioneel stopcriterium toe wanneer de beste score lang niet verbetert.
        return bestPlan;
    }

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