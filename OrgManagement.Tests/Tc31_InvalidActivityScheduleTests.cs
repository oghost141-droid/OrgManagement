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
   
    public class Tc31_InvalidActivityScheduleTests
    {
        private const string EndBeforeStart = "End date must be later than the start date.";

        private static byte[] MakePng()
        {
            using var bitmap = new SKBitmap(20, 20);
            bitmap.Erase(SKColors.SteelBlue);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Png, 90);
            return data.ToArray();
        }

        private static IFormFile ValidPoster()
        {
            var png = MakePng();
            return new FormFile(new MemoryStream(png), 0, png.Length, "posterFile", "poster.png");
        }

        
        private static Activity Form(DateTime start, DateTime? end, int id = 0) => new Activity
        {
            ActivityID = id,
            ActivityName = "Tree Planting",
            CatchyPhrase = "Plant a tree",
            ActivityDate = start,
            ActivityEndDate = end,
            Description = "Bring water.",
            ContactLink = "organizer@test.com",
            MaxParticipants = 10
        };

        private static (ActivitiesController Controller, User Owner) CreateSetup(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            return (ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin"), owner);
        }

        
        private static (ActivitiesController Controller, Activity Activity) EditSetup(TestDb db)
        {
            var (controller, owner) = CreateSetup(db);
            var activity = db.AddActivity(owner.UserID);
            activity.PosterImage = new byte[] { 1, 2, 3 };
            activity.PosterContentType = "image/jpeg";
            db.Context.SaveChanges();
            return (controller, activity);
        }

       

        [Theory]
        [InlineData(0)]     
        [InlineData(-1)]    
        [InlineData(-48)]   
        public async Task TC31_Create_EndNotAfterStart_IsRejected(int endOffsetHours)
        {
            using var db = new TestDb();
            var (controller, _) = CreateSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Create(Form(start, start.AddHours(endOffsetHours)), ValidPoster());

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityEndDate"]!.Errors,
                e => e.ErrorMessage == EndBeforeStart);
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC31_Create_EndOneMinuteAfterStart_IsAccepted()
        {
            using var db = new TestDb();
            var (controller, _) = CreateSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Create(Form(start, start.AddMinutes(1)), ValidPoster());

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Single(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC31_Create_WithoutAnEndDate_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _) = CreateSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Create(Form(start, null), ValidPoster());

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityEndDate"]!.Errors,
                e => e.ErrorMessage == "Activity end date is required.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC31_Create_WithAStartDateInThePast_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _) = CreateSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(-1);

            var result = await controller.Create(Form(start, start.AddHours(3)), ValidPoster());

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityDate"]!.Errors,
                e => e.ErrorMessage == "Activity date must be in the future.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC31_Create_RejectedSchedule_KeepsWhatTheUserTyped()
        {
            using var db = new TestDb();
            var (controller, _) = CreateSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Create(Form(start, start), ValidPoster());

            var model = Assert.IsType<Activity>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal("Tree Planting", model.ActivityName);
        }

        

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task TC31_Edit_EndNotAfterStart_IsRejected_AndTheScheduleIsKept(int endOffsetHours)
        {
            using var db = new TestDb();
            var (controller, activity) = EditSetup(db);
            var originalStart = activity.ActivityDate;
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Edit(
                activity.ActivityID, Form(start, start.AddHours(endOffsetHours), activity.ActivityID), null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityEndDate"]!.Errors,
                e => e.ErrorMessage == EndBeforeStart);
            var saved = await db.Context.Activities.AsNoTracking().SingleAsync();
            Assert.Equal(originalStart, saved.ActivityDate);
        }

        [Fact]
        public async Task TC31_Edit_WithoutAnEndDate_IsRejected()
        {
            using var db = new TestDb();
            var (controller, activity) = EditSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Edit(
                activity.ActivityID, Form(start, null, activity.ActivityID), null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["ActivityEndDate"]!.Errors,
                e => e.ErrorMessage == "Activity end date is required.");
        }

        [Fact]
        public async Task TC31_Edit_AValidSchedule_IsAccepted()
        {
            using var db = new TestDb();
            var (controller, activity) = EditSetup(db);
            var start = ActivityStatusService.PhilippineNow().AddDays(14);

            var result = await controller.Edit(
                activity.ActivityID, Form(start, start.AddHours(2), activity.ActivityID), null);

            Assert.IsType<RedirectToActionResult>(result);
        }
    }
}