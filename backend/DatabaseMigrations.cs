using Npgsql;

static class DatabaseMigrations
{
    public static async Task Apply(NpgsqlDataSource database)
    {
        await using var connection = await database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var setup = new NpgsqlCommand("""
            SELECT pg_advisory_xact_lock(73418842);
            CREATE TABLE IF NOT EXISTS schema_migrations (name text PRIMARY KEY);
            """, connection, transaction))
            await setup.ExecuteNonQueryAsync();

        var assembly = typeof(DatabaseMigrations).Assembly;
        foreach (var name in assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith(".sql", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
        {
            await using var record = new NpgsqlCommand(
                "INSERT INTO schema_migrations(name) VALUES ($1) ON CONFLICT DO NOTHING", connection, transaction);
            record.Parameters.Add(new NpgsqlParameter { Value = name });
            if (await record.ExecuteNonQueryAsync() == 0)
                continue;
            using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
            await using var migration = new NpgsqlCommand(await reader.ReadToEndAsync(), connection, transaction);
            await migration.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
    }
}
