using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace TerrariumController.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(AppDbContext dbContext, CancellationToken cancellationToken = default)
    {
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);
        var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using (var command = dbContext.Database.GetDbConnection().CreateCommand())
        {
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "PRAGMA table_info(\"Settings\")";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                columns.Add(reader.GetString(1));
            }
        }

        var nameColumns = new[]
        {
            (Name: "Sensor1Name", Sql: "ALTER TABLE \"Settings\" ADD COLUMN \"Sensor1Name\" TEXT NOT NULL DEFAULT 'Nest 1'"),
            (Name: "Sensor2Name", Sql: "ALTER TABLE \"Settings\" ADD COLUMN \"Sensor2Name\" TEXT NOT NULL DEFAULT 'Nest 2'"),
            (Name: "Sensor3Name", Sql: "ALTER TABLE \"Settings\" ADD COLUMN \"Sensor3Name\" TEXT NOT NULL DEFAULT 'Arena'")
        };

        foreach (var column in nameColumns)
        {
            if (!columns.Contains(column.Name))
            {
                await dbContext.Database.ExecuteSqlRawAsync(column.Sql, cancellationToken);
            }
        }

        await transaction.CommitAsync(cancellationToken);
    }
}
