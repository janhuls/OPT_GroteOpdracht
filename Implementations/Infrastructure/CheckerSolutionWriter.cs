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

        var lines = new List<string>();

        foreach (var route in plan.Routes
                     .Where(route => route.IntermediateAddressIds.Any(addressId => addressId != 0))
                     .OrderBy(route => route.TruckId)
                     .ThenBy(route => (int)route.Day))
        {
            var sequence = 1;

            foreach (var addressId in route.IntermediateAddressIds)
            {
                if (addressId != 0 && !problem.AddressesById.ContainsKey(addressId))
                {
                    throw new InvalidOperationException(
                        $"Onbekend Order-ID {addressId} in de route.");
                }

                lines.Add($"{route.TruckId + 1};{(int)route.Day + 1};{sequence};{addressId}");
                sequence++;
            }

            if (route.IntermediateAddressIds[^1] != 0)
            {
                // Iedere route eindigt bij de stort; vermijd een dubbele stortstop.
                lines.Add($"{route.TruckId + 1};{(int)route.Day + 1};{sequence};0");
            }
        }

        File.WriteAllLines(outputPath, lines, new UTF8Encoding(false));
    }
}