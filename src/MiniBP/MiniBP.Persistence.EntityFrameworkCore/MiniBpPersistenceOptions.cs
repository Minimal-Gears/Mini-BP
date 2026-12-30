namespace MiniBP.Persistence.EntityFrameworkCore;

public sealed class MiniBpPersistenceOptions
{
    public const string DefaultSchema = "minibp";

    /// <summary>Schema that owns the Mini-BP tables. The shipped migration creates this schema.</summary>
    public string Schema { get; set; } = DefaultSchema;

    /// <summary>
    /// SQLite has no schemas and cannot run the schema-qualified migration, so the schema is skipped
    /// on SQLite at runtime and only projected into the model while a migration is being generated.
    /// </summary>
    internal bool ApplySchemaOnSqlite { get; init; }
}
