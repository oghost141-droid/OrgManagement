
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Models;
using Xunit;
using static OrgManagement.Tests.TcStatusHelpers;

namespace OrgManagement.Tests
{
    // TC-30: Automatic completed status
    public class Tc30_AutomaticCompletedTests
    {
        // ---- It changes ----

        [Fact]
        public async Task TC30_OngoingActivity_WhoseEndHasPassed_BecomesCompleted()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_ActivityThatJustEnded_BecomesCompleted()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddMinutes(-1),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_UpcomingActivity_WhoseWholeScheduleHasPassed_GoesStraightToCompleted()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Upcoming);

            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }

        // ---- It does not change ----

        [Fact]
        public async Task TC30_OngoingActivity_BeforeItsEnd_StaysOngoing()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-1),
                end: Now.AddMinutes(5),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);

            Assert.Equal(
                Ongoing,
                await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_AlreadyCompletedActivity_StaysCompleted()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Completed);

            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }

        [Theory]
        [InlineData(Cancelled)]
        [InlineData(Postponed)]
        public async Task TC30_CancelledOrPostponedActivity_IsNeverMadeCompleted(
            int eventStatusId)
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: eventStatusId);

            await RunServiceAsync(db);

            Assert.Equal(
                eventStatusId,
                await StatusOf(db, activity.ActivityID));
        }

        [Theory]
        [InlineData(1)] // Pending approval
        [InlineData(3)] // Rejected
        public async Task TC30_ActivityThatIsNotApproved_IsNotCompleted(
            int approvalStatusId)
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Upcoming,
                approvalStatusId: approvalStatusId);

            await RunServiceAsync(db);

            Assert.Equal(
                Upcoming,
                await StatusOf(db, activity.ActivityID));
        }

        // ---- Several activities at once ----

        [Fact]
        public async Task TC30_OnlyTheActivitiesThatHaveEnded_Change()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var finished = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Ongoing);

            var stillRunning = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-1),
                end: Now.AddHours(2),
                eventStatusId: Ongoing);

            var cancelled = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Cancelled);

            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, finished.ActivityID));

            Assert.Equal(
                Ongoing,
                await StatusOf(db, stillRunning.ActivityID));

            Assert.Equal(
                Cancelled,
                await StatusOf(db, cancelled.ActivityID));
        }

        [Fact]
        public async Task TC30_RunningTheServiceTwice_ChangesNothingMore()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);
            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }

        // ---- The whole life of an activity ----

        [Fact]
        public async Task TC30_FullLifecycle_UpcomingThenOngoingThenCompleted()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(1),
                end: Now.AddHours(3));

            // Before the start
            await RunServiceAsync(db);

            Assert.Equal(
                Upcoming,
                await StatusOf(db, activity.ActivityID));

            // The start time arrives
            var started = Now.AddHours(-1);

            await db.Context.Activities
                .Where(a => a.ActivityID == activity.ActivityID)
                .ExecuteUpdateAsync(s =>
                    s.SetProperty(a => a.ActivityDate, started));

            await RunServiceAsync(db);

            Assert.Equal(
                Ongoing,
                await StatusOf(db, activity.ActivityID));

            // The end time arrives
            var ended = Now.AddMinutes(-1);

            await db.Context.Activities
                .Where(a => a.ActivityID == activity.ActivityID)
                .ExecuteUpdateAsync(s =>
                    s.SetProperty(
                        a => a.ActivityEndDate,
                        (DateTime?)ended));

            await RunServiceAsync(db);

            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }

        // ---- What users see afterwards ----

        [Fact]
        public async Task TC30_AfterTheChange_ActivityIsListedUnderCompleted_NotOngoingOrUpcoming()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);

            var completed = await ListedUnder(db, "Completed");

            Assert.Equal(
                activity.ActivityID,
                Assert.Single(completed).ActivityID);

            Assert.Empty(await ListedUnder(db, "Ongoing"));
            Assert.Empty(await ListedUnder(db, "Upcoming"));
        }

        [Fact]
        public async Task TC30_Completing_KeepsTheRegisteredVolunteers()
        {
            using var db = new TestDb();

            var creator = db.AddUser("creator");

            var volunteer = TcHelpers.AddUserWithRole(
                db, "vol", "Volunteer");

            var activity = AddTimed(
                db, creator.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Ongoing);

            db.Context.ActivityParticipants.Add(
                new ActivityParticipant
                {
                    ActivityID = activity.ActivityID,
                    UserID = volunteer.UserID
                });

            db.Context.SaveChanges();

            await RunServiceAsync(db);

            Assert.Equal(
                1,
                await db.Context.ActivityParticipants.CountAsync());
        }

        // ---- Completed activities cannot be cancelled ----

        [Fact]
        public async Task TC30_ACompletedActivity_CanNoLongerBeCancelled()
        {
            using var db = new TestDb();

            var owner = TcHelpers.AddUserWithRole(
                db, "owner", "OrganizationAdmin");

            var activity = AddTimed(
                db, owner.UserID,
                start: Now.AddHours(-3),
                end: Now.AddHours(-1),
                eventStatusId: Ongoing);

            await RunServiceAsync(db);

            db.Context.ChangeTracker.Clear();

            var controller = ControllerFactory.Create(
                db.Context,
                owner.UserID,
                "OrganizationAdmin");

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Cancelled",
                null);

            // Verify redirect to Activity Details
            var redirect =
                Assert.IsType<RedirectToActionResult>(result);

            Assert.Equal("Details", redirect.ActionName);

            Assert.Equal(
                activity.ActivityID,
                redirect.RouteValues!["activityid"]);

            // Verify the error message
            Assert.Equal(
                "This activity can no longer be updated.",
                controller.TempData["StatusErrorMessage"]);

            Assert.Null(controller.TempData["SuccessMessage"]);

            // Verify that the activity remains Completed
            Assert.Equal(
                Completed,
                await StatusOf(db, activity.ActivityID));
        }
    }
}
