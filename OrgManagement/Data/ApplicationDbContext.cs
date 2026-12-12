
using Microsoft.EntityFrameworkCore;
using OrgManagement.Models;

namespace OrgManagement.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }
        public DbSet<UserRole> UserRoles { get; set; }
        public DbSet<Activity> Activities { get; set; }
        public DbSet<ActivityParticipant> ActivityParticipants { get; set; }
        public DbSet<EventStatus> EventStatuses { get; set; }
        public DbSet<ApprovalStatus> ApprovalStatuses { get; set; }
        public DbSet<Notification> Notifications { get; set; }

        // Organizations
        public DbSet<Organization> Organizations { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Database table names
            modelBuilder.Entity<User>().ToTable("User");
            modelBuilder.Entity<Role>().ToTable("Roles");
            modelBuilder.Entity<UserRole>().ToTable("UserRoles");
            modelBuilder.Entity<Activity>().ToTable("Activities");
            modelBuilder.Entity<ActivityParticipant>()
                .ToTable("ActivityParticipants");
            modelBuilder.Entity<EventStatus>().ToTable("EventStatuses");
            modelBuilder.Entity<ApprovalStatus>().ToTable("ApprovalStatuses");
            modelBuilder.Entity<Organization>().ToTable("Organizations");

            // Activity creator relationship
            modelBuilder.Entity<Activity>()
                .HasOne(a => a.CreatedByUser)
                .WithMany()
                .HasForeignKey(a => a.CreatedByUserID)
                .OnDelete(DeleteBehavior.Restrict);

            // Activity reviewer relationship
            modelBuilder.Entity<Activity>()
                .HasOne(a => a.ReviewedByUser)
                .WithMany()
                .HasForeignKey(a => a.ReviewedByUserID)
                .OnDelete(DeleteBehavior.Restrict);

            // Organization and Activity relationship
            modelBuilder.Entity<Activity>()
                .HasOne(a => a.Organization)
                .WithMany(o => o.Activities)
                .HasForeignKey(a => a.OrganizationID)
                .OnDelete(DeleteBehavior.Restrict);

            // Organization and User relationship
            modelBuilder.Entity<User>()
                .HasOne(u => u.Organization)
                .WithMany()
                .HasForeignKey(u => u.OrganizationID)
                .OnDelete(DeleteBehavior.Restrict);

            // Prevent duplicate organizations
            modelBuilder.Entity<Organization>()
                .HasIndex(o => o.OrganizationName)
                .IsUnique();

            // Prevent duplicate accounts
            modelBuilder.Entity<User>()
                .HasIndex(u => u.Email)
                .IsUnique();

            modelBuilder.Entity<User>()
                .HasIndex(u => u.UserName)
                .IsUnique();

            modelBuilder.Entity<Role>()
                .HasIndex(r => r.RoleName)
                .IsUnique();

            // Prevent duplicate role assignments
            modelBuilder.Entity<UserRole>()
                .HasIndex(ur => new { ur.UserID, ur.RoleID })
                .IsUnique();

            // Prevent duplicate activity registrations
            modelBuilder.Entity<ActivityParticipant>()
                .HasIndex(ap => new { ap.ActivityID, ap.UserID })
                .IsUnique();

            // Default user roles
            modelBuilder.Entity<Role>().HasData(
                new Role { RoleID = 1, RoleName = "Admin" },
                new Role { RoleID = 2, RoleName = "OrganizationAdmin" },
                new Role { RoleID = 3, RoleName = "Volunteer" }
            );

            // Default event statuses
            modelBuilder.Entity<EventStatus>().HasData(
                new EventStatus { EventStatusID = 1, StatusType = "Upcoming" },
                new EventStatus { EventStatusID = 2, StatusType = "Ongoing" },
                new EventStatus { EventStatusID = 3, StatusType = "Completed" },
                new EventStatus { EventStatusID = 4, StatusType = "Cancelled" },
                new EventStatus { EventStatusID = 5, StatusType = "Postponed" }
            );

            // Default approval statuses
            modelBuilder.Entity<ApprovalStatus>().HasData(
                new ApprovalStatus { ApprovalStatusID = 1, ApprovalType = "Pending" },
                new ApprovalStatus { ApprovalStatusID = 2, ApprovalType = "Approved" },
                new ApprovalStatus { ApprovalStatusID = 3, ApprovalType = "Rejected" }
            );

            modelBuilder.Entity<Notification>().ToTable("Notifications");

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.User)
                .WithMany()
                .HasForeignKey(n => n.UserID)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Notification>()
                .HasOne(n => n.Activity)
                .WithMany()
                .HasForeignKey(n => n.ActivityID)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<Notification>()
                .HasIndex(n => new
                {
                    n.UserID,
                    n.IsRead,
                    n.CreatedAt
                });
        }
    }
}
