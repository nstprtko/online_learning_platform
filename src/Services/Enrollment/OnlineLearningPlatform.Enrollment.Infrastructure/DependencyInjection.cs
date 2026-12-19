using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OnlineLearningPlatform.Enrollment.Application.Events;
using OnlineLearningPlatform.Enrollment.Application.Interfaces;
using OnlineLearningPlatform.Enrollment.Application.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Idempotency;
using OnlineLearningPlatform.Enrollment.Infrastructure.Messaging;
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
        services.AddScoped<IEnrollmentEventOutbox, SqlEnrollmentEventOutbox>();
        services.AddScoped<IIdempotencyExecutor, SqlIdempotencyExecutor>();

        if (bool.TryParse(configuration["Kafka:Enabled"], out var kafkaEnabled) &&
            kafkaEnabled)
        {
            var bootstrapServers = configuration["Kafka:BootstrapServers"];
            if (string.IsNullOrWhiteSpace(bootstrapServers))
            {
                throw new InvalidOperationException(
                    "Kafka bootstrap servers are required when Kafka is enabled.");
            }

            services.AddSingleton<IEnrollmentKafkaProducer>(
                _ => new ConfluentEnrollmentKafkaProducer(bootstrapServers));
            services.AddScoped<EnrollmentOutboxBatchPublisher>();
            services.AddHostedService<EnrollmentOutboxPublisher>();
        }

        var redisConnectionString =
            configuration.GetConnectionString("Redis");
        if (string.IsNullOrWhiteSpace(redisConnectionString))
        {
            services.AddDistributedMemoryCache();
        }
        else
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = "online-learning-platform:enrollment:";
            });
        }

        return services;
    }

    public static async Task InitializeEnrollmentDatabaseAsync(
        this IServiceProvider serviceProvider,
        CancellationToken cancellationToken = default)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var dbContext = scope.ServiceProvider
            .GetRequiredService<EnrollmentDbContext>();
        if (dbContext.Database.IsRelational())
        {
            await dbContext.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        }
    }
}
