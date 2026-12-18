
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using SkiaSharp;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-28: View activity start and end dates
    public class Tc28_ActivityScheduleTests
    {
        private static DateTime InDays(int days, int hour) =>
            ActivityStatusService.PhilippineNow()
                .Date.AddDays(days).AddHours(hour);

        private static Activity Scheduled(
            TestDb db, int creatorId, DateTime start, DateTime? end,
            int approvalStatusId = 2, int eventStatusId = 1)
        {
            var activity = db.AddActivity(
                creatorId,
                approvalStatusId: approvalStatusId,
                eventStatusId: eventStatusId,
                date: start);

            activity.ActivityEndDate = end;
            db.Context.SaveChanges();

            return activity;
        }

        private static (ActivitiesController Organizer, User Owner)
            OrganizerController(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(
                db, "owner", "OrganizationAdmin");

            return (
                ControllerFactory.Create(
                    db.Context,
                    owner.UserID,
                    "OrganizationAdmin"),
                owner);
        }

        private static async Task<Activity> Reload(TestDb db, int id) =>
            await db.Context.Activities
                .AsNoTracking()
                .SingleAsync(a => a.ActivityID == id);

        private static async Task<Activity> OpenDetails(TestDb db, int id)
        {
            db.Context.ChangeTracker.Clear();

            var controller = ControllerFactory.Create(db.Context);

            var view = Assert.IsType<ViewResult>(
                await controller.Details(id));

            return Assert.IsType<Activity>(view.Model);
        }

        // ---- Viewing the schedule ----

        [Fact]
        public async Task TC28_Details_ShowsTheStartAndEndDates()
        {
            using var db = new TestDb();

            var creator = db.AddUser("creator");
            var start = InDays(10, 9);
            var end = InDays(10, 17);

            var activity = Scheduled(
                db, creator.UserID, start, end);

            var model = await OpenDetails(
                db, activity.ActivityID);

            Assert.Equal(start, model.ActivityDate);
            Assert.Equal(end, model.ActivityEndDate);
        }

        [Fact]
        public async Task TC28_Details_ShowsAMultiDayScheduleInFull()
        {
            using var db = new TestDb();

            var creator = db.AddUser("creator");
            var start = InDays(10, 9);
            var end = InDays(12, 17);

            var activity = Scheduled(
                db, creator.UserID, start, end);

            var model = await OpenDetails(
                db, activity.ActivityID);

            Assert.Equal(start, model.ActivityDate);
            Assert.Equal(end, model.ActivityEndDate);

            Assert.Equal(
                TimeSpan.FromHours(56),
                model.ActivityEndDate!.Value - model.ActivityDate);
        }

        [Fact]
        public async Task TC28_Index_ShowsTheScheduleOfEveryActivity()
        {
            using var db = new TestDb();

            var creator = db.AddUser("creator");

            var first = Scheduled(
                db, creator.UserID,
                InDays(5, 8), InDays(5, 12));

            var second = Scheduled(
                db, creator.UserID,
                InDays(9, 13), InDays(10, 18));

            db.Context.ChangeTracker.Clear();

            var controller = ControllerFactory.Create(db.Context);

            var view = Assert.IsType<ViewResult>(
                await controller.Index(null));

            var model = Assert
                .IsAssignableFrom<IEnumerable<Activity>>(view.Model)
                .ToList();

            var a = model.Single(
                x => x.ActivityID == first.ActivityID);

            Assert.Equal(InDays(5, 8), a.ActivityDate);
            Assert.Equal(InDays(5, 12), a.ActivityEndDate);

            var b = model.Single(
                x => x.ActivityID == second.ActivityID);

            Assert.Equal(InDays(9, 13), b.ActivityDate);
            Assert.Equal(InDays(10, 18), b.ActivityEndDate);
        }

        [Fact]
        public async Task TC28_Index_ListsActivitiesInScheduleOrder_EarliestFirst()
        {
            using var db = new TestDb();

            var creator = db.AddUser("creator");

            var later = Scheduled(
                db, creator.UserID,
                InDays(20, 9), InDays(20, 12));

            var sooner = Scheduled(
                db, creator.UserID,
                InDays(3, 9), InDays(3, 12));

            var controller = ControllerFactory.Create(db.Context);

            var view = Assert.IsType<ViewResult>(
                await controller.Index(null));

            var model = Assert
                .IsAssignableFrom<IEnumerable<Activity>>(view.Model)
                .ToList();

            Assert.Equal(
                new[] { sooner.ActivityID, later.ActivityID },
                model.Select(a => a.ActivityID));
        }

        // ---- Saving the schedule ----

        [Fact]
        public async Task TC28_Create_SavesTheStartAndEndDatesExactly()
        {
            using var db = new TestDb();

            var (organizer, _) = OrganizerController(db);

            var start = InDays(14, 9);
            var end = InDays(15, 17);

            using var bitmap = new SKBitmap(20, 20);

            bitmap.Erase(SKColors.SteelBlue);

            using var image = SKImage.FromBitmap(bitmap);

            using var data = image.Encode(
                SKEncodedImageFormat.Png, 100);

            var bytes = data.ToArray();

            var poster = new FormFile(
                new MemoryStream(bytes),
                0,
                bytes.Length,
                "posterFile",
                "poster.png");

            await organizer.Create(new Activity
            {
                ActivityName = "Beach Cleanup",
                CatchyPhrase = "Clean the shore",
                ActivityDate = start,
                ActivityEndDate = end,
                Description = "Bring gloves.",
                ContactLink = "organizer@test.com",
                MaxParticipants = 20
            }, poster);

            var saved = await db.Context.Activities
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(start, saved.ActivityDate);
            Assert.Equal(end, saved.ActivityEndDate);
        }

        // ---- Rescheduling keeps the schedule correct ----

        [Fact]
        public async Task TC28_Reschedule_MovesBothDates_AndKeepsTheDuration()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var activity = Scheduled(
                db, owner.UserID,
                InDays(7, 9), InDays(7, 12));

            var newStart =
                ActivityStatusService.PhilippineNow().AddDays(14);

            await organizer.UpdateActivityStatus(
                activity.ActivityID, "Rescheduled", newStart);

            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(newStart, saved.ActivityDate);
            Assert.Equal(newStart.AddHours(3), saved.ActivityEndDate);
            Assert.Equal(1, saved.EventStatusID);
        }

        [Fact]
        public async Task TC28_Reschedule_OfAMultiDayActivity_KeepsItsFullLength()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var activity = Scheduled(
                db, owner.UserID,
                InDays(7, 9), InDays(9, 17));

            var newStart =
                ActivityStatusService.PhilippineNow().AddDays(21);

            await organizer.UpdateActivityStatus(
                activity.ActivityID, "Rescheduled", newStart);

            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(
                TimeSpan.FromHours(56),
                saved.ActivityEndDate!.Value - saved.ActivityDate);
        }

        [Fact]
        public async Task TC28_Reschedule_WithoutAnEndDate_MovesOnlyTheStart()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var activity = Scheduled(
                db, owner.UserID,
                InDays(7, 9), end: null);

            var newStart =
                ActivityStatusService.PhilippineNow().AddDays(14);

            await organizer.UpdateActivityStatus(
                activity.ActivityID, "Rescheduled", newStart);

            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(newStart, saved.ActivityDate);
            Assert.Null(saved.ActivityEndDate);
        }

        [Fact]
        public async Task TC28_Reschedule_OfAPostponedActivity_ReturnsItToUpcomingWithTheNewSchedule()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var activity = Scheduled(
                db, owner.UserID,
                InDays(7, 9), InDays(7, 12),
                eventStatusId: 5);

            var newStart =
                ActivityStatusService.PhilippineNow().AddDays(14);

            await organizer.UpdateActivityStatus(
                activity.ActivityID, "Rescheduled", newStart);

            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(1, saved.EventStatusID);
            Assert.Equal(newStart, saved.ActivityDate);
            Assert.Equal(newStart.AddHours(3), saved.ActivityEndDate);
        }

        // ---- Invalid rescheduling validation ----

        [Fact]
        public async Task TC28_Reschedule_ToAPastDate_IsRejected_AndTheScheduleIsUnchanged()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var start = InDays(7, 9);
            var end = InDays(7, 12);

            var activity = Scheduled(
                db, owner.UserID, start, end);

            var result = await organizer.UpdateActivityStatus(
                activity.ActivityID,
                "Rescheduled",
                ActivityStatusService.PhilippineNow().AddDays(-1));

            // Verify redirect instead of BadRequest
            var redirect =
                Assert.IsType<RedirectToActionResult>(result);

            Assert.Equal("Details", redirect.ActionName);

            Assert.Equal(
                activity.ActivityID,
                redirect.RouteValues!["activityid"]);

            // Verify the correct error message
            Assert.Equal(
                "The new schedule must be in the future.",
                organizer.TempData["StatusErrorMessage"]);

            Assert.Null(organizer.TempData["SuccessMessage"]);

            // Verify that the original schedule is unchanged
            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(start, saved.ActivityDate);
            Assert.Equal(end, saved.ActivityEndDate);
            Assert.Equal(1, saved.EventStatusID);
        }

        [Fact]
        public async Task TC28_Reschedule_ToTheSameDate_IsRejected()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var start = InDays(7, 9);
            var end = InDays(7, 12);

            var activity = Scheduled(
                db, owner.UserID, start, end);

            var result = await organizer.UpdateActivityStatus(
                activity.ActivityID,
                "Rescheduled",
                start);

            // Verify redirect instead of BadRequest
            var redirect =
                Assert.IsType<RedirectToActionResult>(result);

            Assert.Equal("Details", redirect.ActionName);

            Assert.Equal(
                activity.ActivityID,
                redirect.RouteValues!["activityid"]);

            // Verify the correct error message
            Assert.Equal(
                "Please select a different date and time.",
                organizer.TempData["StatusErrorMessage"]);

            Assert.Null(organizer.TempData["SuccessMessage"]);

            // Verify that the original schedule is unchanged
            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(start, saved.ActivityDate);
            Assert.Equal(end, saved.ActivityEndDate);
            Assert.Equal(1, saved.EventStatusID);
        }

        [Fact]
        public async Task TC28_Reschedule_WithoutANewDate_IsRejected()
        {
            using var db = new TestDb();

            var (organizer, owner) = OrganizerController(db);

            var start = InDays(7, 9);
            var end = InDays(7, 12);

            var activity = Scheduled(
                db, owner.UserID, start, end);

            var result = await organizer.UpdateActivityStatus(
                activity.ActivityID,
                "Rescheduled",
                null);

            // Verify redirect instead of BadRequest
            var redirect =
                Assert.IsType<RedirectToActionResult>(result);

            Assert.Equal("Details", redirect.ActionName);

            Assert.Equal(
                activity.ActivityID,
                redirect.RouteValues!["activityid"]);

            // Verify the correct error message
            Assert.Equal(
                "Please select a date and time before rescheduling.",
                organizer.TempData["StatusErrorMessage"]);

            Assert.Null(organizer.TempData["SuccessMessage"]);

            // Verify that the original schedule is unchanged
            var saved = await Reload(db, activity.ActivityID);

            Assert.Equal(start, saved.ActivityDate);
            Assert.Equal(end, saved.ActivityEndDate);
            Assert.Equal(1, saved.EventStatusID);
        }
    }
}
