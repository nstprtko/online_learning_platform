using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;
using OnlineLearningPlatform.Enrollment.Infrastructure.Repositories;

namespace OnlineLearningPlatform.Enrollment.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddEnrollmentInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var provider = configuration["Persistence:Provider"];
        var connectionString =
            configuration.GetConnectionString("DefaultConnection");

        services.AddDbContext<EnrollmentDbContext>(options =>
        {
            if (string.Equals(
                    provider,
                    "InMemory",
                    StringComparison.OrdinalIgnoreCase))
            {
                options.UseInMemoryDatabase(
                    configuration["Persistence:DatabaseName"] ?? "Enrollment");
            }
            else if (string.Equals(
                         provider,
                         "SqlServer",
                         StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(connectionString))
                {
                    throw new InvalidOperationException(
                        "SQL Server connection string is missing.");
                }

                options.UseSqlServer(connectionString);
            }
            else
            {
                throw new InvalidOperationException(
                    $"Unsupported Enrollment persistence provider: {provider}");
            }
        });

        services.AddScoped<SqlEnrollmentRepository>();
        services.AddScoped<IEnrollmentRepository>(
            providerServices =>
                providerServices.GetRequiredService<SqlEnrollmentRepository>());
        services.AddScoped<IEnrollmentQueries>(
            providerServices =>
                providerServices.GetRequiredService<SqlEnrollmentRepository>());
        services.AddScoped<IIdempotencyExecutor, SqlIdempotencyExecutor>();

        return services;
    }

    public static async Task InitializeEnrollmentDatabaseAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<EnrollmentDbContext>();
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
    }
}
