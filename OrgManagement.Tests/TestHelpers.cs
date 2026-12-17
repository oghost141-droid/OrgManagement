using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Data;
using OrgManagement.Models;
using OrgManagement.Services;
using System.Security.Claims;

namespace OrgManagement.Tests
{
    // A fresh, empty database for each test
    public sealed class TestDb : IDisposable
    {
        private readonly SqliteConnection _connection;
        private readonly DbContextOptions<ApplicationDbContext> _options;
        public ApplicationDbContext Context { get; }

        public TestDb()
        {
            _connection = new SqliteConnection("DataSource=:memory:");
            _connection.Open();   // the DB lives only while this connection is open

            _options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseSqlite(_connection)
                .Options;

            Context = new ApplicationDbContext(_options);
            Context.Database.EnsureCreated();
            SeedLookups();
        }

        // Skipped automatically if your DbContext already seeds these with HasData
        private void SeedLookups()
        {
            if (!Context.EventStatuses.Any())
                Context.EventStatuses.AddRange(
                    new EventStatus { EventStatusID = 1, StatusType = "Upcoming" },
                    new EventStatus { EventStatusID = 2, StatusType = "Ongoing" },
                    new EventStatus { EventStatusID = 3, StatusType = "Completed" },
                    new EventStatus { EventStatusID = 4, StatusType = "Cancelled" });

            if (!Context.ApprovalStatuses.Any())
                Context.ApprovalStatuses.AddRange(
                    new ApprovalStatus { ApprovalStatusID = 1, ApprovalType = "Pending" },
                    new ApprovalStatus { ApprovalStatusID = 2, ApprovalType = "Approved" },
                    new ApprovalStatus { ApprovalStatusID = 3, ApprovalType = "Rejected" });

            Context.SaveChanges();
        }

        // Another connection to the SAME database - a second "device" (used by TC22)
        public ApplicationDbContext NewContext() => new ApplicationDbContext(_options);

        public User AddUser(string name)
        {
            var user = new User
            {
                UserName = name,
                Email = $"{name}@test.com",
                PasswordHash = "not-a-real-hash"
            };
            Context.Users.Add(user);
            Context.SaveChanges();
            return user;
        }

        public Activity AddActivity(int creatorId, int approvalStatusId = 2,
            int eventStatusId = 1, int maxParticipants = 10, DateTime? date = null)
        {
            var activity = new Activity
            {
                CreatedByUserID = creatorId,
                ActivityName = "Beach Cleanup",
                CatchyPhrase = "Clean the shore",
                ActivityDate = date ?? DateTime.Now.AddDays(7),
                Description = "Bring gloves.",
                ContactLink = "organizer@test.com",
                PosterURL = string.Empty,
                EventStatusID = eventStatusId,
                ApprovalStatusID = approvalStatusId,
                MaxParticipants = maxParticipants
            };
            Context.Activities.Add(activity);
            Context.SaveChanges();
            return activity;
        }

        public void Dispose()
        {
            Context.Dispose();
            _connection.Dispose();
        }
    }

    public static class ControllerFactory
    {
        // userId = null means "not logged in"
        public static ActivitiesController Create(
            ApplicationDbContext context, int? userId = null, params string[] roles)
        {
            var claims = new List<Claim>();
            if (userId != null)
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
            claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

            var identity = new ClaimsIdentity(claims, userId != null ? "TestAuth" : null);
            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

            return new ActivitiesController(context, new NotificationService(context))
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, new NullTempDataProvider())
            };
        }

        private sealed class NullTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context)
                => new Dictionary<string, object>();
            public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
        }
    }
}