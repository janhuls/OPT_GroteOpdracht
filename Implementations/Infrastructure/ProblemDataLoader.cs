using System.Globalization;
using OPT_GroteOpdracht.Application;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Infrastructure;

/// <summary>Concrete parser voor de order- en afstandsbestanden van de opdracht.</summary>
public sealed class ProblemDataLoader : IProblemDataLoader
{
    public ProblemInstance Load(string ordersPath, string distancesPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(ordersPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(distancesPath);

        var addresses = LoadAddresses(ordersPath);
        var distances = LoadDistances(distancesPath);

        foreach (var address in addresses.Values)
        {
            if (!distances.MatrixNodeIds.Contains(address.MatrixNodeId))
            {
                throw new InvalidDataException(
                    $"Order {address.Id} verwijst naar onbekende MatrixID {address.MatrixNodeId}.");
            }
        }

        var rules = new CollectionRules(
            DepotNodeId: 287,
            TruckCount: 2,
            TruckCapacityLitresAfterCompaction: 20_000,
            WasteCompressionRatio: 0.2,
            DumpDuration: TimeSpan.FromMinutes(30),
            ShiftStart: new TimeOnly(6, 0),
            ShiftEnd: new TimeOnly(18, 0),
            OperatingDays: Enum.GetValues<CollectionDay>().ToHashSet(),
            IncorrectServicePenaltyMultiplier: 3,
            PickupFrequencyRules: CreatePickupFrequencyRules());

        return new ProblemInstance(addresses, distances, rules);
    }

    private static IReadOnlyDictionary<int, Address> LoadAddresses(string path)
    {
        var addresses = new Dictionary<int, Address>();
        var lineNumber = 0;

        foreach (var line in File.ReadLines(path))
        {
            lineNumber++;
            if (lineNumber == 1 || string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = line.Split(';');
            if (fields.Length != 9)
            {
                throw new InvalidDataException(
                    $"Orderbestand, regel {lineNumber}: verwacht 9 velden, kreeg {fields.Length}.");
            }

            var orderId = ParseInt(fields[0], path, lineNumber);
            var frequency = ParseFrequency(fields[2], path, lineNumber);
            var containerCount = ParseInt(fields[3], path, lineNumber);
            var litresPerContainer = ParseDouble(fields[4], path, lineNumber);
            var serviceMinutes = ParseDouble(fields[5], path, lineNumber);
            var matrixNodeId = ParseInt(fields[6], path, lineNumber);

            if (containerCount < 0 || litresPerContainer < 0)
            {
                throw new InvalidDataException(
                    $"Orderbestand, regel {lineNumber}: afvalvolume moet niet-negatief zijn.");
            }

            var address = new Address(
                Id: orderId,
                MatrixNodeId: matrixNodeId,
                RequiredVisitsPerWeek: frequency,
                WasteVolumeLitresPerVisit: containerCount * litresPerContainer,
                // Order 8942 heeft -0,18 minuut; de checker rekent daar ook mee.
                ServiceDuration: TimeSpan.FromMinutes(serviceMinutes));

            if (!addresses.TryAdd(orderId, address))
            {
                throw new InvalidDataException(
                    $"Orderbestand, regel {lineNumber}: dubbel Order-ID {orderId}.");
            }
        }

        return addresses;
    }

    private static DistanceMatrix LoadDistances(string path)
    {
        var rows = new List<(int From, int To, double TravelSeconds)>();
        var nodeIds = new HashSet<int>();
        var lineNumber = 0;

        foreach (var line in File.ReadLines(path))
        {
            lineNumber++;
            if (lineNumber == 1 || string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            var fields = line.Split(';');
            if (fields.Length != 4)
            {
                throw new InvalidDataException(
                    $"Afstandenmatrix, regel {lineNumber}: verwacht 4 velden, kreeg {fields.Length}.");
            }

            var from = ParseInt(fields[0], path, lineNumber);
            var to = ParseInt(fields[1], path, lineNumber);
            var travelSeconds = ParseDouble(fields[3], path, lineNumber);
            if (travelSeconds < 0)
            {
                throw new InvalidDataException(
                    $"Afstandenmatrix, regel {lineNumber}: rijtijd mag niet negatief zijn.");
            }

            rows.Add((from, to, travelSeconds));
            nodeIds.Add(from);
            nodeIds.Add(to);
        }

        var orderedNodeIds = nodeIds.Order().ToArray();
        var indexes = orderedNodeIds
            .Select((nodeId, index) => (nodeId, index))
            .ToDictionary(item => item.nodeId, item => item.index);
        var minutes = new double[orderedNodeIds.Length, orderedNodeIds.Length];
        var seen = new bool[orderedNodeIds.Length, orderedNodeIds.Length];

        foreach (var (from, to, travelSeconds) in rows)
        {
            var fromIndex = indexes[from];
            var toIndex = indexes[to];
            if (seen[fromIndex, toIndex])
            {
                throw new InvalidDataException($"Dubbele afstandsregel voor MatrixID {from} -> {to}.");
            }

            seen[fromIndex, toIndex] = true;
            minutes[fromIndex, toIndex] = travelSeconds / 60d;
        }

        for (var from = 0; from < orderedNodeIds.Length; from++)
        {
            for (var to = 0; to < orderedNodeIds.Length; to++)
            {
                if (!seen[from, to])
                {
                    throw new InvalidDataException(
                        $"Afstandenmatrix mist MatrixID {orderedNodeIds[from]} -> {orderedNodeIds[to]}.");
                }
            }
        }

        return new DistanceMatrix(orderedNodeIds, minutes);
    }

    private static IReadOnlyList<PickupFrequencyRule> CreatePickupFrequencyRules()
    {
        var days = Enum.GetValues<CollectionDay>();
        return
        [
            new PickupFrequencyRule(1, days
                .Select(day => new WeeklyPickupPattern(new HashSet<CollectionDay> { day }))
                .ToArray()),
            new PickupFrequencyRule(2,
            [
                new WeeklyPickupPattern(new HashSet<CollectionDay> { CollectionDay.Monday, CollectionDay.Thursday }),
                new WeeklyPickupPattern(new HashSet<CollectionDay> { CollectionDay.Tuesday, CollectionDay.Friday })
            ]),
            new PickupFrequencyRule(3,
            [
                new WeeklyPickupPattern(new HashSet<CollectionDay>
                {
                    CollectionDay.Monday,
                    CollectionDay.Wednesday,
                    CollectionDay.Friday
                })
            ]),
            new PickupFrequencyRule(4, days
                .Select(skippedDay => new WeeklyPickupPattern(days
                    .Where(day => day != skippedDay)
                    .ToHashSet()))
                .ToArray())
        ];
    }

    private static int ParseInt(string value, string path, int lineNumber)
    {
        if (int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result))
        {
            return result;
        }

        throw new InvalidDataException($"Ongeldig geheel getal in {path}, regel {lineNumber}: '{value}'.");
    }

    private static double ParseDouble(string value, string path, int lineNumber)
    {
        if (double.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var result)
            && double.IsFinite(result))
        {
            return result;
        }

        throw new InvalidDataException($"Ongeldig getal in {path}, regel {lineNumber}: '{value}'.");
    }

    private static int ParseFrequency(string value, string path, int lineNumber)
    {
        var normalized = value.Trim();
        if (normalized.EndsWith("PWK", StringComparison.OrdinalIgnoreCase)
            && int.TryParse(normalized.AsSpan(0, normalized.Length - 3), out var visits)
            && visits is >= 1 and <= 4)
        {
            return visits;
        }

        throw new InvalidDataException(
            $"Onbekende bezoekfrequentie in {path}, regel {lineNumber}: '{value}'.");
    }
}