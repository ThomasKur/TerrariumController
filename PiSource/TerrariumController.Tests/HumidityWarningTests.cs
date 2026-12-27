using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TerrariumController.Data;
using TerrariumController.Services;

namespace TerrariumController.Tests;

public sealed class HumidityWarningPolicyTests
{
    [Theory]
    [InlineData(49, true)]
    [InlineData(50, false)]
    [InlineData(70, false)]
    [InlineData(71, true)]
    public void IsOutOfRange_UsesInclusiveRange(int humidity, bool expected)
    {
        var result = HumidityWarningPolicy.IsOutOfRange(humidity, true, 50m, 70m);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void IsOutOfRange_ReturnsFalse_WhenDisabledOrHumidityIsMissing()
    {
        Assert.False(HumidityWarningPolicy.IsOutOfRange(40m, false, 50m, 70m));
        Assert.False(HumidityWarningPolicy.IsOutOfRange(null, true, 50m, 70m));
    }

    [Fact]
    public async Task SettingsService_PersistsHumidityWarningSettingsPerSensor()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();
        var settingsService = new SettingsService(dbContext);

        var settings = await settingsService.GetAsync();
        settings.Sensor1HumidityWarningEnabled = false;
        settings.Sensor1HumidityMinPercent = 45m;
        settings.Sensor1HumidityMaxPercent = 65m;
        settings.Sensor2HumidityWarningEnabled = true;
        settings.Sensor2HumidityMinPercent = 40m;
        settings.Sensor2HumidityMaxPercent = 60m;
        settings.Sensor3HumidityWarningEnabled = true;
        settings.Sensor3HumidityMinPercent = 55m;
        settings.Sensor3HumidityMaxPercent = 75m;

        await settingsService.UpdateAsync(settings);
        var savedSettings = await settingsService.GetAsync();

        Assert.False(savedSettings.Sensor1HumidityWarningEnabled);
        Assert.Equal(45m, savedSettings.Sensor1HumidityMinPercent);
        Assert.Equal(65m, savedSettings.Sensor1HumidityMaxPercent);
        Assert.True(savedSettings.Sensor2HumidityWarningEnabled);
        Assert.Equal(40m, savedSettings.Sensor2HumidityMinPercent);
        Assert.Equal(60m, savedSettings.Sensor2HumidityMaxPercent);
        Assert.True(savedSettings.Sensor3HumidityWarningEnabled);
        Assert.Equal(55m, savedSettings.Sensor3HumidityMinPercent);
        Assert.Equal(75m, savedSettings.Sensor3HumidityMaxPercent);
    }
}
