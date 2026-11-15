using Microsoft.EntityFrameworkCore;

namespace OnlineLearningPlatform.ProgressAndCertification.Infrastructure.Persistence;

internal sealed class ProgressAndCertificationDbContext : DbContext
{
    public ProgressAndCertificationDbContext(DbContextOptions<ProgressAndCertificationDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ProgressAndCertificationDbContext).Assembly);
    }
}