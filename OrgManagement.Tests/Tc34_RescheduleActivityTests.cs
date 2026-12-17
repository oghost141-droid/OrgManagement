using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc34_RescheduleActivityTests
    {
        private const int Upcoming = 1, Ongoing = 2, Postponed = 5;
        private static readonly TimeSpan Duration = TimeSpan.FromHours(3.5);

        
        private static (ActivitiesController Controller, User Owner, Activity Activity) Setup(
            TestDb db, int eventStatusId = Upcoming, DateTime? start = null, DateTime? end = null,
            bool setEnd = true)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var begin = start ?? ActivityStatusService.PhilippineNow().AddDays(7);
            var activity = db.AddActivity(owner.UserID, eventStatusId: eventStatusId, date: begin);
            if (setEnd) activity.ActivityEndDate = end ?? begin + Duration;
            db.Context.SaveChanges();
            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (controller, owner, activity);
        }

        private static DateTime NewDate() => ActivityStatusService.PhilippineNow().AddDays(30);

        private static async Task<Activity> Reload(TestDb db, int id) =>
            await db.Context.Activities.AsNoTracking().SingleAsync(a => a.ActivityID == id);

        private static User JoinAsVolunteer(TestDb db, Activity activity, string name)
        {
            var volunteer = TcHelpers.AddUserWithRole(db, name, "Volunteer");
            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });
            db.Context.SaveChanges();
            return volunteer;
        }

        

        [Fact]
        public async Task TC34_Reschedule_MovesTheStartToTheNewDate()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var newDate = NewDate();

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", newDate);

            Assert.Equal(newDate, (await Reload(db, activity.ActivityID)).ActivityDate);
        }

        [Fact]
        public async Task TC34_Reschedule_KeepsTheOriginalDuration()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var newDate = NewDate();

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", newDate);

            var saved = await Reload(db, activity.ActivityID);
            Assert.Equal(newDate + Duration, saved.ActivityEndDate);
            Assert.Equal(Duration, saved.ActivityEndDate!.Value - saved.ActivityDate);
        }

        [Fact]
        public async Task TC34_Reschedule_AnActivityWithNoEndDate_LeavesTheEndDateEmpty()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, setEnd: false);

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            Assert.Null((await Reload(db, activity.ActivityID)).ActivityEndDate);
        }

        [Fact]
        public async Task TC34_Reschedule_AnUpcomingActivity_StaysUpcoming()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            Assert.Equal(Upcoming, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Fact]
        public async Task TC34_Reschedule_APostponedActivity_BecomesUpcomingAgain()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: Postponed);
            var newDate = NewDate();

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", newDate);

            var saved = await Reload(db, activity.ActivityID);
            Assert.Equal(Upcoming, saved.EventStatusID);
            Assert.Equal(newDate, saved.ActivityDate);
            Assert.Equal(newDate + Duration, saved.ActivityEndDate);
        }

        [Fact]
        public async Task TC34_Reschedule_ByAnAdmin_IsAllowed()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var controller = ControllerFactory.Create(db.Context, admin.UserID, "Admin");
            var newDate = NewDate();

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", newDate);

            Assert.Equal(newDate, (await Reload(db, activity.ActivityID)).ActivityDate);
        }

        [Fact]
        public async Task TC34_Reschedule_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("Activity updated. Registered volunteers have been notified.",
                controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC34_Reschedule_NotifiesEveryRegisteredVolunteer_WithTheNewDate()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var first = JoinAsVolunteer(db, activity, "vol1");
            var second = JoinAsVolunteer(db, activity, "vol2");
            var newDate = NewDate();

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", newDate);

            var notifications = await db.Context.Notifications.AsNoTracking()
                .Where(n => n.ActivityID == activity.ActivityID).ToListAsync();
            Assert.Equal(
                new[] { first.UserID, second.UserID }.OrderBy(id => id),
                notifications.Select(n => n.UserID).OrderBy(id => id));
            Assert.All(notifications, n =>
            {
                Assert.Equal("Rescheduled", n.Type);
                Assert.Equal(
                    $"Beach Cleanup has been rescheduled to {newDate:MMM d, yyyy h:mm tt}.", n.Message);
            });
        }

        [Fact]
        public async Task TC34_Reschedule_KeepsTheRegistrations()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            JoinAsVolunteer(db, activity, "vol1");

            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            Assert.Equal(1, db.Context.ActivityParticipants.AsNoTracking()
                .Count(p => p.ActivityID == activity.ActivityID));
        }

        [Fact]
        public async Task TC34_ARescheduledPostponedActivity_CanBeJoinedAgain()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: Postponed);
            await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var volunteerController = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");

            await volunteerController.Join(activity.ActivityID);

            Assert.Equal("Successfully joined the activity!", volunteerController.TempData["SuccessMessage"]);
        }

        

        private static async Task AssertScheduleUnchanged(TestDb db, Activity original, DateTime start, DateTime? end)
        {
            var saved = await Reload(db, original.ActivityID);
            Assert.Equal(start, saved.ActivityDate);
            Assert.Equal(end, saved.ActivityEndDate);
        }

        [Fact]
        public async Task TC34_Reschedule_ToADateInThePast_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var (start, end) = (activity.ActivityDate, activity.ActivityEndDate);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID, "Rescheduled", ActivityStatusService.PhilippineNow().AddDays(-1));

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Please select a future date.", bad.Value);
            await AssertScheduleUnchanged(db, activity, start, end);
        }

        [Fact]
        public async Task TC34_Reschedule_WithoutANewDate_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", null);

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Please select a future date.", bad.Value);
        }

        [Fact]
        public async Task TC34_Reschedule_ToTheSameDate_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var (start, end) = (activity.ActivityDate, activity.ActivityEndDate);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", start);

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Please select a different date.", bad.Value);
            await AssertScheduleUnchanged(db, activity, start, end);
        }

        [Fact]
        public async Task TC34_Reschedule_AnActivityThatAlreadyStarted_IsRejected()
        {
            using var db = new TestDb();
            var started = ActivityStatusService.PhilippineNow().AddHours(-2);   
            var (controller, _, activity) = Setup(db, start: started);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("This activity has already started.", bad.Value);
        }

        [Fact]
        public async Task TC34_Reschedule_AnOngoingActivity_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: Ongoing);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("This activity cannot be rescheduled.", bad.Value);
        }

        [Theory]
        [InlineData(3)]   
        [InlineData(4)]  
        public async Task TC34_Reschedule_AFinishedOrCancelledActivity_IsRejected(int eventStatusId)
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: eventStatusId);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("This activity can no longer be updated.", bad.Value);
        }

        [Fact]
        public async Task TC34_Reschedule_ByAnotherOrganizer_IsForbidden_AndChangesNothing()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var (start, end) = (activity.ActivityDate, activity.ActivityEndDate);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Rescheduled", NewDate());

            Assert.IsType<ForbidResult>(result);
            await AssertScheduleUnchanged(db, activity, start, end);
        }
    }
}