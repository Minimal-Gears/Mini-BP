using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MiniBP.BPMS.Abstractions;

namespace MiniBP.Persistence.EntityFrameworkCore;

public static class ServiceCollectionExtensions
{
    /// <param name="schema">
    /// Schema that owns the Mini-BP tables. The shipped migration creates <see cref="MiniBpPersistenceOptions.DefaultSchema"/>;
    /// a host that wants another schema must generate its own migration with <c>MINIBP_DESIGN_SCHEMA</c> set.
    /// </param>
    public static IServiceCollection AddMiniBpEntityFrameworkPersistence(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> configureDbContext,
        string schema = MiniBpPersistenceOptions.DefaultSchema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schema);
        services.Configure<MiniBpPersistenceOptions>(options => options.Schema = schema);
        services.AddDbContext<MiniBpDbContext>(options => {
            configureDbContext(options);
            options.ReplaceService<IModelCacheKeyFactory, MiniBpModelCacheKeyFactory>();
        });
        services.AddScoped<IRuntimeStore, EntityFrameworkRuntimeStore>();
        services.AddScoped<ICaseService, CaseService>();
        services.AddScoped<IDutyService, DutyService>();
        return services;
    }
}
