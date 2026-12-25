using Microsoft.EntityFrameworkCore;
using Reservations.Api.Domain;
using Reservations.Api.Emails;

namespace Reservations.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();
    public DbSet<Table> Tables => Set<Table>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Reservation> Reservations => Set<Reservation>();
    public DbSet<OutgoingEmail> OutgoingEmails => Set<OutgoingEmail>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Lets the constraint against overlapping reservations compare table ids. EF Core cannot
        // describe that constraint, so it is written in SQL in the PreventOverlaps migration.
        modelBuilder.HasPostgresExtension("btree_gist");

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

        modelBuilder.Entity<User>(entity =>
        {
            entity.Property(u => u.Email).HasMaxLength(254);
            entity.HasIndex(u => u.Email).IsUnique();
            entity.Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
            entity.HasOne(u => u.Customer).WithOne().HasForeignKey<User>(u => u.CustomerId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(u => u.Restaurant).WithMany().OnDelete(DeleteBehavior.Restrict);

            // Each role carries exactly the link that its permissions depend on.
            entity.ToTable(t => t.HasCheckConstraint("CK_Users_RoleLinks",
                """
                ("Role" = 'Customer' AND "CustomerId" IS NOT NULL AND "RestaurantId" IS NULL)
                OR ("Role" = 'Staff' AND "RestaurantId" IS NOT NULL AND "CustomerId" IS NULL)
                OR ("Role" = 'Admin' AND "CustomerId" IS NULL AND "RestaurantId" IS NULL)
                """));
        });

        modelBuilder.Entity<OutgoingEmail>(entity =>
        {
            entity.Property(e => e.To).HasMaxLength(254);
            entity.Property(e => e.Subject).HasMaxLength(200);
            entity.HasIndex(e => e.NextAttemptAt);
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
