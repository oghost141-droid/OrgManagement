using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc14_JoinActivityTests
    {
       
        private static (ActivitiesController Controller, User Volunteer, Activity Activity) Setup(
            TestDb db, int approvalStatusId = 2, int eventStatusId = 1, DateTime? date = null)
        {
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID, approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId, date: date);
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");
            return (controller, volunteer, activity);
        }

        private static int ParticipantCount(TestDb db, int activityId) =>
            db.Context.ActivityParticipants.AsNoTracking().Count(p => p.ActivityID == activityId);

        

        [Fact]
        public async Task TC14_Join_RegistersTheVolunteer()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);

            await controller.Join(activity.ActivityID);

            Assert.True(db.Context.ActivityParticipants.AsNoTracking().Any(p =>
                p.ActivityID == activity.ActivityID && p.UserID == volunteer.UserID));
        }

        [Fact]
        public async Task TC14_Join_IncreasesTheParticipantCount()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            Assert.Equal(0, ParticipantCount(db, activity.ActivityID));

            await controller.Join(activity.ActivityID);

            Assert.Equal(1, ParticipantCount(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC14_Join_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.Join(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal(activity.ActivityID, (int)redirect.RouteValues!["activityid"]!);
            Assert.Equal("Successfully joined the activity!", controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC14_Join_NotifiesTheVolunteer()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);

            await controller.Join(activity.ActivityID);

            var notification = Assert.Single(db.Context.Notifications.AsNoTracking()
                .Where(x => x.UserID == volunteer.UserID).ToList());
            Assert.Equal(activity.ActivityID, notification.ActivityID);
            Assert.Equal("Joined", notification.Type);
            Assert.Equal("You successfully joined Beach Cleanup.", notification.Message);
            Assert.False(notification.IsRead);
        }

        [Fact]
        public async Task TC14_TwoDifferentVolunteers_CanBothJoin()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var second = TcHelpers.AddUserWithRole(db, "volunteer2", "Volunteer");
            var secondController = ControllerFactory.Create(db.Context, second.UserID, "Volunteer");

            await controller.Join(activity.ActivityID);
            await secondController.Join(activity.ActivityID);

            Assert.Equal(2, ParticipantCount(db, activity.ActivityID));
        }

        

        [Fact]
        public async Task TC14_Join_PendingActivity_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, approvalStatusId: 1);

            var result = await controller.Join(activity.ActivityID);

            Assert.IsType<NotFoundResult>(result);
            Assert.Equal(0, ParticipantCount(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC14_Join_AnActivityThatDoesNotExist_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            Assert.IsType<NotFoundResult>(await controller.Join(9999));
        }

        [Theory]
        [InlineData(2)]   
        [InlineData(3)]   
        [InlineData(4)]   
        [InlineData(5)]   
        public async Task TC14_Join_AnActivityThatIsNotUpcoming_IsRejected(int eventStatusId)
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: eventStatusId);

            var result = await controller.Join(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("This activity is not available for registration.",
                controller.TempData["ErrorMessage"]);
            Assert.Equal(0, ParticipantCount(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC14_Join_AnActivityThatAlreadyStarted_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, date: DateTime.Now.AddDays(-1));

            await controller.Join(activity.ActivityID);

            Assert.Equal("This activity is not available for registration.",
                controller.TempData["ErrorMessage"]);
            Assert.Equal(0, ParticipantCount(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC14_Join_WhenNotLoggedIn_IsForbidden()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var anonymous = ControllerFactory.Create(db.Context);   // no login claim

            var result = await anonymous.Join(activity.ActivityID);

            Assert.IsType<ForbidResult>(result);
            Assert.Equal(0, ParticipantCount(db, activity.ActivityID));
        }

        // ---- Who may join ----

        [Fact]
        public void TC14_Join_RequiresTheVolunteerRole()
        {
            var authorize = typeof(ActivitiesController).GetMethod("Join")!
                .GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(authorize);
            Assert.Equal("Volunteer", authorize.Roles);
        }
    }
}