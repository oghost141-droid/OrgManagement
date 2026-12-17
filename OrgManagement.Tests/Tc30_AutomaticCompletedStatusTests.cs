using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc30_AutomaticCompletedStatusTests
    {
        private const int Upcoming = 1, Ongoing = 2, Completed = 3, Cancelled = 4, Postponed = 5;

        private static Activity AddActivity(
            TestDb db, User creator, DateTime start, DateTime? end,
            int eventStatusId = Ongoing, int approvalStatusId = 2)
        {
            var activity = db.AddActivity(creator.UserID, approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId, date: start);
            activity.ActivityEndDate = end;
            db.Context.SaveChanges();
            return activity;
        }

        private static async Task<int> StatusOf(TestDb db, int id) =>
            (await db.Context.Activities.AsNoTracking().SingleAsync(a => a.ActivityID == id)).EventStatusID;

        private static Task RunStatusUpdate(TestDb db) =>
            new ActivityStatusService(db.Context).UpdateStatusesAsync();

        private static User Organizer(TestDb db) =>
            TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");


        [Fact]
        public async Task TC30_OngoingActivity_WhoseEndTimeHasPassed_BecomesCompleted()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-3), now.AddMinutes(-1));

            await RunStatusUpdate(db);

            Assert.Equal(Completed, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_UpcomingActivity_WhoseEndTimeHasPassed_GoesStraightToCompleted()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-5), now.AddHours(-1),
                eventStatusId: Upcoming);

            await RunStatusUpdate(db);

            Assert.Equal(Completed, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_AnActivityMovesFromUpcomingToOngoingToCompleted_AsTimePasses()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-1), now.AddHours(2),
                eventStatusId: Upcoming);

            await RunStatusUpdate(db);
            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));

           
            var tracked = await db.Context.Activities.SingleAsync(a => a.ActivityID == activity.ActivityID);
            tracked.ActivityEndDate = now.AddMinutes(-1);
            db.Context.SaveChanges();

            await RunStatusUpdate(db);
            Assert.Equal(Completed, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_OnlyTheActivitiesThatHaveEnded_Change()
        {
            using var db = new TestDb();
            var organizer = Organizer(db);
            var now = ActivityStatusService.PhilippineNow();
            var ended = AddActivity(db, organizer, now.AddHours(-4), now.AddHours(-1));
            var running = AddActivity(db, organizer, now.AddHours(-1), now.AddHours(2));

            await RunStatusUpdate(db);

            Assert.Equal(Completed, await StatusOf(db, ended.ActivityID));
            Assert.Equal(Ongoing, await StatusOf(db, running.ActivityID));
        }

       

        [Fact]
        public async Task TC30_OngoingActivity_BeforeItsEndTime_StaysOngoing()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-1), now.AddHours(1));

            await RunStatusUpdate(db);

            Assert.Equal(Ongoing, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_ActivityWithNoEndDate_IsNeverCompletedAutomatically()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddDays(-2), null);

            await RunStatusUpdate(db);

            Assert.NotEqual(Completed, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_ActivityWaitingForApproval_IsNotCompleted()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-4), now.AddHours(-1),
                eventStatusId: Upcoming, approvalStatusId: 1);

            await RunStatusUpdate(db);

            Assert.Equal(Upcoming, await StatusOf(db, activity.ActivityID));
        }

        [Theory]
        [InlineData(Cancelled)]
        [InlineData(Postponed)]
        public async Task TC30_CancelledOrPostponedActivity_IsNotCompleted(int eventStatusId)
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-4), now.AddHours(-1),
                eventStatusId: eventStatusId);

            await RunStatusUpdate(db);

            Assert.Equal(eventStatusId, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_ActivityWithAnInvalidSchedule_IsNotCompleted()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
           
            var activity = AddActivity(db, Organizer(db), now.AddHours(-1), now.AddHours(-3),
                eventStatusId: Upcoming);

            await RunStatusUpdate(db);

            Assert.NotEqual(Completed, await StatusOf(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC30_ACompletedActivity_StaysCompleted()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-4), now.AddHours(-1),
                eventStatusId: Completed);

            await RunStatusUpdate(db);
            await RunStatusUpdate(db);

            Assert.Equal(Completed, await StatusOf(db, activity.ActivityID));
        }

        

        [Fact]
        public async Task TC30_ACompletedActivity_IsListedUnderTheCompletedFilter()
        {
            using var db = new TestDb();
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, Organizer(db), now.AddHours(-3), now.AddMinutes(-1));
            await RunStatusUpdate(db);
            var controller = ControllerFactory.Create(db.Context);

            var result = await controller.Index("Completed");

            var listed = Assert.IsAssignableFrom<IEnumerable<Activity>>(
                Assert.IsType<ViewResult>(result).Model).ToList();
            Assert.Contains(listed, a => a.ActivityID == activity.ActivityID);
        }

        [Fact]
        public async Task TC30_ACompletedActivity_CanNoLongerBeUpdatedByTheOrganizer()
        {
            using var db = new TestDb();
            var owner = Organizer(db);
            var now = ActivityStatusService.PhilippineNow();
            var activity = AddActivity(db, owner, now.AddHours(-3), now.AddMinutes(-1));
            await RunStatusUpdate(db);
            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("This activity can no longer be updated.", bad.Value);
            Assert.Equal(Completed, await StatusOf(db, activity.ActivityID));
        }
    }
}