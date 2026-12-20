namespace OPT_GroteOpdracht.Domain;

/// <summary>Een bedrijf dat volgens een vaste frequentie afval laat ophalen.</summary>
public sealed record Address(
    int Id,
    int MatrixNodeId,
    int RequiredVisitsPerWeek,
    double WasteVolumeLitresPerVisit,
    TimeSpan ServiceDuration);