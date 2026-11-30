using System.Reflection;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Booking.Dal.Migrations;

/// <summary>
/// Міграції схеми CinemaBooking для змін після Лаб. 01 (схема з db/p1 створюється лише раз, при створенні тому).
/// Скрипти — вбудовані ресурси Migrations/NNN_*.sql; застосовуються по порядку номерів, кожен — один раз і в транзакції.
/// Історія — таблиця dbo.SchemaMigrations (аналог __EFMigrationsHistory для ADO.NET-сервісу).
/// </summary>
public static partial class SchemaMigrator
{
    [GeneratedRegex(@"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex BatchSeparator();

    /// <summary>
    /// Лаб. 10: якщо бази ще немає — створити її скриптами Лаб. 01 (db/p1: schema → procedures → seed → security, вбудовані в збірку).
    /// Під Aspire базу створює AppHost (WithCreationScript); у Kubernetes AppHost немає, тому сервіс робить це сам.
    /// Скрипти розраховані на виконання з master (CREATE DATABASE, USE) — тож підключення йде до master.
    /// </summary>
    /// <returns>true — базу створено щойно.</returns>
    public static async Task<bool> EnsureDatabaseAsync(string connectionString, CancellationToken ct = default)
    {
        var target = new SqlConnectionStringBuilder(connectionString);
        var database = target.InitialCatalog;
        var master = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" };

        await using var connection = new SqlConnection(master.ConnectionString);
        await connection.OpenAsync(ct);
        if (await connection.ExecuteScalarAsync<int?>(new CommandDefinition("SELECT DB_ID(@database)", new { database }, cancellationToken: ct)) is not null)
            return false;

        var assembly = typeof(SchemaMigrator).Assembly;
        foreach (var name in new[] { "schema", "procedures", "seed", "security" })
        {
            await using var stream = assembly.GetManifestResourceStream($"Booking.Dal.Bootstrap.{name}.sql")
                ?? throw new InvalidOperationException($"Bootstrap script {name}.sql is not embedded");
            using var reader = new StreamReader(stream);
            var script = await reader.ReadToEndAsync(ct);
            foreach (var batch in BatchSeparator().Split(script).Where(b => !string.IsNullOrWhiteSpace(b)))
                await connection.ExecuteAsync(new CommandDefinition(batch, commandTimeout: 120, cancellationToken: ct));
        }
        return true;
    }

    /// <returns>Назви застосованих цього разу міграцій.</returns>
    public static async Task<IReadOnlyList<string>> MigrateAsync(string connectionString, CancellationToken ct = default)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        await connection.ExecuteAsync(new CommandDefinition("""
            IF OBJECT_ID(N'dbo.SchemaMigrations', N'U') IS NULL
            CREATE TABLE dbo.SchemaMigrations (
                MigrationId NVARCHAR(150) NOT NULL CONSTRAINT PK_SchemaMigrations PRIMARY KEY,
                AppliedAt   DATETIME2(3)  NOT NULL CONSTRAINT DF_SchemaMigrations_AppliedAt DEFAULT (SYSUTCDATETIME())
            );
            """, cancellationToken: ct));

        var applied = (await connection.QueryAsync<string>(new CommandDefinition(
            "SELECT MigrationId FROM dbo.SchemaMigrations", cancellationToken: ct))).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var assembly = typeof(SchemaMigrator).Assembly;
        var result = new List<string>();
        foreach (var (id, resource) in Scripts(assembly).Where(s => !applied.Contains(s.Id)))
        {
            await using var stream = assembly.GetManifestResourceStream(resource)!;
            using var reader = new StreamReader(stream);
            var script = await reader.ReadToEndAsync(ct);

            await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(ct);
            foreach (var batch in BatchSeparator().Split(script).Where(b => !string.IsNullOrWhiteSpace(b)))
                await connection.ExecuteAsync(new CommandDefinition(batch, transaction: tx, cancellationToken: ct));
            await connection.ExecuteAsync(new CommandDefinition(
                "INSERT dbo.SchemaMigrations (MigrationId) VALUES (@id)", new { id }, tx, cancellationToken: ct));
            await tx.CommitAsync(ct);
            result.Add(id);
        }
        return result;
    }

    /// <summary>Вбудовані скрипти: Booking.Dal.Migrations.001_Lab08_CatalogSync.sql → Id "001_Lab08_CatalogSync".</summary>
    private static IEnumerable<(string Id, string Resource)> Scripts(Assembly assembly)
    {
        const string prefix = "Booking.Dal.Migrations.";
        return assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(prefix, StringComparison.Ordinal) && n.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .Select(n => (Id: n[prefix.Length..^4], Resource: n))
            .OrderBy(s => s.Id, StringComparer.Ordinal);
    }
}
