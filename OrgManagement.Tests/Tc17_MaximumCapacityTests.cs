using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc17_MaximumCapacityTests
    {
        
        private static (Activity Activity, User Organizer) SetupActivity(TestDb db, int maxParticipants)
        {
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID, maxParticipants: maxParticipants);
            return (activity, organizer);
        }

        
        private static void Fill(TestDb db, Activity activity, int count)
        {
            for (int i = 1; i <= count; i++)
            {
                var filler = TcHelpers.AddUserWithRole(db, $"filler{i}", "Volunteer");
                db.Context.ActivityParticipants.Add(
                    new ActivityParticipant { ActivityID = activity.ActivityID, UserID = filler.UserID });
            }
            db.Context.SaveChanges();
        }

        private static (ActivitiesController Controller, User Volunteer) NewVolunteer(TestDb db, string name)
        {
            var volunteer = TcHelpers.AddUserWithRole(db, name, "Volunteer");
            return (ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer"), volunteer);
        }

        private static int ParticipantCount(TestDb db, int activityId) =>
            db.Context.ActivityParticipants.AsNoTracking().Count(p => p.ActivityID == activityId);

        

        [Fact]
        public async Task TC17_FullActivity_RejectsAnotherVolunteer()
        {
            using var db = new TestDb();
            var (activity, _) = SetupActivity(db, maxParticipants: 2);
            Fill(db, activity, 2);
            var (controller, volunteer) = NewVolunteer(db, "late");

            var result = await controller.Join(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("This activity is already full.", controller.TempData["ErrorMessage"]);
            Assert.Equal(2, ParticipantCount(db, activity.ActivityID));
            Assert.False(db.Context.ActivityParticipants.AsNoTracking()
                .Any(p => p.UserID == volunteer.UserID));
        }

        [Fact]
        public async Task TC17_FullActivity_DoesNotNotifyTheRejectedVolunteer()
        {
            using var db = new TestDb();
            var (activity, _) = SetupActivity(db, maxParticipants: 1);
            Fill(db, activity, 1);
            var (controller, volunteer) = NewVolunteer(db, "late");

            await controller.Join(activity.ActivityID);

            Assert.Empty(db.Context.Notifications.AsNoTracking()
                .Where(x => x.UserID == volunteer.UserID).ToList());
        }

        [Fact]
        public async Task TC17_ActivityWithOneSlot_IsFullAfterTheFirstVolunteerJoins()
        {
            using var db = new TestDb();
            var (activity, _) = SetupActivity(db, maxParticipants: 1);
            var (first, firstVolunteer) = NewVolunteer(db, "first");
            var (second, _) = NewVolunteer(db, "second");

            await first.Join(activity.ActivityID);
            await second.Join(activity.ActivityID);

            var row = Assert.Single(db.Context.ActivityParticipants.AsNoTracking()
                .Where(p => p.ActivityID == activity.ActivityID).ToList());
            Assert.Equal(firstVolunteer.UserID, row.UserID);
            Assert.Equal("This activity is already full.", second.TempData["ErrorMessage"]);
        }

        
        [Fact]
        public async Task TC17_TheLastFreeSlot_CanBeTaken()
        {
            using var db = new TestDb();
            var (activity, _) = SetupActivity(db, maxParticipants: 3);
            Fill(db, activity, 2);   
            var (controller, volunteer) = NewVolunteer(db, "last");

            await controller.Join(activity.ActivityID);

            Assert.Equal(3, ParticipantCount(db, activity.ActivityID));
            Assert.True(db.Context.ActivityParticipants.AsNoTracking()
                .Any(p => p.UserID == volunteer.UserID));
            Assert.Equal("Successfully joined the activity!", controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC17_ParticipantCount_NeverGoesAboveTheMaximum()
        {
            using var db = new TestDb();
            var (activity, _) = SetupActivity(db, maxParticipants: 3);

            for (int i = 1; i <= 6; i++)
            {
                var (controller, _) = NewVolunteer(db, $"volunteer{i}");
                await controller.Join(activity.ActivityID);
            }

            Assert.Equal(3, ParticipantCount(db, activity.ActivityID));
        }

        

        [Fact]
        public async Task TC17_Details_ShowsTheNumberOfRegisteredVolunteers()
        {
            using var db = new TestDb();
            var (activity, _) = SetupActivity(db, maxParticipants: 2);
            Fill(db, activity, 2);
            var (controller, _) = NewVolunteer(db, "viewer");

            await controller.Details(activity.ActivityID);

            Assert.Equal(2, (int)controller.ViewData["ParticipantCount"]!);
            Assert.False((bool)controller.ViewData["HasJoined"]!);
        }
    }
}