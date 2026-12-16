namespace OpenSandbox2D.Core;

public readonly record struct StartRideRequest(
    string FromStationId,
    string ToStationId,
    string ToMapId,
    int ToSpawnX,
    int ToSpawnY,
    string FromNameRu,
    string FromNameEn,
    string ToNameRu,
    string ToNameEn,
    float DurationSeconds);
