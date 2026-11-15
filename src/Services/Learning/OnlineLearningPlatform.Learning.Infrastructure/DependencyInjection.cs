using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineLearningPlatform.Learning.Infrastructure.Persistence;

namespace OnlineLearningPlatform.Learning.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var useInMemory = configuration.GetValue<bool>("Persistence:UseInMemoryDatabase");

        services.AddDbContext<LearningDbContext>(options =>
        {
            if (useInMemory)
            {
                options.UseInMemoryDatabase("LearningInMemoryDb");
            }
            else
            {
                var connectionString = configuration.GetConnectionString("LearningDb")
                    ?? throw new InvalidOperationException("Missing connection string 'LearningDb'.");
                
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "learning");
                });
            }
        });

        return services;
    }
}