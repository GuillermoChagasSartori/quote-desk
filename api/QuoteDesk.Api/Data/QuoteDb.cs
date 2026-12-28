using Microsoft.EntityFrameworkCore;
using QuoteDesk.Api.Domain;

namespace QuoteDesk.Api.Data;

public class QuoteDb(DbContextOptions<QuoteDb> options) : DbContext(options)
{
    public DbSet<Quote> Quotes => Set<Quote>();
    public DbSet<TruckModel> Models => Set<TruckModel>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Quote>(q =>
        {
            q.Property(x => x.Number).UseIdentityAlwaysColumn();
            q.HasIndex(x => x.Number).IsUnique();
            q.HasIndex(x => x.Status);
            q.Property(x => x.Customer).HasMaxLength(200);
            q.Property(x => x.RejectionReason).HasMaxLength(500);
            q.Property(x => x.DiscountPercent).HasPrecision(5, 2);
            q.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            q.Property(x => x.Version).IsRowVersion();
            q.HasMany(x => x.Items).WithOne().HasForeignKey("QuoteId").IsRequired().OnDelete(DeleteBehavior.Cascade);
        });
        b.Entity<QuoteItem>(i =>
        {
            i.ToTable("QuoteItems");
            i.Property(x => x.ModelName).HasMaxLength(100);
            i.Property(x => x.UnitPrice).HasPrecision(14, 2);
            i.HasOne<TruckModel>().WithMany().HasForeignKey(x => x.TruckModelId).OnDelete(DeleteBehavior.Restrict);
        });
        b.Entity<TruckModel>(m =>
        {
            m.Property(x => x.Name).HasMaxLength(100);
            m.Property(x => x.Price).HasPrecision(14, 2);
            // Fictional catalogue.
            m.HasData(
                new TruckModel { Id = 1, Name = "Urban 4x2", Price = 420_000m },
                new TruckModel { Id = 2, Name = "Highway 6x2", Price = 780_000m },
                new TruckModel { Id = 3, Name = "Highway 6x4", Price = 890_000m },
                new TruckModel { Id = 4, Name = "Mining 8x4", Price = 1_250_000m });
        });
    }
}
