using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
    
    public class Tc12_EditActivityTests
    {
        private static readonly byte[] ExistingPoster = { 1, 2, 3 };

        
        private static (ActivitiesController Controller, User Owner, Activity Activity) Setup(
            TestDb db, int approvalStatusId = 2, int eventStatusId = 1, DateTime? date = null)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var activity = db.AddActivity(owner.UserID, approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId, date: date);
            activity.PosterImage = ExistingPoster;
            activity.PosterContentType = "image/jpeg";
            db.Context.SaveChanges();

            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (controller, owner, activity);
        }

        
        private static Activity FormFor(Activity existing)
        {
            var start = ActivityStatusService.PhilippineNow().AddDays(14);
            return new Activity
            {
                ActivityID = existing.ActivityID,
                ActivityName = "Tree Planting Drive",
                CatchyPhrase = "Plant a tree",
                ActivityDate = start,
                ActivityEndDate = start.AddHours(4),
                Description = "Bring water.",
                ContactLink = "newcontact@test.com",
                MaxParticipants = 25
            };
        }

        private static async Task<Activity> Reload(TestDb db, int id) =>
            await db.Context.Activities.AsNoTracking().SingleAsync(a => a.ActivityID == id);

        private static async Task AssertNothingChanged(TestDb db, int id)
        {
            var saved = await Reload(db, id);
            Assert.Equal("Beach Cleanup", saved.ActivityName);
            Assert.Equal("Clean the shore", saved.CatchyPhrase);
            Assert.Equal(10, saved.MaxParticipants);
        }

        private static void RegisterVolunteer(TestDb db, Activity activity)
        {
            var volunteer = TcHelpers.AddUserWithRole(db, "vol1", "Volunteer");
            db.Context.ActivityParticipants.Add(
                new ActivityParticipant { ActivityID = activity.ActivityID, UserID = volunteer.UserID });
            db.Context.SaveChanges();
        }

        

        [Fact]
        public async Task TC12_EditForm_ShowsTheActivity_ToItsOrganizer()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.Edit(activity.ActivityID);

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Activity>(view.Model);
            Assert.Equal(activity.ActivityID, model.ActivityID);
        }

        [Fact]
        public async Task TC12_EditForm_WithoutAnId_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            Assert.IsType<NotFoundResult>(await controller.Edit((int?)null));
        }

        [Fact]
        public async Task TC12_EditForm_ForAnActivityThatDoesNotExist_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);

            Assert.IsType<NotFoundResult>(await controller.Edit(9999));
        }

        [Fact]
        public async Task TC12_EditForm_ForAnotherOrganizersActivity_IsForbidden()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");

            Assert.IsType<ForbidResult>(await controller.Edit(activity.ActivityID));
        }

       

        [Fact]
        public async Task TC12_Edit_SavesTheNewDetails()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var form = FormFor(activity);

            await controller.Edit(activity.ActivityID, form, null);

            var saved = await Reload(db, activity.ActivityID);
            Assert.Equal("Tree Planting Drive", saved.ActivityName);
            Assert.Equal("Plant a tree", saved.CatchyPhrase);
            Assert.Equal("Bring water.", saved.Description);
            Assert.Equal("newcontact@test.com", saved.ContactLink);
            Assert.Equal(25, saved.MaxParticipants);
            Assert.Equal(form.ActivityDate, saved.ActivityDate);
            Assert.Equal(form.ActivityEndDate, saved.ActivityEndDate);
        }

        [Fact]
        public async Task TC12_Edit_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), null);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal(activity.ActivityID, (int)redirect.RouteValues!["activityid"]!);
            Assert.Equal("Activity updated and submitted for reapproval.",
                controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC12_Edit_SendsTheActivityBackForApproval()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            activity.ReviewedByUserID = admin.UserID;
            db.Context.SaveChanges();

            await controller.Edit(activity.ActivityID, FormFor(activity), null);

            var saved = await Reload(db, activity.ActivityID);
            Assert.Equal(1, saved.ApprovalStatusID);  
            Assert.Null(saved.ReviewedByUserID);
        }

        
        [Fact]
        public async Task TC12_Edit_ByAnotherOrganizer_IsForbidden_AndChangesNothing()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), null);

            Assert.IsType<ForbidResult>(result);
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_WhileVolunteersAreRegistered_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            RegisterVolunteer(db, activity);

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors,
                e => e.ErrorMessage == "This activity cannot be edited while volunteers are registered.");
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Theory]
        [InlineData(2)]   // Ongoing
        [InlineData(3)]   // Completed
        [InlineData(4)]   // Cancelled
        public async Task TC12_Edit_AnActivityThatIsNotUpcoming_IsRejected(int eventStatusId)
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, eventStatusId: eventStatusId);

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors,
                e => e.ErrorMessage == "Only upcoming activities can be edited.");
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_AnActivityThatAlreadyStarted_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db, date: DateTime.Now.AddDays(-1));

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors,
                e => e.ErrorMessage == "Only upcoming activities can be edited.");
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_WithAStartDateInThePast_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var form = FormFor(activity);
            form.ActivityDate = ActivityStatusService.PhilippineNow().AddDays(-1);
            form.ActivityEndDate = form.ActivityDate.AddHours(2);

            var result = await controller.Edit(activity.ActivityID, form, null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityDate"]!.Errors,
                e => e.ErrorMessage == "Activity date must be in the future.");
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_WithAnEndDateBeforeTheStartDate_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var form = FormFor(activity);
            form.ActivityEndDate = form.ActivityDate.AddHours(-1);

            var result = await controller.Edit(activity.ActivityID, form, null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityEndDate"]!.Errors,
                e => e.ErrorMessage == "End date must be later than the start date.");
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_WithoutAnEndDate_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var form = FormFor(activity);
            form.ActivityEndDate = null;

            var result = await controller.Edit(activity.ActivityID, form, null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityEndDate"]!.Errors,
                e => e.ErrorMessage == "Activity end date is required.");
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_WhenTheIdsDoNotMatch_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var form = FormFor(activity);
            form.ActivityID = activity.ActivityID + 1;

            Assert.IsType<NotFoundResult>(await controller.Edit(activity.ActivityID, form, null));
            await AssertNothingChanged(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC12_Edit_AnActivityThatDoesNotExist_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _, _) = Setup(db);
            var form = new Activity { ActivityID = 9999 };

            Assert.IsType<NotFoundResult>(await controller.Edit(9999, form, null));
        }

        

        [Fact]
        public void TC12_Edit_RequiresTheOrganizationAdminRole()
        {
            var editMethods = typeof(ActivitiesController).GetMethods()
                .Where(m => m.Name == "Edit").ToList();

            Assert.Equal(2, editMethods.Count);   
            foreach (var method in editMethods)
            {
                var authorize = method.GetCustomAttribute<AuthorizeAttribute>();
                Assert.NotNull(authorize);
                Assert.Equal("OrganizationAdmin", authorize.Roles);
            }
        }
    }
}