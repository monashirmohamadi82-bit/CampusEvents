using CampusEvents.Domain.Entities;
using CampusEvents.Domain.Enums;
using CampusEvents.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace CampusEvents.Infrastructure.Persistence;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityUserContext<ApplicationUser>(options)
{
    public DbSet<Event> Events => Set<Event>();

    public DbSet<Registration> Registrations => Set<Registration>();

    public DbSet<PasswordResetChallenge> PasswordResetChallenges =>
        Set<PasswordResetChallenge>();

    public DbSet<EmailNotification> EmailNotifications =>
        Set<EmailNotification>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<PasswordResetChallenge>(entity =>
        {
            entity.ToTable("PasswordResetChallenges", table =>
                table.HasCheckConstraint(
                    "CK_PasswordResetChallenges_FailedAttempts",
                    "[FailedAttempts] BETWEEN 0 AND 5"));
            entity.HasKey(challenge => challenge.UserId);

            entity.Property(challenge => challenge.UserId)
                .HasMaxLength(450)
                .IsRequired();

            entity.Property(challenge => challenge.CodeHash)
                .HasMaxLength(512);

            entity.Property(challenge => challenge.CodeExpiresAtUtc)
                .IsRequired();

            entity.Property(challenge => challenge.FailedAttempts)
                .IsRequired();

            entity.Property(challenge => challenge.LastCodeSentAtUtc)
                .IsRequired();

            entity.Property(challenge => challenge.ResendWindowStartedAtUtc)
                .IsRequired();

            entity.Property(challenge => challenge.ResendCount)
                .IsRequired();

            entity.Property(challenge => challenge.ResetGrantHash)
                .HasMaxLength(512);

            entity.Property(challenge => challenge.ResetGrantExpiresAtUtc);
            entity.Property(challenge => challenge.CodeVerifiedAtUtc);
            entity.Property(challenge => challenge.RowVersion)
                .IsRowVersion()
                .IsRequired();

            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(challenge => challenge.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.FirstName)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(user => user.LastName)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(user => user.Email)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(user => user.NormalizedEmail)
                .HasMaxLength(256)
                .IsRequired();

            entity.Property(user => user.Role)
                .HasConversion<string>()
                .HasMaxLength(24)
                .IsRequired();

            entity.Property(user => user.StudentNumber)
                .HasMaxLength(64);

            entity.Property(user => user.FieldOfStudy)
                .HasMaxLength(150);

            entity.Property(user => user.StudyLevel)
                .HasConversion<string>()
                .HasMaxLength(24);

            entity.Property(user => user.Specialization)
                .HasMaxLength(150);

            entity.Property(user => user.AccountStatus)
                .HasConversion<string>()
                .HasMaxLength(24)
                .HasDefaultValue(AccountStatus.Active)
                .HasSentinel((AccountStatus)0)
                .IsRequired();

            entity.Property(user => user.DeactivationReason)
                .HasConversion<string>()
                .HasMaxLength(24);

            entity.Property(user => user.AccountReactivationRequestedAtUtc);

            entity.Property(user => user.WelcomeEmailAttemptedAtUtc);

            entity.ToTable("AspNetUsers", table =>
            {
                table.HasCheckConstraint(
                    "CK_AspNetUsers_Role",
                    "[Role] IN ('Student', 'Organizer', 'Admin')");
                table.HasCheckConstraint(
                    "CK_AspNetUsers_AccountState",
                    "([AccountStatus] = 'Active' AND [DeactivationReason] IS NULL) OR " +
                    "([AccountStatus] = 'Inactive' AND [DeactivationReason] IN ('Self', 'Admin'))");
            });

            entity.HasIndex(user => user.NormalizedEmail)
                .IsUnique()
                .HasDatabaseName("EmailIndex");

            entity.HasIndex(user => user.StudentNumber)
                .IsUnique()
                .HasFilter("[StudentNumber] IS NOT NULL")
                .HasDatabaseName("IX_AspNetUsers_StudentNumber");
        });

        modelBuilder.Entity<Event>(entity =>
        {
            entity.ToTable("Events", table =>
            {
                table.HasCheckConstraint(
                    "CK_Events_Capacity_Positive",
                    "[Capacity] > 0");
                table.HasCheckConstraint(
                    "CK_Events_TimeRange_Valid",
                    "[StartsAt] < [EndsAt]");
                table.HasCheckConstraint(
                    "CK_Events_Category_Valid",
                    "[Category] IN (0, 1, 2, 3, 4)");
            });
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

            entity.Property(eventEntity => eventEntity.CreatedByUserId)
                .HasMaxLength(450)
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
            entity.ToTable("Registrations", table =>
                table.HasCheckConstraint(
                    "CK_Registrations_Status_Valid",
                    "[Status] IN (0, 1, 2)"));
            entity.HasKey(registration => registration.Id);

            entity.Property(registration => registration.EventId)
                .IsRequired();

            entity.Property(registration => registration.UserId)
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
                registration.UserId
            })
                .IsUnique()
                .HasDatabaseName("IX_Registrations_EventId_UserId");
        });

        modelBuilder.Entity<EmailNotification>(entity =>
 {
     entity.ToTable("EmailNotifications", table =>
     {
         table.HasCheckConstraint(
             "CK_EmailNotifications_Type_Valid",
             "[Type] IN (1, 2, 3, 4)");

         table.HasCheckConstraint(
             "CK_EmailNotifications_Status_Valid",
             "[Status] IN (0, 1, 2, 3)");

         table.HasCheckConstraint(
             "CK_EmailNotifications_AttemptCount_NonNegative",
             "[AttemptCount] >= 0");
     });

     entity.HasKey(notification => notification.Id);

     entity.Property(notification => notification.Type)
         .IsRequired();

     entity.Property(notification => notification.RecipientEmail)
         .HasMaxLength(256)
         .IsRequired();

     entity.Property(notification => notification.Payload)
         .IsRequired();

     entity.Property(notification => notification.Status)
         .IsRequired();

     entity.Property(notification => notification.AttemptCount)
         .IsRequired();

     entity.Property(notification => notification.NextAttemptAtUtc)
         .IsRequired();

     entity.Property(notification => notification.CreatedAtUtc)
         .IsRequired();

     entity.Property(notification => notification.LastError)
         .HasMaxLength(2000);

     entity.Property(notification => notification.DeduplicationKey)
         .HasMaxLength(450)
         .IsRequired();

     entity.HasIndex(notification => notification.DeduplicationKey)
         .IsUnique()
         .HasDatabaseName("IX_EmailNotifications_DeduplicationKey");

     entity.HasIndex(notification => new
     {
         notification.Status,
         notification.NextAttemptAtUtc
     })
         .HasDatabaseName("IX_EmailNotifications_Status_NextAttemptAtUtc");
 });
        modelBuilder.Entity<Event>()
            .HasMany<Registration>()
            .WithOne()
            .HasForeignKey(registration => registration.EventId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Event>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(eventEntity => eventEntity.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Event>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(eventEntity => eventEntity.OrganizerId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Registration>()
            .HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(registration => registration.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
