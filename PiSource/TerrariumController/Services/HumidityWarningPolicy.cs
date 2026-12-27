namespace TerrariumController.Services;

public static class HumidityWarningPolicy
{
    public static bool IsOutOfRange(decimal? humidityPercent, bool enabled, decimal minimumPercent, decimal maximumPercent)
    {
        return enabled
            && humidityPercent.HasValue
            && (humidityPercent.Value < minimumPercent || humidityPercent.Value > maximumPercent);
    }
}
