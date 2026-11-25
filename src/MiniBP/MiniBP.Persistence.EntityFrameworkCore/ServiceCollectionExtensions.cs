using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MiniBP.BPMS.Abstractions;

namespace MiniBP.Persistence.EntityFrameworkCore;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMiniBpEntityFrameworkPersistence(
        this IServiceCollection services,
        Action<DbContextOptionsBuilder> configureDbContext)
    {
        services.AddDbContext<MiniBpDbContext>(configureDbContext);
        services.AddScoped<IRuntimeStore, EntityFrameworkRuntimeStore>();
        services.AddScoped<ICaseService, CaseService>();
        services.AddScoped<IDutyService, DutyService>();
        return services;
    }
}
