using Microsoft.AspNetCore.Mvc;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-18: Activity status - activities are displayed according to the selected status
    public class Tc18_ActivityStatusFilterTests
    {
        private const int Upcoming = 1, Ongoing = 2, Completed = 3, Cancelled = 4, Postponed = 5;

        private static void EnsurePostponedStatus(TestDb db)
        {
            if (!db.Context.EventStatuses.Any(e => e.EventStatusID == Postponed))
            {
                db.Context.EventStatuses.Add(new EventStatus { EventStatusID = Postponed, StatusType = "Postponed" });
                db.Context.SaveChanges();
            }
        }

        // The status name exactly as stored (this is what the filter compares with)
        private static string NameOf(TestDb db, int eventStatusId) =>
            db.Context.EventStatuses.Single(e => e.EventStatusID == eventStatusId).StatusType;

        // An approved activity with one given status
        private static Activity Add(TestDb db, int creatorId, int eventStatusId,
            int approvalStatusId = 2, int daysAway = 5)
        {
            var activity = db.AddActivity(creatorId, approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId, date: DateTime.Now.AddDays(daysAway));
            activity.ActivityName = $"{NameOf(db, eventStatusId)} activity";
            db.Context.SaveChanges();
            return activity;
        }

        // One approved activity for every status
        private static Dictionary<int, Activity> AddOneOfEach(TestDb db, int creatorId)
        {
            EnsurePostponedStatus(db);
            return new[] { Upcoming, Ongoing, Completed, Cancelled, Postponed }
                .ToDictionary(id => id, id => Add(db, creatorId, id));
        }

        private static async Task<List<Activity>> Show(ActivitiesController controller, string? status)
        {
            var view = Assert.IsType<ViewResult>(await controller.Index(status));
            return Assert.IsAssignableFrom<IEnumerable<Activity>>(view.Model).ToList();
        }

        // ---- Each status shows only its own activities ----

        [Theory]
        [InlineData(Upcoming)]
        [InlineData(Ongoing)]
        [InlineData(Completed)]
        [InlineData(Cancelled)]
        [InlineData(Postponed)]
        public async Task TC18_SelectingAStatus_ShowsOnlyActivitiesWithThatStatus(int eventStatusId)
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var all = AddOneOfEach(db, creator.UserID);

            var controller = ControllerFactory.Create(db.Context);   // anonymous visitor
            var shown = await Show(controller, NameOf(db, eventStatusId));

            Assert.Equal(all[eventStatusId].ActivityID, Assert.Single(shown).ActivityID);
        }

        [Fact]
        public async Task TC18_SelectingAStatus_ShowsEveryActivityWithIt_EarliestFirst()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var later = Add(db, creator.UserID, Upcoming, daysAway: 20);
            var sooner = Add(db, creator.UserID, Upcoming, daysAway: 3);
            var middle = Add(db, creator.UserID, Upcoming, daysAway: 10);
            Add(db, creator.UserID, Completed);   // must not appear

            var controller = ControllerFactory.Create(db.Context);
            var shown = await Show(controller, NameOf(db, Upcoming));

            Assert.Equal(new[] { sooner.ActivityID, middle.ActivityID, later.ActivityID },
                shown.Select(a => a.ActivityID));
            Assert.All(shown, a => Assert.Equal(Upcoming, a.EventStatusID));
        }

        [Fact]
        public async Task TC18_EachActivity_ComesWithItsStatus_ForTheStatusLabel()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            AddOneOfEach(db, creator.UserID);

            var controller = ControllerFactory.Create(db.Context);
            var shown = await Show(controller, null);

            Assert.All(shown, a => Assert.False(string.IsNullOrWhiteSpace(a.EventStatus?.StatusType)));
        }

        // ---- All / nothing selected ----

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        public async Task TC18_NoStatusSelected_ShowsEveryActivity(string? status)
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            AddOneOfEach(db, creator.UserID);

            var controller = ControllerFactory.Create(db.Context);
            var shown = await Show(controller, status);

            Assert.Equal(5, shown.Count);
        }

        [Fact]
        public async Task TC18_AStatusWithNoActivities_ShowsAnEmptyList()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            Add(db, creator.UserID, Upcoming);

            var controller = ControllerFactory.Create(db.Context);
            var shown = await Show(controller, NameOf(db, Completed));

            Assert.Empty(shown);
        }

        [Fact]
        public async Task TC18_AnUnknownStatus_ShowsNothing()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            AddOneOfEach(db, creator.UserID);

            var controller = ControllerFactory.Create(db.Context);
            var shown = await Show(controller, "NotARealStatus");

            Assert.Empty(shown);
        }

        [Fact]
        public async Task TC18_TheSelectedStatus_IsRememberedForTheFilterButtons()
        {
            using var db = new TestDb();
            var controller = ControllerFactory.Create(db.Context);

            await controller.Index("Ongoing");
            Assert.Equal("Ongoing", (string?)controller.ViewBag.CurrentStatus);

            await controller.Index(null);
            Assert.Null((string?)controller.ViewBag.CurrentStatus);
        }

        [Fact]
        public void TC18_StatusNames_MatchTheFilterButtons()
        {
            // The filter buttons on the page link to these exact words
            using var db = new TestDb();

            var names = db.Context.EventStatuses.Select(e => e.StatusType).ToList();

            Assert.Contains("Upcoming", names);
            Assert.Contains("Ongoing", names);
            Assert.Contains("Completed", names);
            Assert.Contains("Cancelled", names);
        }

        // ---- The filter respects who may see what ----

        [Fact]
        public async Task TC18_APendingActivity_IsHiddenFromThePublic_EvenUnderItsOwnStatus()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            Add(db, creator.UserID, Upcoming);                        // approved
            Add(db, creator.UserID, Upcoming, approvalStatusId: 1);   // pending

            var controller = ControllerFactory.Create(db.Context);
            var shown = await Show(controller, NameOf(db, Upcoming));

            Assert.Equal(2 - 1, shown.Count);
            Assert.All(shown, a => Assert.Equal(2, a.ApprovalStatusID));
        }

        [Fact]
        public async Task TC18_AnAdmin_SeesPendingActivitiesToo_UnderTheSelectedStatus()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            Add(db, creator.UserID, Upcoming);
            Add(db, creator.UserID, Upcoming, approvalStatusId: 1);
            Add(db, creator.UserID, Completed);

            var controller = ControllerFactory.Create(db.Context, admin.UserID, "Admin");
            var shown = await Show(controller, NameOf(db, Upcoming));

            Assert.Equal(2, shown.Count);
        }

        [Fact]
        public async Task TC18_AnOrganizer_SeesTheirOwnPendingActivities_ButNotOthers()
        {
            using var db = new TestDb();
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var approved = Add(db, other.UserID, Upcoming);
            var mine = Add(db, owner.UserID, Upcoming, approvalStatusId: 1);
            Add(db, other.UserID, Upcoming, approvalStatusId: 1);   // someone else's pending

            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            var shown = await Show(controller, NameOf(db, Upcoming));

            Assert.Equal(
                new[] { approved.ActivityID, mine.ActivityID }.OrderBy(id => id),
                shown.Select(a => a.ActivityID).OrderBy(id => id));
        }

        // ---- A status change moves the activity to the right list ----

        [Fact]
        public async Task TC18_ACancelledActivity_MovesFromUpcomingToCancelled()
        {
            using var db = new TestDb();
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var activity = Add(db, owner.UserID, Upcoming);
            var organizer = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");

            await organizer.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);
            db.Context.ChangeTracker.Clear();

            var visitor = ControllerFactory.Create(db.Context);
            Assert.Empty(await Show(visitor, NameOf(db, Upcoming)));
            Assert.Equal(activity.ActivityID,
                Assert.Single(await Show(visitor, NameOf(db, Cancelled))).ActivityID);
        }
    }
}