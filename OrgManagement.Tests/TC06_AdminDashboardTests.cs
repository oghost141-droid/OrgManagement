using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.ViewModels;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-06: Access admin dashboard
    public class Tc06_AdminDashboardTests
    {
        private static AdminDashboardViewModel GetModel(IActionResult result)
        {
            var view = Assert.IsType<ViewResult>(result);
            return Assert.IsType<AdminDashboardViewModel>(view.Model);
        }

        [Fact]
        public async Task TC06_Dashboard_ShowsTheCorrectTotals()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var org = db.AddUser("org");
            db.AddActivity(org.UserID, approvalStatusId: 1);   // pending
            db.AddActivity(org.UserID, approvalStatusId: 1);   // pending
            db.AddActivity(org.UserID, approvalStatusId: 2);   // approved
            db.AddActivity(org.UserID, approvalStatusId: 3);   // rejected

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var model = GetModel(await controller.Index());

            Assert.Equal(2, model.TotalUsers);
            Assert.Equal(4, model.TotalActivities);
            Assert.Equal(2, model.PendingActivities);
            Assert.Equal(1, model.ApprovedActivities);
        }

        [Fact]
        public async Task TC06_Dashboard_ListsOnlyPendingRequests_OldestDateFirst_WithCreator()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var org = db.AddUser("org");
            db.AddActivity(org.UserID, approvalStatusId: 1, date: DateTime.Now.AddDays(10));
            db.AddActivity(org.UserID, approvalStatusId: 1, date: DateTime.Now.AddDays(2));
            db.AddActivity(org.UserID, approvalStatusId: 2);   // approved, must not be listed

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var model = GetModel(await controller.Index());

            Assert.Equal(2, model.PendingRequests.Count);
            Assert.All(model.PendingRequests, a => Assert.Equal(1, a.ApprovalStatusID));
            Assert.True(model.PendingRequests[0].ActivityDate < model.PendingRequests[1].ActivityDate);
            Assert.All(model.PendingRequests, a => Assert.NotNull(a.CreatedByUser));
        }

        [Fact]
        public async Task TC06_Dashboard_WithNoActivities_ShowsZeroes()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var model = GetModel(await controller.Index());

            Assert.Equal(0, model.TotalActivities);
            Assert.Equal(0, model.PendingActivities);
            Assert.Equal(0, model.ApprovedActivities);
            Assert.Empty(model.PendingRequests);
        }

        // ---- Dashboard actions: Approve and Reject ----

        [Fact]
        public async Task TC06_Approve_PendingActivity_MarksApproved_AndRecordsTheReviewer()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var org = db.AddUser("org");
            var activity = db.AddActivity(org.UserID, approvalStatusId: 1);

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var result = await controller.Approve(activity.ActivityID);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);

            // ExecuteUpdate bypasses the change tracker, so read it fresh from the database
            var saved = await db.Context.Activities.AsNoTracking()
                .SingleAsync(a => a.ActivityID == activity.ActivityID);
            Assert.Equal(2, saved.ApprovalStatusID);
            Assert.Equal(admin.UserID, saved.ReviewedByUserID);
            Assert.Equal("Activity successfully approved!", controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC06_Reject_PendingActivity_MarksRejected_AndRecordsTheReviewer()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var org = db.AddUser("org");
            var activity = db.AddActivity(org.UserID, approvalStatusId: 1);

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            await controller.Reject(activity.ActivityID);

            var saved = await db.Context.Activities.AsNoTracking()
                .SingleAsync(a => a.ActivityID == activity.ActivityID);
            Assert.Equal(3, saved.ApprovalStatusID);
            Assert.Equal(admin.UserID, saved.ReviewedByUserID);
            Assert.Equal("Activity successfully rejected!", controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC06_Approve_AlreadyReviewedActivity_IsLeftUnchanged()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var org = db.AddUser("org");
            var activity = db.AddActivity(org.UserID, approvalStatusId: 3);   // already rejected

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            await controller.Approve(activity.ActivityID);

            var saved = await db.Context.Activities.AsNoTracking()
                .SingleAsync(a => a.ActivityID == activity.ActivityID);
            Assert.Equal(3, saved.ApprovalStatusID);
            Assert.Equal("Activity not found or already reviewed.", controller.TempData["ErrorMessage"]);
        }
    }
}