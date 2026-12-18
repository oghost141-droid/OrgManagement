
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
    public class Tc32_PostponeActivityTests
    {
        private const int Upcoming = 1, Postponed = 5;

        private static (
            ActivitiesController Controller,
            User Owner,
            Activity Activity) Setup(
                TestDb db,
                int approvalStatusId = 2,
                int eventStatusId = Upcoming,
                DateTime? date = null)
        {
            var owner = TcHelpers.AddUserWithRole(
                db, "owner", "OrganizationAdmin");

            var activity = db.AddActivity(
                owner.UserID,
                approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId,
                date: date);

            var controller = ControllerFactory.Create(
                db.Context,
                owner.UserID,
                "OrganizationAdmin");

            return (controller, owner, activity);
        }

        private static User JoinAsVolunteer(
            TestDb db, Activity activity, string name)
        {
            var volunteer = TcHelpers.AddUserWithRole(
                db, name, "Volunteer");

            db.Context.ActivityParticipants.Add(
                new ActivityParticipant
                {
                    ActivityID = activity.ActivityID,
                    UserID = volunteer.UserID
                });

            db.Context.SaveChanges();

            return volunteer;
        }

        private static async Task<Activity> Reload(
            TestDb db, int id) =>
            await db.Context.Activities
                .AsNoTracking()
                .SingleAsync(a => a.ActivityID == id);

        // Verify validation errors and redirect
        private static void AssertStatusError(
            IActionResult result,
            ActivitiesController controller,
            int activityId,
            string expectedMessage)
        {
            var redirect =
                Assert.IsType<RedirectToActionResult>(result);

            Assert.Equal("Details", redirect.ActionName);

            Assert.Equal(
                activityId,
                (int)redirect.RouteValues!["activityid"]!);

            Assert.Equal(
                expectedMessage,
                controller.TempData["StatusErrorMessage"]);

            Assert.Null(
                controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC32_Postpone_ChangesTheStatusToPostponed()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            Assert.Equal(
                Postponed,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }

        [Fact]
        public async Task TC32_Postpone_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            var redirect =
                Assert.IsType<RedirectToActionResult>(result);

            Assert.Equal("Details", redirect.ActionName);

            Assert.Equal(
                activity.ActivityID,
                (int)redirect.RouteValues!["activityid"]!);

            Assert.Equal(
                "Activity updated. Registered volunteers have been notified.",
                controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC32_Postpone_ByAnAdmin_IsAllowed()
        {
            using var db = new TestDb();

            var (_, _, activity) = Setup(db);

            var admin = TcHelpers.AddUserWithRole(
                db, "admin", "Admin");

            var controller = ControllerFactory.Create(
                db.Context,
                admin.UserID,
                "Admin");

            await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            Assert.Equal(
                Postponed,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }

        [Fact]
        public async Task TC32_Postpone_KeepsTheRegistrations_AndTheDates()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            JoinAsVolunteer(db, activity, "vol1");

            var originalDate = activity.ActivityDate;

            await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            Assert.Equal(
                1,
                db.Context.ActivityParticipants
                    .AsNoTracking()
                    .Count(p =>
                        p.ActivityID == activity.ActivityID));

            Assert.Equal(
                originalDate,
                (await Reload(db, activity.ActivityID))
                    .ActivityDate);
        }

        [Fact]
        public async Task TC32_Postpone_NotifiesEveryRegisteredVolunteer()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            var first = JoinAsVolunteer(
                db, activity, "vol1");

            var second = JoinAsVolunteer(
                db, activity, "vol2");

            TcHelpers.AddUserWithRole(
                db, "bystander", "Volunteer");

            await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            var notifications = await db.Context.Notifications
                .AsNoTracking()
                .Where(n =>
                    n.ActivityID == activity.ActivityID)
                .ToListAsync();

            Assert.Equal(
                new[] { first.UserID, second.UserID }
                    .OrderBy(id => id),
                notifications.Select(n => n.UserID)
                    .OrderBy(id => id));

            Assert.All(notifications, n =>
            {
                Assert.Equal("Postponed", n.Type);

                Assert.Equal(
                    "Beach Cleanup has been postponed.",
                    n.Message);

                Assert.False(n.IsRead);
            });
        }

        [Fact]
        public async Task TC32_APostponedActivity_IsListedUnderThePostponedFilter()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            var visitor =
                ControllerFactory.Create(db.Context);

            var result = await visitor.Index("Postponed");

            var listed =
                Assert.IsAssignableFrom<IEnumerable<Activity>>(
                    Assert.IsType<ViewResult>(result).Model)
                    .ToList();

            Assert.Contains(
                listed,
                a => a.ActivityID == activity.ActivityID);
        }

        [Fact]
        public async Task TC32_VolunteersCannotJoin_APostponedActivity()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            var volunteer = TcHelpers.AddUserWithRole(
                db, "volunteer", "Volunteer");

            var volunteerController =
                ControllerFactory.Create(
                    db.Context,
                    volunteer.UserID,
                    "Volunteer");

            await volunteerController.Join(
                activity.ActivityID);

            Assert.Equal(
                "This activity is not available for registration.",
                volunteerController.TempData["ErrorMessage"]);
        }

        // ---- Unauthorized actions ----

        [Fact]
        public async Task TC32_Postpone_ByAnotherOrganizer_IsForbidden_AndChangesNothing()
        {
            using var db = new TestDb();

            var (_, _, activity) = Setup(db);

            var other = TcHelpers.AddUserWithRole(
                db, "other", "OrganizationAdmin");

            var controller = ControllerFactory.Create(
                db.Context,
                other.UserID,
                "OrganizationAdmin");

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            Assert.IsType<ForbidResult>(result);

            Assert.Equal(
                Upcoming,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }

        [Fact]
        public async Task TC32_Postpone_ByAVolunteer_IsForbidden()
        {
            using var db = new TestDb();

            var (_, _, activity) = Setup(db);

            var volunteer = TcHelpers.AddUserWithRole(
                db, "volunteer", "Volunteer");

            var controller = ControllerFactory.Create(
                db.Context,
                volunteer.UserID,
                "Volunteer");

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            Assert.IsType<ForbidResult>(result);

            Assert.Equal(
                Upcoming,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }

        // ---- Updated validation tests ----

        [Fact]
        public async Task TC32_Postpone_PendingActivity_IsRejected()
        {
            using var db = new TestDb();

            var (controller, _, activity) =
                Setup(db, approvalStatusId: 1);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            AssertStatusError(
                result,
                controller,
                activity.ActivityID,
                "This activity is not yet approved.");

            var saved = await Reload(
                db, activity.ActivityID);

            Assert.Equal(Upcoming, saved.EventStatusID);
            Assert.Equal(1, saved.ApprovalStatusID);
        }

        [Fact]
        public async Task TC32_Postpone_AnOngoingActivity_IsRejected()
        {
            using var db = new TestDb();

            var (controller, _, activity) =
                Setup(db, eventStatusId: 2);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            AssertStatusError(
                result,
                controller,
                activity.ActivityID,
                "Only upcoming activities can be postponed.");

            Assert.Equal(
                2,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }

        [Fact]
        public async Task TC32_Postpone_AnActivityThatAlreadyStarted_IsRejected()
        {
            using var db = new TestDb();

            var originalDate =
                ActivityStatusService.PhilippineNow()
                    .AddDays(-1);

            var (controller, _, activity) =
                Setup(db, date: originalDate);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            AssertStatusError(
                result,
                controller,
                activity.ActivityID,
                "Only upcoming activities can be postponed.");

            var saved = await Reload(
                db, activity.ActivityID);

            Assert.Equal(Upcoming, saved.EventStatusID);
            Assert.Equal(originalDate, saved.ActivityDate);
        }

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        public async Task TC32_Postpone_AFinishedOrCancelledActivity_IsRejected(
            int eventStatusId)
        {
            using var db = new TestDb();

            var (controller, _, activity) =
                Setup(db, eventStatusId: eventStatusId);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Postponed",
                null);

            AssertStatusError(
                result,
                controller,
                activity.ActivityID,
                "This activity can no longer be updated.");

            Assert.Equal(
                eventStatusId,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }

        [Fact]
        public async Task TC32_Postpone_UnknownActivity_IsNotFound()
        {
            using var db = new TestDb();

            var (controller, _, _) = Setup(db);

            Assert.IsType<NotFoundResult>(
                await controller.UpdateActivityStatus(
                    9999,
                    "Postponed",
                    null));
        }

        [Fact]
        public async Task TC32_AnUnknownUpdateType_IsRejected()
        {
            using var db = new TestDb();

            var (controller, _, activity) = Setup(db);

            var result = await controller.UpdateActivityStatus(
                activity.ActivityID,
                "Exploded",
                null);

            AssertStatusError(
                result,
                controller,
                activity.ActivityID,
                "Invalid activity status update.");

            Assert.Equal(
                Upcoming,
                (await Reload(db, activity.ActivityID))
                    .EventStatusID);
        }
    }
}
