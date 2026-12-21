using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;
using OPT_GroteOpdracht.Implementations.Application;
using OPT_GroteOpdracht.Implementations.Infrastructure;

if (args.Length > 3)
{
	throw new ArgumentException("Gebruik: OPT_GroteOpdracht [uitvoerbestand] [maximale-iteraties] [seed]");
}

var outputPath = args.Length > 0
	? Path.GetFullPath(args[0])
	: Path.Combine(Directory.GetCurrentDirectory(), "Oplossingen/oplossing.txt");
var maximumIterations = 10_000;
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
	InitialTemperature: 100,
	MinimumTemperature: 0.01,
	CoolingRate: 0.995,
	IterationsPerTemperature: 100,
	MaximumIterations: maximumIterations,
	RandomSeed: randomSeed);

var plan = solver.Solve(problem, options);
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
Console.WriteLine($"Routes: {plan.Routes.Count}; niet bezochte orders: {unservedOrderCount}");

foreach (var (reason, count) in plan.SkippedAddressReasons.Values
	.GroupBy(reason => reason)
	.Select(group => (Reason: group.Key, Count: group.Count()))
	.OrderBy(item => item.Reason))
{
	Console.WriteLine($"Overgeslagen - {FormatSkipReason(reason)}: {count}");
}

var missedOrderOpportunities = MissedOrderOpportunityAnalyzer.Rank(problem, plan);
if (missedOrderOpportunities.Count > 0)
{
	Console.WriteLine("Orders om eerst te onderzoeken (geschatte zelfstandige trip):");
	foreach (var opportunity in missedOrderOpportunities.Take(10))
	{
		var skipReason = opportunity.SkipReason is PlanSkipReason reason
			? FormatSkipReason(reason)
			: "onbekend";
		Console.WriteLine(
			$"  Order {opportunity.AddressId}: netto indicatie {opportunity.EstimatedNetBenefitMinutes:F1} min; penalty {opportunity.AvoidedPenaltyMinutes:F1} min; tripkosten {opportunity.EstimatedStandaloneCostMinutes:F1} min; reden: {skipReason}");
	}
	Console.WriteLine("  Combineren met bestaande routes kan de werkelijke extra kosten verlagen.");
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