using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
   
    public class Tc16_DuplicateRegistrationTests
    {
        
        private static (ActivitiesController Controller, User Volunteer, Activity Activity) Setup(TestDb db)
        {
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");
            return (controller, volunteer, activity);
        }

        private static int RowsFor(TestDb db, int activityId, int userId) =>
            db.Context.ActivityParticipants.AsNoTracking()
                .Count(p => p.ActivityID == activityId && p.UserID == userId);


        [Fact]
        public async Task TC16_JoiningTwice_RegistersTheVolunteerOnlyOnce()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);

            await controller.Join(activity.ActivityID);
            await controller.Join(activity.ActivityID);

            Assert.Equal(1, RowsFor(db, activity.ActivityID, volunteer.UserID));
        }

        [Fact]
        public async Task TC16_SecondJoin_ShowsAnErrorMessage_AndRedirectsToDetails()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            await controller.Join(activity.ActivityID);

            var result = await controller.Join(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("You have already joined this activity.", controller.TempData["ErrorMessage"]);
        }

        [Fact]
        public async Task TC16_SecondJoin_DoesNotSendAnotherNotification()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);

            await controller.Join(activity.ActivityID);
            await controller.Join(activity.ActivityID);

            Assert.Equal(1, db.Context.Notifications.AsNoTracking()
                .Count(x => x.UserID == volunteer.UserID));
        }

        [Fact]
        public async Task TC16_Details_ShowsThatTheVolunteerHasAlreadyJoined()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            await controller.Join(activity.ActivityID);

            await controller.Details(activity.ActivityID);

            Assert.True((bool)controller.ViewData["HasJoined"]!);
            Assert.Equal(1, (int)controller.ViewData["ParticipantCount"]!);
        }

        

        [Fact]
        public async Task TC16_DifferentVolunteers_CanJoinTheSameActivity()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var second = TcHelpers.AddUserWithRole(db, "volunteer2", "Volunteer");
            var secondController = ControllerFactory.Create(db.Context, second.UserID, "Volunteer");

            await controller.Join(activity.ActivityID);
            await secondController.Join(activity.ActivityID);

            Assert.Equal(2, db.Context.ActivityParticipants.AsNoTracking()
                .Count(p => p.ActivityID == activity.ActivityID));
        }

        [Fact]
        public async Task TC16_TheSameVolunteer_CanJoinDifferentActivities()
        {
            using var db = new TestDb();
            var (controller, volunteer, first) = Setup(db);
            var organizer = TcHelpers.AddUserWithRole(db, "organizer2", "OrganizationAdmin");
            var second = db.AddActivity(organizer.UserID);

            await controller.Join(first.ActivityID);
            await controller.Join(second.ActivityID);

            Assert.Equal(1, RowsFor(db, first.ActivityID, volunteer.UserID));
            Assert.Equal(1, RowsFor(db, second.ActivityID, volunteer.UserID));
        }

        

        [Fact]
        public async Task TC16_TheDatabase_RejectsADuplicateRow_EvenIfTheControllerIsBypassed()
        {
            using var db = new TestDb();
            var (controller, volunteer, activity) = Setup(db);
            await controller.Join(activity.ActivityID);

            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });

            Assert.Throws<DbUpdateException>(() => { db.Context.SaveChanges(); });
        }
    }
}