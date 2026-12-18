using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
    public static class TcStatusHelpers
    {
        public const int Upcoming = 1;
        public const int Ongoing = 2;
        public const int Completed = 3;
        public const int Cancelled = 4;
        public const int Postponed = 5;

        // The same clock the service uses
        public static DateTime Now => ActivityStatusService.PhilippineNow();

        // An activity with an exact schedule and status (approved by default)
        public static Activity AddTimed(
            TestDb db, int creatorId, DateTime start, DateTime? end,
            int eventStatusId = Upcoming, int approvalStatusId = 2)
        {
            var activity = db.AddActivity(creatorId, approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId, date: start);
            activity.ActivityEndDate = end;
            db.Context.SaveChanges();
            return activity;
        }

        public static async Task RunServiceAsync(TestDb db) =>
            await new ActivityStatusService(db.Context).UpdateStatusesAsync();

        // ExecuteUpdate bypasses the change tracker, so always read the status fresh
        public static async Task<int> StatusOf(TestDb db, int id) =>
            (await db.Context.Activities.AsNoTracking()
                .SingleAsync(a => a.ActivityID == id)).EventStatusID;

        // What an anonymous visitor sees under a status filter
        public static async Task<List<Activity>> ListedUnder(TestDb db, string? status)
        {
            db.Context.ChangeTracker.Clear();
            var controller = ControllerFactory.Create(db.Context);
            var view = Assert.IsType<ViewResult>(await controller.Index(status));
            return Assert.IsAssignableFrom<IEnumerable<Activity>>(view.Model).ToList();
        }
    }
}