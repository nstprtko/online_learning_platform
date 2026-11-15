using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineLearningPlatform.ProgressAndCertification.Infrastructure.Persistence;

namespace OnlineLearningPlatform.ProgressAndCertification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var useInMemory = configuration.GetValue<bool>("Persistence:UseInMemoryDatabase");

        services.AddDbContext<ProgressAndCertificationDbContext>(options =>
        {
            if (useInMemory)
            {
                options.UseInMemoryDatabase("ProgressAndCertificationInMemoryDb");
            }
            else
            {
                var connectionString = configuration.GetConnectionString("ProgressAndCertificationDb")
                    ?? throw new InvalidOperationException("Missing connection string 'ProgressAndCertificationDb'.");
                
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "progress_certification");
                });
            }
        });

        return services;
    }
}