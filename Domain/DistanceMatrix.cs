namespace OPT_GroteOpdracht.Domain;

/// <summary>Afstanden tussen matrixlocaties; de volgorde van MatrixNodeIds bepaalt de matrixindices.</summary>
public sealed record DistanceMatrix(
    IReadOnlyList<int> MatrixNodeIds,
    double[,] Values)
{
    private readonly Dictionary<int, int> _indexes = MatrixNodeIds
        .Select((nodeId, index) => (nodeId, index))
        .ToDictionary(item => item.nodeId, item => item.index);

    public double GetDistanceMinutes(int fromNodeId, int toNodeId)
    {
        if (!_indexes.TryGetValue(fromNodeId, out var fromIndex)
            || !_indexes.TryGetValue(toNodeId, out var toIndex))
        {
            throw new ArgumentException($"Onbekende matrixlocatie: {fromNodeId} -> {toNodeId}");
        }

        // Gebruik bewust [from, to]: de opdrachtmatrix is niet gegarandeerd symmetrisch.
        return Values[fromIndex, toIndex];
    }

}