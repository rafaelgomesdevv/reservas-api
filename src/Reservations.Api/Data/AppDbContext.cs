using Microsoft.EntityFrameworkCore;
using Reservations.Api.Domain;

namespace Reservations.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Table> Tables => Set<Table>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Reservation> Reservations => Set<Reservation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Restaurant>(entity =>
        {
            entity.Property(r => r.Name).HasMaxLength(100);
            entity.Property(r => r.TimeZoneId).HasMaxLength(64);
        });

        modelBuilder.Entity<Table>(entity =>
        {
            entity.HasIndex(t => new { t.RestaurantId, t.Number }).IsUnique();
            entity.ToTable(t => t.HasCheckConstraint("CK_Tables_Capacity", "\"Capacity\" > 0"));
        });

        modelBuilder.Entity<Customer>(entity =>
        {
            entity.Property(c => c.Name).HasMaxLength(100);
            entity.Property(c => c.Email).HasMaxLength(254);
            entity.Property(c => c.Phone).HasMaxLength(20);
            entity.HasIndex(c => c.Email).IsUnique();
        });

        modelBuilder.Entity<Reservation>(entity =>
        {
            entity.Property(r => r.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(r => new { r.TableId, r.StartsAt });

            // Reservations are history: deleting a table or customer must not erase them.
            entity.HasOne(r => r.Table).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(r => r.Customer).WithMany().OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(t => t.HasCheckConstraint("CK_Reservations_Period", "\"EndsAt\" > \"StartsAt\""));
        });
    }
}
