using System.Text;
using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Infrastructure;

/// <summary>Schrijft een plan weg in het standaardformaat van de opdrachtchecker.</summary>
public sealed class CheckerSolutionWriter
{
    public void Write(ProblemInstance problem, CollectionPlan plan, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(problem);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

        var addressIdsByNode = problem.AddressesById.Values
            .ToDictionary(address => address.MatrixNodeId, address => address.Id);

        var lines = new List<string>();

        foreach (var route in plan.Routes
                     .OrderBy(route => route.TruckId)
                     .ThenBy(route => (int)route.Day))
        {
            var sequence = 1;

            foreach (var matrixNodeId in route.IntermediateMatrixNodeIds)
            {
                var addressId = matrixNodeId == problem.Rules.DepotNodeId
                    ? 0
                    : addressIdsByNode.GetValueOrDefault(matrixNodeId);

                if (addressId == 0 && matrixNodeId != problem.Rules.DepotNodeId)
                {
                    throw new InvalidOperationException(
                        $"Matrix-node {matrixNodeId} heeft geen bekend adres-ID.");
                }

                lines.Add($"{route.TruckId + 1};{(int)route.Day + 1};{sequence};{addressId}");
                sequence++;
            }

            // Iedere route eindigt bij de stort; nummer 0 is het depotnummer.
            lines.Add($"{route.TruckId + 1};{(int)route.Day + 1};{sequence};0");
        }

        File.WriteAllLines(outputPath, lines, new UTF8Encoding(false));
    }
}