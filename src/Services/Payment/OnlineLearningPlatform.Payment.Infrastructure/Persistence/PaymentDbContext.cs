using Microsoft.EntityFrameworkCore;
using OnlineLearningPlatform.Payment.Domain.Aggregates;

namespace OnlineLearningPlatform.Payment.Infrastructure.Persistence;

internal sealed class PaymentDbContext : DbContext
{
    public PaymentDbContext(DbContextOptions<PaymentDbContext> options) : base(options) { }

    public DbSet<PaymentPurchase> Payments => Set<PaymentPurchase>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PaymentPurchase>(entity =>
        {
            entity.HasKey(p => p.Id);
            
            entity.OwnsOne(p => p.CardDetails, card =>
            {
                card.Property(c => c.Number).HasColumnName("CardNumber");
                card.Property(c => c.Issuer).HasColumnName("CardIssuer");
            });
        });

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(PaymentDbContext).Assembly);
    }
}