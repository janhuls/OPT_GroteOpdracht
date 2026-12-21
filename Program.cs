using System.Globalization;
using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;
using OPT_GroteOpdracht.Implementations.Application;
using OPT_GroteOpdracht.Implementations.Infrastructure;

if (args.Length > 7)
{
	throw new ArgumentException(
		"Gebruik: OPT_GroteOpdracht [uitvoerbestand] [maximale-iteraties] [seed] [starttemp] [mintemp] [coolingrate] [iteraties-per-temp]");
}

var outputPath = args.Length > 0
	? Path.GetFullPath(args[0])
	: Path.Combine(Directory.GetCurrentDirectory(), "Oplossingen/oplossing.txt");
var maximumIterations = 100_000;
int? randomSeed = null;

if (args.Length > 1
	&& (!int.TryParse(args[1], out maximumIterations) || maximumIterations <= 0))
{
	throw new ArgumentOutOfRangeException(nameof(args), "Maximale iteraties moet een positief geheel getal zijn.");
}

if (args.Length > 2)
{
	if (!int.TryParse(args[2], out var parsedSeed))
	{
		throw new ArgumentException("Seed moet een geheel getal zijn.", nameof(args));
	}

	randomSeed = parsedSeed;
}

var initialTemperature = ParseDoubleArgument(args, 3, 300, "starttemperatuur");
var minimumTemperature = ParseDoubleArgument(args, 4, 0.01, "minimumtemperatuur");
var coolingRate = ParseDoubleArgument(args, 5, 0.999, "afkoelsnelheid");
var iterationsPerTemperature = ParseIntArgument(args, 6, 100, "iteraties per temperatuur");

var dataDirectory = FindDataDirectory();
var problem = new ProblemDataLoader().Load(
	Path.Combine(dataDirectory, "Orderbestand.txt"),
	Path.Combine(dataDirectory, "AfstandenMatrix.txt"));

var objective = new ObjectiveFunction();
var solver = new SimulatedAnnealingSolver(
	new InitialPlanBuilder(),
	new RandomPlanMoveFactory(),
	objective);
var options = new SimulatedAnnealingOptions(
	InitialTemperature: initialTemperature,
	MinimumTemperature: minimumTemperature,
	CoolingRate: coolingRate,
	IterationsPerTemperature: iterationsPerTemperature,
	MaximumIterations: maximumIterations,
	RandomSeed: randomSeed);

var plan = solver.Solve(problem, options);
var repairedMissedOrders = new MissedOrderPlanImprover()
	.InsertProfitableMissedOrders(problem, plan);
var score = objective.Evaluate(problem, plan);
var allSkippedPenalty = problem.AddressesById.Values.Sum(address =>
	problem.Rules.IncorrectServicePenaltyMultiplier
	* address.RequiredVisitsPerWeek
	* address.ServiceDuration.TotalMinutes);
var validationErrors = new PlanValidator().Validate(problem, plan);
var longestTruckDayMinutes = plan.Routes
	.Select(route => RouteTimeCalculator.GetDurationMinutes(problem, route))
	.DefaultIfEmpty(0)
	.Max();
var maximumTruckDayMinutes = RouteTimeCalculator.GetMaximumShiftMinutes(problem);
var servedAddressIds = plan.Routes
	.SelectMany(route => route.IntermediateAddressIds)
	.Where(addressId => addressId != 0)
	.ToHashSet();
var unservedOrderCount = problem.AddressesById.Keys
	.Count(addressId => !servedAddressIds.Contains(addressId));
var outputDirectory = Path.GetDirectoryName(outputPath);
if (!string.IsNullOrEmpty(outputDirectory))
{
	Directory.CreateDirectory(outputDirectory);
}

new CheckerSolutionWriter().Write(problem, plan, outputPath);


Console.WriteLine($"Iteraties uitgevoerd: {solver.LastIterationCount} / {maximumIterations}");
Console.WriteLine(
	$"Annealing: T0={initialTemperature:G}, Tmin={minimumTemperature:G}, koeling={coolingRate:G}, iteraties/temperatuur={iterationsPerTemperature}");
Console.WriteLine($"Routes: {plan.Routes.Count}; niet bezochte orders: {unservedOrderCount}");
foreach (var (reason, count) in plan.SkippedAddressReasons.Values
	.GroupBy(reason => reason)
	.Select(group => (Reason: group.Key, Count: group.Count()))
	.OrderBy(item => item.Reason))
{
	Console.WriteLine($"Overgeslagen - {FormatSkipReason(reason)}: {count}");
}

Console.WriteLine($"Totale kosten: {score.TotalCostMinutes:F2} minuten");
Console.WriteLine($"Strafkosten: {score.MissedServicePenaltyMinutes:F2} minuten");
Console.WriteLine($"Checkerbestand: {outputPath}");

static string FindDataDirectory()
{
	var startingDirectories = new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };

	foreach (var startingDirectory in startingDirectories)
	{
		for (var directory = new DirectoryInfo(startingDirectory);
			 directory is not null;
			 directory = directory.Parent)
		{
			var dataDirectory = Path.Combine(directory.FullName, "Data");
			if (File.Exists(Path.Combine(dataDirectory, "Orderbestand.txt"))
				&& File.Exists(Path.Combine(dataDirectory, "AfstandenMatrix.txt")))
			{
				return dataDirectory;
			}
		}
	}

	throw new DirectoryNotFoundException(
		"Kon Data/Orderbestand.txt en Data/AfstandenMatrix.txt niet vinden.");
}

static string FormatSkipReason(PlanSkipReason reason) => reason switch
{
	PlanSkipReason.NoAllowedPickupPattern => "geen toegestaan bezoekpatroon",
	PlanSkipReason.ExceedsTruckCapacity => "boven truckcapaciteit",
	PlanSkipReason.ExceedsDailyShift => "daglimiet overschreden",
	PlanSkipReason.RemovedBySearch => "verwijderd door zoekmethode",
	_ => "onbekende reden"
};

static double ParseDoubleArgument(string[] arguments, int index, double defaultValue, string name)
{
	if (arguments.Length <= index)
	{
		return defaultValue;
	}

	if (!double.TryParse(arguments[index], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
		|| !double.IsFinite(value))
	{
		throw new ArgumentException($"{name} moet een eindig getal zijn.", nameof(arguments));
	}

	return value;
}

static int ParseIntArgument(string[] arguments, int index, int defaultValue, string name)
{
	if (arguments.Length <= index)
	{
		return defaultValue;
	}

	if (!int.TryParse(arguments[index], out var value))
	{
		throw new ArgumentException($"{name} moet een geheel getal zijn.", nameof(arguments));
	}

	return value;
}