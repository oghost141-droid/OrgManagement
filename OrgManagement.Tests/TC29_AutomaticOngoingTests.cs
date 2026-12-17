using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Services;
using Xunit;
using static OrgManagement.Tests.TcStatusHelpers;

namespace OrgManagement.Tests
{
    // TC-29: Automatic ongoing status - upcoming changes to ongoing when the activity starts
    public class Tc29_AutomaticOngoingTests
    {
        // ---- It changes ----

        [Fact]
        public async Task TC29_UpcomingActivity_WhoseStartHasPassed_BecomesOngoing()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2));

            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC29_ActivityThatJustStarted_BecomesOngoing()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddMinutes(-1), end: Now.AddHours(3));

            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC29_MultiDayActivity_InTheMiddleOfItsRun_IsOngoing()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddDays(-1), end: Now.AddDays(1));

            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC29_ActivityWithoutAnEndDate_BecomesOngoingAtItsStart()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: null);

            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        // ---- It does not change ----

        [Fact]
        public async Task TC29_UpcomingActivity_BeforeItsStart_StaysUpcoming()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddMinutes(5), end: Now.AddHours(3));

            await RunServiceAsync(db);

            Assert.Equal(Upcoming, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC29_AlreadyOngoingActivity_StaysOngoing()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        [Theory]
        [InlineData(1)]   // Pending approval
        [InlineData(3)]   // Rejected
        public async Task TC29_ActivityThatIsNotApproved_StaysUpcoming(int approvalStatusId)
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2),
                approvalStatusId: approvalStatusId);

            await RunServiceAsync(db);

            Assert.Equal(Upcoming, await StatusOf(db, activity.ActivityID));
        }

        [Theory]
        [InlineData(Cancelled)]
        [InlineData(Postponed)]
        public async Task TC29_CancelledOrPostponedActivity_IsNeverMadeOngoing(int eventStatusId)
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2),
                eventStatusId: eventStatusId);

            await RunServiceAsync(db);

            Assert.Equal(eventStatusId, await StatusOf(db, activity.ActivityID));
        }

        // ---- Several activities at once ----

        [Fact]
        public async Task TC29_OnlyTheActivitiesThatHaveStarted_Change()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var started = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2));
            var notYet = AddTimed(db, creator.UserID, start: Now.AddHours(1), end: Now.AddHours(4));
            var cancelled = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2),
                eventStatusId: Cancelled);

            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, started.ActivityID));
            Assert.Equal(Upcoming, await StatusOf(db, notYet.ActivityID));
            Assert.Equal(Cancelled, await StatusOf(db, cancelled.ActivityID));
        }

        [Fact]
        public async Task TC29_RunningTheServiceTwice_ChangesNothingMore()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2));

            await RunServiceAsync(db);
            await RunServiceAsync(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        // ---- What users see afterwards ----

        [Fact]
        public async Task TC29_AfterTheChange_ActivityIsListedUnderOngoing_NotUpcoming()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2));

            await RunServiceAsync(db);

            var ongoing = await ListedUnder(db, "Ongoing");
            Assert.Equal(activity.ActivityID, Assert.Single(ongoing).ActivityID);
            Assert.Empty(await ListedUnder(db, "Upcoming"));
        }

        [Fact]
        public async Task TC29_OnceOngoing_VolunteersCanNoLongerJoin()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var volunteer = TcHelpers.AddUserWithRole(db, "vol", "Volunteer");
            var activity = AddTimed(db, creator.UserID, start: Now.AddHours(-1), end: Now.AddHours(2));

            await RunServiceAsync(db);
            db.Context.ChangeTracker.Clear();

            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");
            var result = await controller.Join(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("This activity is not available for registration.", controller.TempData["ErrorMessage"]);
            Assert.Equal(0, await db.Context.ActivityParticipants.CountAsync());
        }

        // ---- The clock ----

        [Fact]
        public void TC29_PhilippineNow_IsEightHoursAheadOfUtc()
        {
            var difference = ActivityStatusService.PhilippineNow() - DateTime.UtcNow;

            Assert.InRange(difference.TotalHours, 7.99, 8.01);
        }
    }
}