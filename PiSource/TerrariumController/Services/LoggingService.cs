using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TerrariumController.Data;
using TerrariumController.Models;

namespace TerrariumController.Services;

public sealed class LoggingService : ILoggingService
{
    private static readonly Regex SnapshotTemperaturePattern = new(
        @"S(?<sensor>[123]):T=(?<value>-?\d+(?:[.,]\d+)?|n/a)C",
        RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
    private readonly AppDbContext _dbContext;
    private readonly ILogger<LoggingService> _logger;

    public LoggingService(AppDbContext dbContext, ILogger<LoggingService> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public async Task<IReadOnlyList<TemperatureSnapshot>> GetTemperatureSnapshotsAsync(
        DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken = default)
    {
        var entries = await _dbContext.LogEntries.AsNoTracking()
            .Where(item => item.EntryType == "hourly-snapshot"
                && item.TimestampUtc >= fromUtc && item.TimestampUtc <= toUtc)
            .OrderBy(item => item.TimestampUtc)
            .ThenBy(item => item.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var snapshots = new List<TemperatureSnapshot>(entries.Count);
        foreach (var entry in entries)
        {
            var temperatures = new decimal?[3];
            var matches = SnapshotTemperaturePattern.Matches(entry.Details);
            foreach (Match match in matches)
            {
                var sensorIndex = int.Parse(match.Groups["sensor"].Value, CultureInfo.InvariantCulture) - 1;
                var value = match.Groups["value"].Value;
                if (value != "n/a")
                {
                    if (decimal.TryParse(value.Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out var temperature))
                    {
                        temperatures[sensorIndex] = temperature;
                    }
                    else
                    {
                        _logger.LogWarning("Invalid temperature for sensor {SensorId} in snapshot {LogId}", sensorIndex + 1, entry.Id);
                    }
                }
            }

            if (matches.Count == 0 && !string.IsNullOrWhiteSpace(entry.Details))
            {
                _logger.LogWarning("No temperatures found in hourly snapshot {LogId}", entry.Id);
            }

            snapshots.Add(new TemperatureSnapshot(
                DateTime.SpecifyKind(entry.TimestampUtc, DateTimeKind.Utc),
                temperatures[0], temperatures[1], temperatures[2]));
        }

        return snapshots;
    }

    public async Task LogRelayChangeAsync(RelayState relayState, CancellationToken cancellationToken = default)
    {
        _dbContext.RelayStates.Add(relayState);
        _dbContext.LogEntries.Add(new LogEntry
        {
            TimestampUtc = relayState.TimestampUtc,
            EntryType = "relay-change",
            RelayId = relayState.RelayId,
            Details = $"Relay {relayState.RelayId} => {(relayState.IsOn ? "On" : "Off")} ({relayState.TriggerSource})",
            SensorId = null
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task LogHourlySnapshotAsync(IReadOnlyList<LiveSensorState> sensors, CancellationToken cancellationToken = default)
    {
        var snapshot = string.Join(", ",
            sensors.OrderBy(item => item.SensorId)
                .Select(item => $"S{item.SensorId}:T={item.TemperatureC?.ToString("0.0") ?? "n/a"}C RH={item.HumidityPercent?.ToString("0.0") ?? "n/a"}%"));

        _dbContext.LogEntries.Add(new LogEntry
        {
            TimestampUtc = DateTime.UtcNow,
            EntryType = "hourly-snapshot",
            Details = snapshot,
            SensorId = null,
            RelayId = null
        });

        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task<LogQueryResult> QueryAsync(LogQuery query, CancellationToken cancellationToken = default)
    {
        var pageSize = Math.Clamp(query.PageSize, 1, 500);
        var page = Math.Max(1, query.Page);

        var q = _dbContext.LogEntries.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(query.EntryType))
        {
            q = q.Where(item => item.EntryType == query.EntryType);
        }

        if (query.RelayId.HasValue)
        {
            q = q.Where(item => item.RelayId == query.RelayId.Value);
        }

        if (query.SensorId.HasValue)
        {
            q = q.Where(item => item.SensorId == query.SensorId.Value);
        }

        var total = await q.CountAsync(cancellationToken).ConfigureAwait(false);
        var entries = await q
            .OrderByDescending(item => item.TimestampUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return new LogQueryResult
        {
            Entries = entries,
            TotalCount = total
        };
    }

    public async Task PruneRetentionAsync(int retentionMonths, CancellationToken cancellationToken = default)
    {
        retentionMonths = Math.Clamp(retentionMonths, 1, 24);
        var cutoff = DateTime.UtcNow.AddMonths(-retentionMonths);

        var staleLogs = await _dbContext.LogEntries
            .Where(item => item.TimestampUtc < cutoff)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (staleLogs.Count == 0)
        {
            return;
        }

        _dbContext.LogEntries.RemoveRange(staleLogs);
        await _dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
