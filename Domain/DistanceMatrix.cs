namespace OPT_GroteOpdracht.Domain;

/// <summary>Afstanden tussen matrixlocaties; de volgorde van MatrixNodeIds bepaalt de matrixindices.</summary>
public sealed record DistanceMatrix(
    IReadOnlyList<int> MatrixNodeIds,
    double[,] Values)
{
    public double GetDistanceMinutes(int fromNodeId, int toNodeId)
    {
        var fromIndex = FindNodeIndex(fromNodeId);
        var toIndex = FindNodeIndex(toNodeId);

        if (fromIndex < 0 || toIndex < 0)
        {
            throw new ArgumentException($"Onbekende matrixlocatie: {fromNodeId} -> {toNodeId}");
        }

        // Gebruik bewust [from, to]: de opdrachtmatrix is niet gegarandeerd symmetrisch.
        return Values[fromIndex, toIndex];
    }

    private int FindNodeIndex(int nodeId)
    {
        for (var index = 0; index < MatrixNodeIds.Count; index++)
        {
            if (MatrixNodeIds[index] == nodeId)
            {
                return index;
            }
        }

        return -1;
    }
}