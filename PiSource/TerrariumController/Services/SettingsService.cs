using Microsoft.EntityFrameworkCore;
using TerrariumController.Data;
using TerrariumController.Models;

namespace TerrariumController.Services;

public sealed class SettingsService : ISettingsService
{
    private const int SettingsRowId = 1;
    private readonly AppDbContext _dbContext;

    public SettingsService(AppDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Settings> GetAsync(CancellationToken cancellationToken = default)
    {
        var settings = await _dbContext.Settings
            .AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == SettingsRowId, cancellationToken)
            .ConfigureAwait(false);

        if (settings is not null)
        {
            return settings;
        }

        settings = new Settings { Id = SettingsRowId };
        _dbContext.Settings.Add(settings);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return settings;
    }

    public async Task UpdateAsync(Settings settings, CancellationToken cancellationToken = default)
    {
        settings.Sensor1Name = ValidateSensorName(settings.Sensor1Name, nameof(settings.Sensor1Name));
        settings.Sensor2Name = ValidateSensorName(settings.Sensor2Name, nameof(settings.Sensor2Name));
        settings.Sensor3Name = ValidateSensorName(settings.Sensor3Name, nameof(settings.Sensor3Name));
        settings.Id = SettingsRowId;
        settings.RetentionMonths = Math.Clamp(settings.RetentionMonths, 1, 24);
        settings.HysteresisC = Math.Clamp(settings.HysteresisC, 0.1m, 5m);
        settings.Sensor1TemperatureThresholdC = Math.Clamp(settings.Sensor1TemperatureThresholdC, 10m, 45m);
        settings.Sensor2TemperatureThresholdC = Math.Clamp(settings.Sensor2TemperatureThresholdC, 10m, 45m);
        settings.Sensor3TemperatureThresholdC = Math.Clamp(settings.Sensor3TemperatureThresholdC, 10m, 45m);
        settings.PollIntervalSeconds = Math.Clamp(settings.PollIntervalSeconds, 1, 60);
        (settings.Sensor1HumidityMinPercent, settings.Sensor1HumidityMaxPercent) = NormalizeHumidityRange(
            settings.Sensor1HumidityMinPercent,
            settings.Sensor1HumidityMaxPercent,
            nameof(settings.Sensor1HumidityMinPercent));
        (settings.Sensor2HumidityMinPercent, settings.Sensor2HumidityMaxPercent) = NormalizeHumidityRange(
            settings.Sensor2HumidityMinPercent,
            settings.Sensor2HumidityMaxPercent,
            nameof(settings.Sensor2HumidityMinPercent));
        (settings.Sensor3HumidityMinPercent, settings.Sensor3HumidityMaxPercent) = NormalizeHumidityRange(
            settings.Sensor3HumidityMinPercent,
            settings.Sensor3HumidityMaxPercent,
            nameof(settings.Sensor3HumidityMinPercent));
        settings.DaylightOnMinutes = Math.Clamp(settings.DaylightOnMinutes, 0, 1439);
        settings.DaylightOffMinutes = Math.Clamp(settings.DaylightOffMinutes, 0, 1439);
        settings.CameraWidth = Math.Clamp(settings.CameraWidth, 320, 3840);
        settings.CameraHeight = Math.Clamp(settings.CameraHeight, 240, 2160);
        settings.CameraFps = Math.Clamp(settings.CameraFps, 1, 60);

        var existingSettings = await _dbContext.Settings
            .SingleOrDefaultAsync(item => item.Id == SettingsRowId, cancellationToken)
            .ConfigureAwait(false);

        if (existingSettings is null)
        {
            _dbContext.Settings.Add(settings);
        }
        else
        {
            _dbContext.Entry(existingSettings).CurrentValues.SetValues(settings);
        }

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static string ValidateSensorName(string name, string parameterName)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > Settings.MaxSensorNameLength)
        {
            throw new ArgumentException($"Sensor names must contain 1-{Settings.MaxSensorNameLength} characters.", parameterName);
        }

        return name.Trim();
    }

    private static (decimal Minimum, decimal Maximum) NormalizeHumidityRange(decimal minimum, decimal maximum, string parameterName)
    {
        minimum = Math.Clamp(minimum, 0m, 100m);
        maximum = Math.Clamp(maximum, 0m, 100m);
        if (minimum > maximum)
        {
            throw new ArgumentException("Humidity minimum must not exceed its maximum.", parameterName);
        }

        return (minimum, maximum);
    }

    public Task<long> GetDatabaseSizeBytesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var dbPath = _dbContext.Database.GetDbConnection().DataSource;
        var file = new FileInfo(dbPath);
        return Task.FromResult(file.Exists ? file.Length : 0L);
    }

    public async Task CompactDatabaseAsync(CancellationToken cancellationToken = default)
    {
        await _dbContext.Database.ExecuteSqlRawAsync("VACUUM;", cancellationToken).ConfigureAwait(false);
    }
}