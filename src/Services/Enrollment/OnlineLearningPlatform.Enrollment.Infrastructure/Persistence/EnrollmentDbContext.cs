using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Enrollment.Infrastructure.Idempotency;
using EnrollmentAggregate = OnlineLearningPlatform.Enrollment.Domain.Enrollments.Enrollment;

namespace OnlineLearningPlatform.Enrollment.Infrastructure.Persistence;

internal sealed class EnrollmentDbContext : DbContext
{
    public EnrollmentDbContext(
        DbContextOptions<EnrollmentDbContext> options)
        : base(options)
    {
    }

    public DbSet<EnrollmentAggregate> Enrollments =>
        Set<EnrollmentAggregate>();

    internal DbSet<EnrollmentOutboxMessage> OutboxMessages =>
        Set<EnrollmentOutboxMessage>();

    internal DbSet<IdempotencyRequest> IdempotencyRequests =>
        Set<IdempotencyRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EnrollmentAggregate>(entity =>
        {
            entity.ToTable("Enrollments");
            entity.HasKey(enrollment => enrollment.Id);
            entity.Property(enrollment => enrollment.Id).ValueGeneratedNever();
            entity.Property(enrollment => enrollment.StudentId).IsRequired();
            entity.Property(enrollment => enrollment.CourseId).IsRequired();
            entity.Property(enrollment => enrollment.IsActive).IsRequired();
            entity.Property(enrollment => enrollment.Source).HasMaxLength(20);
            entity.Property(enrollment => enrollment.CancellationReason)
                .HasMaxLength(250);
        });

        modelBuilder.Entity<IdempotencyRequest>(entity =>
        {
            entity.ToTable("IdempotentRequests");
            entity.HasKey(request => new
            {
                request.Operation,
                request.IdempotencyKey
            });
            entity.Property(request => request.Operation)
                .HasColumnType("varchar(160)")
                .IsRequired();
            entity.Property(request => request.RequestPayloadHash)
                .HasColumnType("char(64)")
                .IsRequired();
            entity.Property(request => request.State)
                .HasColumnType("varchar(16)")
                .IsRequired();
            entity.Property(request => request.ResponseBody)
                .HasColumnType("nvarchar(max)");
            entity.Property(request => request.ResponseHeaders)
                .HasColumnType("nvarchar(max)");
            entity.HasIndex(request => request.ExpiresAtUtc);
        });

        modelBuilder.Entity<EnrollmentOutboxMessage>(entity =>
        {
            entity.ToTable("EnrollmentOutboxMessages");
            entity.HasKey(message => message.Id);
            entity.Property(message => message.EventType)
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(message => message.Payload)
                .HasColumnType("nvarchar(max)")
                .IsRequired();
            entity.Property(message => message.PartitionKey).IsRequired();
            entity.Property(message => message.OccurredOnUtc).IsRequired();
            entity.Property(message => message.CreatedAtUtc).IsRequired();
            entity.HasIndex(message => new
            {
                message.PublishedAtUtc,
                message.CreatedAtUtc
            });
        });
    }
}
