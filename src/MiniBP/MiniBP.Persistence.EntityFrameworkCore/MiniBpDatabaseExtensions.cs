using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace MiniBP.Persistence.EntityFrameworkCore;

public static class MiniBpDatabaseExtensions
{
    /// <summary>
    /// Applies pending Mini-BP migrations, or creates the tables from the model on SQLite, which has
    /// no schemas and therefore cannot run the schema-qualified migrations shipped with Mini-BP.
    /// </summary>
    public static async Task InitializeMiniBpDatabaseAsync(
        this DatabaseFacade database,
        CancellationToken cancellationToken = default)
    {
        if (database.IsSqlite()) {
            await database.EnsureCreatedAsync(cancellationToken);
            return;
        }

        await database.MigrateAsync(cancellationToken);
    }
}
