using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineLearningPlatform.Payment.Infrastructure.Persistence;

namespace OnlineLearningPlatform.Payment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var useInMemory = configuration.GetValue<bool>("Persistence:UseInMemoryDatabase");

        services.AddDbContext<PaymentDbContext>(options =>
        {
            if (useInMemory)
            {
                options.UseInMemoryDatabase("PaymentInMemoryDb");
            }
            else
            {
                var connectionString = configuration.GetConnectionString("PaymentDb")
                    ?? throw new InvalidOperationException("Missing connection string 'PaymentDb'.");
                
                options.UseSqlServer(connectionString, sqlOptions =>
                {
                    sqlOptions.MigrationsHistoryTable("__EFMigrationsHistory", "payment");
                });
            }
        });

        return services;
    }
}