using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TerrariumController.Components.Shared;
using TerrariumController.Data;
using TerrariumController.Models;
using TerrariumController.Services;

namespace TerrariumController.Tests;

public sealed class TemperatureHistoryTests
{
    [Fact]
    public async Task SnapshotQuery_FiltersAndParsesBothDecimalFormatsAndMissingValues()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var start = new DateTime(2026, 12, 24, 12, 0, 0, DateTimeKind.Utc);
        var end = start.AddDays(3);
        db.LogEntries.AddRange(
            Entry(start.AddTicks(-1), "S1:T=99.0C RH=50.0%"),
            Entry(start.AddHours(2), "S1:T=25,5C RH=51,0%, S2:T=n/aC RH=n/a%, S3:T=-1.2C RH=40.0%"),
            Entry(start, "S1:T=29.0C RH=50.0%"),
            Entry(end.AddTicks(1), "S1:T=100.0C RH=50.0%"),
            new LogEntry { TimestampUtc = start.AddHours(1), EntryType = "relay-change", Details = "S1:T=70.0C" });
        await db.SaveChangesAsync();

        var service = new LoggingService(db, NullLogger<LoggingService>.Instance);
        var snapshots = await service.GetTemperatureSnapshotsAsync(start, end);

        Assert.Equal(2, snapshots.Count);
        Assert.Equal(start, snapshots[0].TimestampUtc);
        Assert.Equal(29m, snapshots[0].Sensor1);
        Assert.Equal(25.5m, snapshots[1].Sensor1);
        Assert.Null(snapshots[1].Sensor2);
        Assert.Equal(-1.2m, snapshots[1].Sensor3);
    }

    [Fact]
    public async Task Chart_ShowsNamesAndBreaksLinesAtMissingReadings()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        var now = DateTime.UtcNow;
        db.LogEntries.AddRange(
            Entry(now.AddHours(-3), "S1:T=25.0C RH=50.0%, S2:T=27.0C RH=50.0%"),
            Entry(now.AddHours(-2), "S1:T=26.0C RH=50.0%, S2:T=27.5C RH=50.0%"),
            Entry(now.AddHours(-1), "S1:T=n/aC RH=n/a%, S2:T=28.0C RH=50.0%"),
            Entry(now.AddMinutes(-1), "S1:T=28.0C RH=50.0%, S2:T=28.5C RH=50.0%"));
        await db.SaveChangesAsync();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ILoggingService>(new LoggingService(db, NullLogger<LoggingService>.Instance))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(TemperatureHistory.Sensor1Name)] = "Warm side",
                [nameof(TemperatureHistory.Sensor2Name)] = "Cool side",
                [nameof(TemperatureHistory.Sensor3Name)] = "Arena"
            });
            var output = await renderer.RenderComponentAsync<TemperatureHistory>(parameters);
            return output.ToHtmlString();
        });

        Assert.Contains("Warm side", html);
        Assert.Contains("Cool side", html);
        Assert.Contains("Arena", html);
        Assert.DoesNotContain("NaN", html);
        var path = Regex.Match(html, "class=\"chart-line chart-sensor-1\" d=\"([^\"]*)\"").Groups[1].Value;
        Assert.Equal(2, path.Count(character => character == 'M'));
        Assert.Single(path, character => character == 'L');
    }

    [Fact]
    public async Task Chart_ShowsMessageWhenNoSnapshotsExist()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = CreateContext(connection);
        await db.Database.EnsureCreatedAsync();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<ILoggingService>(new LoggingService(db, NullLogger<LoggingService>.Instance))
            .BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var output = await renderer.RenderComponentAsync<TemperatureHistory>();
            return output.ToHtmlString();
        });

        Assert.Contains("No temperature snapshots available.", html);
        Assert.DoesNotContain("<svg", html);
    }

    private static AppDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options);

    private static LogEntry Entry(DateTime time, string details) =>
        new() { TimestampUtc = time, EntryType = "hourly-snapshot", Details = details };
}
