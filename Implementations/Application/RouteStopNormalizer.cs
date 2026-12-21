using OPT_GroteOpdracht.Domain;

namespace OPT_GroteOpdracht.Implementations.Application;

internal static class RouteStopNormalizer
{
    public static void Normalize(CollectionRoute route)
    {
        var stops = route.IntermediateAddressIds;
        if (!stops.Any(addressId => addressId != 0))
        {
            stops.Clear();
            return;
        }

        for (var index = 0; index < stops.Count;)
        {
            if (stops[index] == 0 && (index == 0 || stops[index - 1] == 0))
            {
                stops.RemoveAt(index);
            }
            else
            {
                index++;
            }
        }
    }
}
