using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Moq;
using OrgManagement.Controllers;
using OrgManagement.Data;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    public class AdminControllerTests
    {
        // Creates a temporary database for testing
        private async Task<(SqliteConnection, ApplicationDbContext)>
            CreateDatabase()
        {
            var connection =
                new SqliteConnection("DataSource=:memory:");

            await connection.OpenAsync();

            var options =
                new DbContextOptionsBuilder<ApplicationDbContext>()
                    .UseSqlite(connection)
                    .Options;

            var context = new ApplicationDbContext(options);

            await context.Database.EnsureCreatedAsync();

            // Verify seeded statuses
            var eventStatus = await context.EventStatuses
                .FirstOrDefaultAsync(e => e.EventStatusID == 1);

            var approvalStatus = await context.ApprovalStatuses
                .FirstOrDefaultAsync(a => a.ApprovalStatusID == 1);

            Assert.NotNull(eventStatus);
            Assert.NotNull(approvalStatus);

            // Role, EventStatus, and ApprovalStatus
            // are already seeded by ApplicationDbContext.

            var admin = new User
            {
                UserID = 1,
                UserName = "Admin",
                Email = "admin@test.com",
                PasswordHash = "test"
            };

            var organizationAdmin = new User
            {
                UserID = 2,
                UserName = "OrgAdmin",
                Email = "orgadmin@test.com",
                PasswordHash = "test"
            };

            // FIX 1: save the users FIRST, so the roles and the activity
            // can point to them (this was the FOREIGN KEY error)
            context.Users.AddRange(admin, organizationAdmin);
            await context.SaveChangesAsync();

            // Get the roles (created here if the DbContext does not seed them)
            var adminRole = await context.Roles
                .FirstOrDefaultAsync(r => r.RoleName == "Admin")
                ?? context.Roles.Add(new Role { RoleName = "Admin" }).Entity;

            var organizationAdminRole = await context.Roles
                .FirstOrDefaultAsync(r => r.RoleName == "OrganizationAdmin")
                ?? context.Roles.Add(new Role { RoleName = "OrganizationAdmin" }).Entity;

            await context.SaveChangesAsync();

            // Assign roles
            context.UserRoles.AddRange(
                new UserRole
                {
                    UserID = 1,
                    RoleID = adminRole.RoleID
                },
                new UserRole
                {
                    UserID = 2,
                    RoleID = organizationAdminRole.RoleID
                }
            );

            await context.SaveChangesAsync();

            // Create a pending activity
            var activity = new Activity
            {
                ActivityID = 1,
                CreatedByUserID = 2,
                ActivityName = "Community Cleanup",
                CatchyPhrase = "Help clean our community",
                ActivityDate = DateTime.Now.AddDays(7),
                Description = "A community cleanup activity.",
                ContactLink = "admin@test.com",
                PosterURL = "",
                EventStatusID = 1,
                ApprovalStatusID = 1,
                MaxParticipants = 50
            };

            context.Activities.Add(activity);
            await context.SaveChangesAsync();

            return (connection, context);
        }

        // Creates an AdminController with an Admin identity
        private AdminController CreateController(
            ApplicationDbContext context)
        {
            var controller = new AdminController(context);

            var identity = new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, "1"),
                    new Claim(ClaimTypes.Role, "Admin")
                },
                "TestAuthentication"
            );

            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            };

            controller.ControllerContext =
                new ControllerContext
                {
                    HttpContext = httpContext
                };

            controller.TempData =
                new TempDataDictionary(
                    httpContext,
                    Mock.Of<ITempDataProvider>()
                );

            return controller;
        }

        // TC10: Approve Activity
        [Fact]
        public async Task TC10_ApproveActivity_UpdatesApprovalStatus()
        {
            // Arrange
            var (connection, context) = await CreateDatabase();

            using (connection)
            using (context)
            {
                var controller = CreateController(context);

                // Act
                var result = await controller.Approve(1);

                // Assert
                // FIX 2: read the row fresh from the database. Approve uses
                // ExecuteUpdate, which bypasses the change tracker, so
                // FindAsync would return the old in-memory copy.
                var updatedActivity = await context.Activities
                    .AsNoTracking()
                    .SingleAsync(a => a.ActivityID == 1);

                Assert.Equal(2, updatedActivity.ApprovalStatusID);
                Assert.Equal(1, updatedActivity.ReviewedByUserID);

                Assert.IsType<RedirectToActionResult>(result);

                Assert.Equal(
                    "Activity successfully approved!",
                    controller.TempData["SuccessMessage"]
                );
            }
        }

        // TC11: Reject Activity
        [Fact]
        public async Task TC11_RejectActivity_UpdatesApprovalStatus()
        {
            // Arrange
            var (connection, context) = await CreateDatabase();

            using (connection)
            using (context)
            {
                var controller = CreateController(context);

                // Act
                var result = await controller.Reject(1);

                // Assert (read fresh, same reason as TC10)
                var updatedActivity = await context.Activities
                    .AsNoTracking()
                    .SingleAsync(a => a.ActivityID == 1);

                Assert.Equal(3, updatedActivity.ApprovalStatusID);
                Assert.Equal(1, updatedActivity.ReviewedByUserID);

                Assert.IsType<RedirectToActionResult>(result);

                Assert.Equal(
                    "Activity successfully rejected!",
                    controller.TempData["SuccessMessage"]
                );
            }
        }
    }
}