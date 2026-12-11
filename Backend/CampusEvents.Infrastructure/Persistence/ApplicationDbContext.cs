using CampusEvents.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : DbContext(options)
{
    public DbSet<Event> Events => Set<Event>();

    public DbSet<Registration> Registrations => Set<Registration>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Event>(entity =>
        {
            entity.ToTable("Events");
            entity.HasKey(eventEntity => eventEntity.Id);

            entity.Property(eventEntity => eventEntity.Title)
                .HasMaxLength(200)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.Description)
                .HasMaxLength(4000)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.Category)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.StartsAt)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.EndsAt)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.Location)
                .HasMaxLength(300)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.Capacity)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.OrganizerId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.IsCancelled)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.CoverImageKey)
                .HasMaxLength(512)
                .IsRequired(false);

            entity.Property(eventEntity => eventEntity.CreatedAt)
                .IsRequired();

            entity.Property(eventEntity => eventEntity.UpdatedAt)
                .IsRequired();

            entity.Property<byte[]>("RowVersion")
                .IsRowVersion()
                .IsRequired();
        });

        modelBuilder.Entity<Registration>(entity =>
        {
            entity.ToTable("Registrations");
            entity.HasKey(registration => registration.Id);

            entity.Property(registration => registration.EventId)
                .IsRequired();

            entity.Property(registration => registration.StudentId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(registration => registration.Status)
                .IsRequired();

            entity.Property(registration => registration.RegisteredAt)
                .IsRequired();

            entity.Property(registration => registration.WaitlistEnteredAt)
                .IsRequired(false);

            entity.HasIndex(registration => new
                {
                    registration.EventId,
                    registration.StudentId
                })
                .IsUnique()
                .HasDatabaseName("IX_Registrations_EventId_StudentId");
        });

        modelBuilder.Entity<Event>()
            .HasMany<Registration>()
            .WithOne()
            .HasForeignKey(registration => registration.EventId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
