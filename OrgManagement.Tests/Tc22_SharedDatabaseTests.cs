using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Data;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc22_SharedDatabaseTests
    {
        private static (ActivitiesController Controller, User User) Device(
            ApplicationDbContext context, TestDb db, string name, string role)
        {
            var user = TcHelpers.AddUserWithRole(db, name, role);
            return (ControllerFactory.Create(context, user.UserID, role), user);
        }

        private static int ParticipantCountSeenBy(ActivitiesController controller)
        {
            return (int)controller.ViewData["ParticipantCount"]!;
        }

       

        [Fact]
        public async Task TC22_AnActivitySavedOnDeviceA_IsListedOnDeviceB()
        {
            using var db = new TestDb();
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);          // saved through device A
            using var deviceBContext = db.NewContext();
            var (deviceB, _) = Device(deviceBContext, db, "volunteerB", "Volunteer");

            var result = await deviceB.Index(null);

            var view = Assert.IsType<ViewResult>(result);
            var listed = Assert.IsAssignableFrom<IEnumerable<Activity>>(view.Model).ToList();
            Assert.Contains(listed, a => a.ActivityID == activity.ActivityID);
        }

        [Fact]
        public async Task TC22_ARegistrationMadeOnDeviceA_IsSeenOnDeviceB()
        {
            using var db = new TestDb();
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);
            var (deviceA, _) = Device(db.Context, db, "volunteerA", "Volunteer");
            using var deviceBContext = db.NewContext();
            var (deviceB, _) = Device(deviceBContext, db, "volunteerB", "Volunteer");

            await deviceA.Join(activity.ActivityID);
            await deviceB.Details(activity.ActivityID);

            Assert.Equal(1, ParticipantCountSeenBy(deviceB));
            Assert.False((bool)deviceB.ViewData["HasJoined"]!);   
        }

        [Fact]
        public async Task TC22_ALeaveMadeOnDeviceA_IsSeenOnDeviceB()
        {
            using var db = new TestDb();
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);
            var (deviceA, _) = Device(db.Context, db, "volunteerA", "Volunteer");
            using var deviceBContext = db.NewContext();
            var (deviceB, _) = Device(deviceBContext, db, "volunteerB", "Volunteer");
            await deviceA.Join(activity.ActivityID);

            await deviceA.Leave(activity.ActivityID);
            await deviceB.Details(activity.ActivityID);

            Assert.Equal(0, ParticipantCountSeenBy(deviceB));
        }

        [Fact]
        public async Task TC22_ACancellationMadeOnDeviceA_IsSeenOnDeviceB()
        {
            using var db = new TestDb();
            var (organizerA, organizer) = Device(db.Context, db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);
            using var deviceBContext = db.NewContext();
            var (deviceB, _) = Device(deviceBContext, db, "volunteerB", "Volunteer");

            await organizerA.UpdateActivityStatus(activity.ActivityID, "Cancelled", null);
            var result = await deviceB.Index("Cancelled");

            var view = Assert.IsType<ViewResult>(result);
            var listed = Assert.IsAssignableFrom<IEnumerable<Activity>>(view.Model).ToList();
            Assert.Contains(listed, a => a.ActivityID == activity.ActivityID);
        }

        

        [Fact]
        public async Task TC22_RegistrationsFromBothDevices_AreAllKept()
        {
            using var db = new TestDb();
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);
            var (deviceA, _) = Device(db.Context, db, "volunteerA", "Volunteer");
            using var deviceBContext = db.NewContext();
            var (deviceB, _) = Device(deviceBContext, db, "volunteerB", "Volunteer");

            await deviceA.Join(activity.ActivityID);
            await deviceB.Join(activity.ActivityID);

            await deviceA.Details(activity.ActivityID);
            await deviceB.Details(activity.ActivityID);
            Assert.Equal(2, ParticipantCountSeenBy(deviceA));
            Assert.Equal(2, ParticipantCountSeenBy(deviceB));
        }

        [Fact]
        public async Task TC22_TheCapacityLimit_IsSharedAcrossDevices()
        {
            using var db = new TestDb();
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID, maxParticipants: 1);
            var (deviceA, _) = Device(db.Context, db, "volunteerA", "Volunteer");
            using var deviceBContext = db.NewContext();
            var (deviceB, _) = Device(deviceBContext, db, "volunteerB", "Volunteer");

            await deviceA.Join(activity.ActivityID);  
            await deviceB.Join(activity.ActivityID);

            Assert.Equal("This activity is already full.", deviceB.TempData["ErrorMessage"]);
            Assert.Equal(1, db.Context.ActivityParticipants.AsNoTracking()
                .Count(p => p.ActivityID == activity.ActivityID));
        }

        [Fact]
        public async Task TC22_TheSameVolunteer_CannotJoinTwice_ByUsingTwoDevices()
        {
            using var db = new TestDb();
            var organizer = TcHelpers.AddUserWithRole(db, "organizer", "OrganizationAdmin");
            var activity = db.AddActivity(organizer.UserID);
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var phone = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");
            using var laptopContext = db.NewContext();
            var laptop = ControllerFactory.Create(laptopContext, volunteer.UserID, "Volunteer");

            await phone.Join(activity.ActivityID);
            await laptop.Join(activity.ActivityID);

            Assert.Equal("You have already joined this activity.", laptop.TempData["ErrorMessage"]);
            Assert.Equal(1, db.Context.ActivityParticipants.AsNoTracking()
                .Count(p => p.ActivityID == activity.ActivityID));
        }
    }
}