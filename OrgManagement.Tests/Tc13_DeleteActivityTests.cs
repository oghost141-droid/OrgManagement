using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc13_DeleteActivityTests
    {
        
        private static (ActivitiesController Controller, User Owner, Activity Activity) Setup(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var activity = db.AddActivity(owner.UserID);
            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (controller, owner, activity);
        }

        private static bool Exists(TestDb db, int id) =>
            db.Context.Activities.AsNoTracking().Any(a => a.ActivityID == id);

        

        [Fact]
        public async Task TC13_DeletePage_ShowsTheActivity_ToItsOrganizer()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.Delete(activity.ActivityID);

            var view = Assert.IsType<ViewResult>(result);
            Assert.Equal(activity.ActivityID, Assert.IsType<Activity>(view.Model).ActivityID);
        }

        [Fact]
        public async Task TC13_DeletePage_WithoutAnId_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            Assert.IsType<NotFoundResult>(await controller.Delete((int?)null));
        }

        [Fact]
        public async Task TC13_DeletePage_ForAnActivityThatDoesNotExist_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            Assert.IsType<NotFoundResult>(await controller.Delete(9999));
        }

        [Fact]
        public async Task TC13_DeletePage_ForAnotherOrganizersActivity_IsForbidden()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");

            Assert.IsType<ForbidResult>(await controller.Delete(activity.ActivityID));
        }

        [Fact]
        public async Task TC13_DeletePage_ForAnAdmin_IsAllowed()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var controller = ControllerFactory.Create(db.Context, admin.UserID, "Admin");

            Assert.IsType<ViewResult>(await controller.Delete(activity.ActivityID));
        }

        

        [Fact]
        public async Task TC13_Delete_ByTheOrganizer_RemovesTheActivity()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            await controller.DeleteConfirmed(activity.ActivityID);

            Assert.False(Exists(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC13_Delete_RedirectsToTheActivityList()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.DeleteConfirmed(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        [Fact]
        public async Task TC13_Delete_ByAnAdmin_RemovesTheActivity()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var controller = ControllerFactory.Create(db.Context, admin.UserID, "Admin");

            await controller.DeleteConfirmed(activity.ActivityID);

            Assert.False(Exists(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC13_Delete_RemovesOnlyThatActivity()
        {
            using var db = new TestDb();
            var (controller, owner, activity) = Setup(db);
            var other = db.AddActivity(owner.UserID);

            await controller.DeleteConfirmed(activity.ActivityID);

            Assert.False(Exists(db, activity.ActivityID));
            Assert.True(Exists(db, other.ActivityID));
        }

        

        [Fact]
        public async Task TC13_Delete_ByAnotherOrganizer_IsForbidden_AndKeepsTheActivity()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");

            var result = await controller.DeleteConfirmed(activity.ActivityID);

            Assert.IsType<ForbidResult>(result);
            Assert.True(Exists(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC13_Delete_ByAVolunteer_IsForbidden_AndKeepsTheActivity()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");

            var result = await controller.DeleteConfirmed(activity.ActivityID);

            Assert.IsType<ForbidResult>(result);
            Assert.True(Exists(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC13_Delete_WhileVolunteersAreRegistered_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var volunteer = TcHelpers.AddUserWithRole(db, "vol1", "Volunteer");
            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });
            db.Context.SaveChanges();

            var result = await controller.DeleteConfirmed(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("Cannot delete an activity with registered volunteers.",
                controller.TempData["ErrorMessage"]);
            Assert.True(Exists(db, activity.ActivityID));
        }

        [Fact]
        public async Task TC13_Delete_AnActivityThatIsAlreadyGone_RedirectsToTheList()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            var result = await controller.DeleteConfirmed(9999);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
        }

        

        [Fact]
        public void TC13_Delete_RequiresAnAdminOrOrganizationAdminRole()
        {
            var deleteMethods = typeof(ActivitiesController).GetMethods()
                .Where(m => m.Name == "Delete" || m.Name == "DeleteConfirmed").ToList();

            Assert.Equal(2, deleteMethods.Count);  
            foreach (var method in deleteMethods)
            {
                var authorize = method.GetCustomAttribute<AuthorizeAttribute>();
                Assert.NotNull(authorize);
                Assert.Equal("Admin,OrganizationAdmin", authorize.Roles);
            }
        }
    }
}