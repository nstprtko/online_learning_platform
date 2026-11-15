using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineLearningPlatform.Assessment.Infrastructure.Persistence;

namespace OnlineLearningPlatform.Assessment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var useInMemory = configuration.GetValue<bool>("Persistence:UseInMemoryDatabase");

        services.AddDbContext<AssessmentDbContext>(options =>
        {
            if (useInMemory)
            {
                options.UseInMemoryDatabase("AssessmentInMemoryDb");
            }
            else
            {
                var connectionString = configuration.GetConnectionString("AssessmentDb")
                    ?? throw new InvalidOperationException("Missing connection string 'AssessmentDb'.");
                
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "assessment");
                });
            }
        });

        return services;
    }
}