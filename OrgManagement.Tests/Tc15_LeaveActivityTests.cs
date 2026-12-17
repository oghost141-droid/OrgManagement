using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc15_LeaveActivityTests
    {
        
        private static (ActivitiesController Controller, User Volunteer, Activity Activity) Setup(
            TestDb db, int approvalStatusId = 2, int maxParticipants = 10)
        {
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID, approvalStatusId: approvalStatusId,
                maxParticipants: maxParticipants);
            var volunteer = Register(db, activity, "volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");
            return (controller, volunteer, activity);
        }

        private static User Register(TestDb db, Activity activity, string name)
        {
            var volunteer = TcHelpers.AddUserWithRole(db, name, "Volunteer");
            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });
            db.Context.SaveChanges();
            return volunteer;
        }

        private static int ParticipantCount(TestDb db, int activityId) =>
            db.Context.ActivityParticipants.AsNoTracking().Count(p => p.ActivityID == activityId);

        

        [Fact]
        public async Task TC15_Leave_RemovesTheRegistration()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);

            await controller.Leave(activity.ActivityID);

            Assert.False(db.Context.ActivityParticipants.AsNoTracking().Any(p =>
                p.ActivityID == activity.ActivityID && p.UserID == volunteer.UserID));
        }

        [Fact]
        public async Task TC15_Leave_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.Leave(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal(activity.ActivityID, (int)redirect.RouteValues!["activityid"]!);
            Assert.Equal("Successfully left the activity!", controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC15_Leave_KeepsTheOtherVolunteersRegistered()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var other = Register(db, activity, "volunteer2");

            await controller.Leave(activity.ActivityID);

            var remaining = db.Context.ActivityParticipants.AsNoTracking()
                .Where(p => p.ActivityID == activity.ActivityID).ToList();
            var row = Assert.Single(remaining);
            Assert.Equal(other.UserID, row.UserID);
        }

        [Fact]
        public async Task TC15_Leave_NotifiesTheVolunteer()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);

            await controller.Leave(activity.ActivityID);

            var notification = Assert.Single(db.Context.Notifications.AsNoTracking()
                .Where(x => x.UserID == volunteer.UserID).ToList());
            Assert.Equal("Left", notification.Type);
            Assert.Equal("You have left Beach Cleanup.", notification.Message);
        }

        [Fact]
        public async Task TC15_Leave_FreesTheSlotForAnotherVolunteer()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, maxParticipants: 1);   
            var waiting = TcHelpers.AddUserWithRole(db, "waiting", "Volunteer");
            var waitingController = ControllerFactory.Create(db.Context, waiting.UserID, "Volunteer");

            await waitingController.Join(activity.ActivityID);
            Assert.Equal("This activity is already full.", waitingController.TempData["ErrorMessage"]);

            await controller.Leave(activity.ActivityID);
            await waitingController.Join(activity.ActivityID);

            var row = Assert.Single(db.Context.ActivityParticipants.AsNoTracking()
                .Where(p => p.ActivityID == activity.ActivityID).ToList());
            Assert.Equal(waiting.UserID, row.UserID);
        }

        [Fact]
        public async Task TC15_Volunteer_CanJoinAgain_AfterLeaving()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            await controller.Leave(activity.ActivityID);
            await controller.Join(activity.ActivityID);

            Assert.Equal(1, ParticipantCount(db, activity.ActivityID));
        }

        

        [Fact]
        public async Task TC15_Leave_WhenNotRegistered_ChangesNothing()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var stranger = TcHelpers.AddUserWithRole(db, "stranger", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, stranger.UserID, "Volunteer");

            await controller.Leave(activity.ActivityID);

            Assert.Equal(1, ParticipantCount(db, activity.ActivityID));   
            Assert.Null(controller.TempData["SuccessMessage"]);
            Assert.Empty(db.Context.Notifications.AsNoTracking()
                .Where(x => x.UserID == stranger.UserID).ToList());
        }

        [Fact]
        public async Task TC15_Leave_AnActivityThatIsNotApproved_RedirectsToTheList()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, approvalStatusId: 1);

            var result = await controller.Leave(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        [Fact]
        public async Task TC15_Leave_WhenNotLoggedIn_IsForbidden()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var anonymous = ControllerFactory.Create(db.Context);

            var result = await anonymous.Leave(activity.ActivityID);

            Assert.IsType<ForbidResult>(result);
            Assert.Equal(1, ParticipantCount(db, activity.ActivityID));
        }

        

        [Fact]
        public void TC15_Leave_RequiresTheVolunteerRole()
        {
            var authorize = typeof(ActivitiesController).GetMethod("Leave")!
                .GetCustomAttribute<AuthorizeAttribute>();

            Assert.NotNull(authorize);
            Assert.Equal("Volunteer", authorize.Roles);
        }
    }
}