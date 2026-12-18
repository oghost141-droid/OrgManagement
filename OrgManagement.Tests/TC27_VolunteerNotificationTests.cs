using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-27: Receive volunteer notifications
    // Volunteers see a notification when an activity they joined is updated
    public class Tc27_VolunteerNotificationTests
    {
        // An approved, upcoming activity and a controller logged in as its organizer
        private static (ActivitiesController Organizer, Activity Activity) Setup(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var activity = db.AddActivity(owner.UserID, approvalStatusId: 2);
            var organizer = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (organizer, activity);
        }

        private static User Register(TestDb db, Activity activity, string name)
        {
            var volunteer = TcHelpers.AddUserWithRole(db, name, "Volunteer");
            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });
            db.Context.SaveChanges();
            return volunteer;
        }

        // What the volunteer sees on the Notifications page
        private static async Task<List<Notification>> InboxOf(TestDb db, User volunteer)
        {
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, volunteer.UserID.ToString()),
                new Claim(ClaimTypes.Role, "Volunteer")
            }, "TestAuth");

            var controller = new NotificationsController(db.Context)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) }
                }
            };

            var view = Assert.IsType<ViewResult>(await controller.Index());
            return Assert.IsAssignableFrom<IEnumerable<Notification>>(view.Model).ToList();
        }

        // ---- Activity updates ----

        [Fact]
        public async Task TC27_Cancel_ShowsACancelledNotification()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);
            var volunteer = Register(db, activity, "vol");

            await organizer.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            var note = Assert.Single(await InboxOf(db, volunteer));
            Assert.Equal("Cancelled", note.Type);
            Assert.Equal("Beach Cleanup has been cancelled.", note.Message);
            Assert.Equal(activity.ActivityID, note.ActivityID);
            Assert.False(note.IsRead);
        }

        [Fact]
        public async Task TC27_Postpone_ShowsAPostponedNotification()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);
            var volunteer = Register(db, activity, "vol");

            await organizer.UpdateActivityStatus(activity.ActivityID, "Postponed", null);

            var note = Assert.Single(await InboxOf(db, volunteer));
            Assert.Equal("Postponed", note.Type);
            Assert.Equal("Beach Cleanup has been postponed.", note.Message);
            Assert.Equal(activity.ActivityID, note.ActivityID);
        }

        [Fact]
        public async Task TC27_Reschedule_ShowsTheNewDateInTheNotification()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);
            var volunteer = Register(db, activity, "vol");
            var newDate = ActivityStatusService.PhilippineNow().AddDays(14);

            await organizer.UpdateActivityStatus(activity.ActivityID, "Rescheduled", newDate);

            var note = Assert.Single(await InboxOf(db, volunteer));
            Assert.Equal("Rescheduled", note.Type);
            Assert.Equal(
                $"Beach Cleanup has been rescheduled to {newDate.ToString("MMM d, yyyy h:mm tt")}.",
                note.Message);
        }

        [Fact]
        public async Task TC27_Update_NotifiesEveryRegisteredVolunteer()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);
            var first = Register(db, activity, "vol1");
            var second = Register(db, activity, "vol2");

            await organizer.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.Single(await InboxOf(db, first));
            Assert.Single(await InboxOf(db, second));
        }

        // ---- Who is NOT notified ----

        [Fact]
        public async Task TC27_Update_DoesNotNotifyVolunteersWhoNeverJoined()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);
            Register(db, activity, "joined");
            var bystander = TcHelpers.AddUserWithRole(db, "bystander", "Volunteer");

            await organizer.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.Empty(await InboxOf(db, bystander));
        }

        [Fact]
        public async Task TC27_Update_DoesNotNotifyVolunteersOfAnotherActivity()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);
            var owner2 = TcHelpers.AddUserWithRole(db, "owner2", "OrganizationAdmin");
            var otherActivity = db.AddActivity(owner2.UserID, approvalStatusId: 2);
            var otherVolunteer = Register(db, otherActivity, "elsewhere");

            await organizer.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.Empty(await InboxOf(db, otherVolunteer));
        }

        [Fact]
        public async Task TC27_Update_WithNoRegisteredVolunteers_SendsNothing()
        {
            using var db = new TestDb();
            var (organizer, activity) = Setup(db);

            var result = await organizer.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal(0, await db.Context.Notifications.CountAsync());
        }

        [Fact]
        public async Task TC27_ARefusedUpdate_SendsNoNotification()
        {
            using var db = new TestDb();
            var (_, activity) = Setup(db);
            var volunteer = Register(db, activity, "vol");
            var stranger = TcHelpers.AddUserWithRole(db, "stranger", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, stranger.UserID, "OrganizationAdmin");

            var result = await controller.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);

            Assert.IsType<ForbidResult>(result);
            Assert.Empty(await InboxOf(db, volunteer));
        }

        // ---- Joining and leaving ----

        [Fact]
        public async Task TC27_Joining_ShowsAJoinedNotification()
        {
            using var db = new TestDb();
            var (_, activity) = Setup(db);
            var volunteer = TcHelpers.AddUserWithRole(db, "vol", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");

            await controller.Join(activity.ActivityID);

            var note = Assert.Single(await InboxOf(db, volunteer));
            Assert.Equal("Joined", note.Type);
            Assert.Equal("You successfully joined Beach Cleanup.", note.Message);
        }

        [Fact]
        public async Task TC27_Leaving_ShowsALeftNotification()
        {
            using var db = new TestDb();
            var (_, activity) = Setup(db);
            var volunteer = Register(db, activity, "vol");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");

            await controller.Leave(activity.ActivityID);

            var note = Assert.Single(await InboxOf(db, volunteer));
            Assert.Equal("Left", note.Type);
            Assert.Equal("You have left Beach Cleanup.", note.Message);
        }
    }
}