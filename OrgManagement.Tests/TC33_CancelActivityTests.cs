using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-33: Cancel activity
    // Cancelling changes the status to Cancelled
    public class Tc33_CancelActivityTests
    {
        private const int Cancelled = 4;

        // An approved, upcoming activity and a controller logged in as its organizer
        private static (ActivitiesController Controller, User Owner, Activity Activity) Setup(
            TestDb db, int approvalStatusId = 2, int eventStatusId = 1)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var activity = db.AddActivity(owner.UserID, approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId);
            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (controller, owner, activity);
        }

        private static User JoinAsVolunteer(TestDb db, Activity activity, string name)
        {
            var volunteer = TcHelpers.AddUserWithRole(db, name, "Volunteer");
            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });
            db.Context.SaveChanges();
            return volunteer;
        }

        private static async Task<Activity> Reload(TestDb db, int id) =>
            await db.Context.Activities.AsNoTracking().SingleAsync(a => a.ActivityID == id);

        // ---- Success ----

        [Fact]
        public async Task TC33_Cancel_ChangesTheStatusToCancelled()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.Equal(Cancelled, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Fact]
        public async Task TC33_Cancel_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal(activity.ActivityID, (int)redirect.RouteValues!["activityid"]!);
            Assert.Equal("Activity updated. Registered volunteers have been notified.",
                controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC33_Cancel_ByAnAdmin_IsAllowed()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var controller = ControllerFactory.Create(db.Context, admin.UserID, "Admin");

            await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.Equal(Cancelled, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Fact]
        public async Task TC33_Cancel_NotifiesEveryRegisteredVolunteer()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var first = JoinAsVolunteer(db, activity, "vol1");
            var second = JoinAsVolunteer(db, activity, "vol2");
            TcHelpers.AddUserWithRole(db, "bystander", "Volunteer");   // never joined

            await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            var notifications = await db.Context.Notifications.AsNoTracking()
                .Where(n => n.ActivityID == activity.ActivityID)
                .ToListAsync();

            Assert.Equal(
                new[] { first.UserID, second.UserID }.OrderBy(id => id),
                notifications.Select(n => n.UserID).OrderBy(id => id));
            Assert.All(notifications, n =>
            {
                Assert.Equal("Cancelled", n.Type);
                Assert.Contains("has been cancelled", n.Message);
                Assert.False(n.IsRead);
            });
        }

        // ---- Not allowed ----

        [Fact]
        public async Task TC33_Cancel_ByAnotherOrganizer_IsForbidden_AndChangesNothing()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.IsType<ForbidResult>(result);
            Assert.Equal(1, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Fact]
        public async Task TC33_Cancel_ByAVolunteer_IsForbidden()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.IsType<ForbidResult>(result);
            Assert.Equal(1, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Fact]
        public async Task TC33_Cancel_PendingActivity_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, approvalStatusId: 1);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("Activity is not approved.", bad.Value);
            Assert.Equal(1, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Theory]
        [InlineData(3)]   // Completed
        [InlineData(4)]   // Already cancelled
        public async Task TC33_Cancel_FinishedOrAlreadyCancelledActivity_IsRejected(int eventStatusId)
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: eventStatusId);

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            var bad = Assert.IsType<BadRequestObjectResult>(result);
            Assert.Equal("This activity can no longer be updated.", bad.Value);
            Assert.Equal(eventStatusId, (await Reload(db, activity.ActivityID)).EventStatusID);
        }

        [Fact]
        public async Task TC33_Cancel_UnknownActivity_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            var result = await controller.UpdateActivityStatus(9999, "Cancelled", null);

            Assert.IsType<NotFoundResult>(result);
        }

        [Fact]
        public void TC33_UpdateActivityStatus_IsPostOnly_AndRestrictedToAdminsAndOrganizers()
        {
            var method = typeof(ActivitiesController).GetMethod(nameof(ActivitiesController.UpdateActivityStatus))!;

            Assert.NotNull(method.GetCustomAttribute<HttpPostAttribute>());
            Assert.NotNull(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
            Assert.Equal("Admin,OrganizationAdmin", method.GetCustomAttribute<AuthorizeAttribute>()!.Roles);
        }
    }
}