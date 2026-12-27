using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TerrariumController.Data;
using TerrariumController.Services;

namespace TerrariumController.Tests;

public sealed class SensorNameTests
{
    [Fact]
    public async Task Initialize_UpdatesExistingDatabaseAndPreservesSavedSettings()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new AppDbContext(options);
        await dbContext.Database.EnsureCreatedAsync();
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE \"Settings\" DROP COLUMN \"Sensor1Name\"");
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE \"Settings\" DROP COLUMN \"Sensor2Name\"");
        await dbContext.Database.ExecuteSqlRawAsync("ALTER TABLE \"Settings\" DROP COLUMN \"Sensor3Name\"");
        await dbContext.Database.ExecuteSqlRawAsync("UPDATE \"Settings\" SET \"Sensor1TemperatureThresholdC\" = '31.5' WHERE \"Id\" = 1");

        await DatabaseInitializer.InitializeAsync(dbContext);
        var service = new SettingsService(dbContext);
        var settings = await service.GetAsync();

        Assert.Equal("Nest 1", settings.Sensor1Name);
        Assert.Equal("Nest 2", settings.Sensor2Name);
        Assert.Equal("Arena", settings.Sensor3Name);
        Assert.Equal(31.5m, settings.Sensor1TemperatureThresholdC);

        settings.Sensor1Name = "  Warm side  ";
        settings.Sensor2Name = "Cool side";
        settings.Sensor3Name = "Vivarium";
        await service.UpdateAsync(settings);
        await DatabaseInitializer.InitializeAsync(dbContext);
        var savedSettings = await service.GetAsync();

        Assert.Equal("Warm side", savedSettings.Sensor1Name);
        Assert.Equal("Cool side", savedSettings.Sensor2Name);
        Assert.Equal("Vivarium", savedSettings.Sensor3Name);
        Assert.Equal(31.5m, savedSettings.Sensor1TemperatureThresholdC);
    }

    [Fact]
    public async Task Update_RejectsEmptyOrOverlongSensorNames()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var dbContext = new AppDbContext(options);
        await DatabaseInitializer.InitializeAsync(dbContext);
        var service = new SettingsService(dbContext);
        var settings = await service.GetAsync();

        settings.Sensor1Name = "  ";
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(settings));
        settings.Sensor1Name = new string('x', 65);
        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(settings));

        var savedSettings = await service.GetAsync();
        Assert.Equal("Nest 1", savedSettings.Sensor1Name);
    }
}
