namespace TerrariumController.Models;

public sealed record TemperatureSnapshot(
    DateTime TimestampUtc,
    decimal? Sensor1,
    decimal? Sensor2,
    decimal? Sensor3);
