using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.MsSql;
using Testcontainers.Redis;

namespace OnlineLearningPlatform.Enrollment.Integration.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnrollmentIntegrationCollection :
    ICollectionFixture<EnrollmentIntegrationFactory>
{
    public const string Name = "Enrollment SQL and Redis integration";
}

public sealed class EnrollmentIntegrationFactory :
    WebApplicationFactory<Program>,
    IAsyncLifetime
{
    private const string SqlPassword = "TestOnly_Strong_Sql_Password_2026!";
    private readonly string _databaseName =
        $"EnrollmentIntegration_{Guid.NewGuid():N}";
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder(
            "mcr.microsoft.com/mssql/server:2022-latest")
        .WithPassword(SqlPassword)
        .Build();
    private readonly RedisContainer _redisContainer = new RedisBuilder(
            "redis:7-alpine")
        .Build();

    public string SqlConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await Task.WhenAll(
            _sqlContainer.StartAsync(),
            _redisContainer.StartAsync());

        var masterConnection = new SqlConnectionStringBuilder(
            _sqlContainer.GetConnectionString())
        {
            InitialCatalog = "master"
        };
        await using var connection = new SqlConnection(masterConnection.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE [{_databaseName}]";
        await command.ExecuteNonQueryAsync();

        SqlConnectionString = new SqlConnectionStringBuilder(
            _sqlContainer.GetConnectionString())
        {
            InitialCatalog = _databaseName
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var redisConnectionString =
            $"{_redisContainer.Hostname}:{_redisContainer.GetMappedPublicPort(6379)}," +
            "abortConnect=false";

        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Persistence:Provider"] = "SqlServer",
                    ["Kafka:Enabled"] = "false",
                    ["ConnectionStrings:DefaultConnection"] = SqlConnectionString,
                    ["ConnectionStrings:Redis"] = redisConnectionString
                });
        });
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _redisContainer.DisposeAsync();
        await _sqlContainer.DisposeAsync();
    }
}
