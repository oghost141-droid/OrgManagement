using System.Text;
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
    // TC-21: Replace activity poster
    // An Organization Admin can replace an existing poster
    public class Tc21_ReplacePosterTests
    {
        private static readonly byte[] OldPoster = { 1, 2, 3 };

        // An approved, upcoming activity that already has a poster
        private static (ActivitiesController Controller, User Owner, Activity Activity) Setup(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var activity = db.AddActivity(owner.UserID, approvalStatusId: 2);
            activity.PosterImage = OldPoster;
            activity.PosterContentType = "image/jpeg";
            db.Context.SaveChanges();

            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (controller, owner, activity);
        }

        // What the Edit form would post back (valid, future dates)
        private static Activity FormFor(Activity existing)
        {
            var start = ActivityStatusService.PhilippineNow().AddDays(14);
            return new Activity
            {
                ActivityID = existing.ActivityID,
                ActivityName = "Beach Cleanup",
                CatchyPhrase = "Clean the shore",
                ActivityDate = start,
                ActivityEndDate = start.AddHours(3),
                Description = "Bring gloves.",
                ContactLink = "organizer@test.com",
                MaxParticipants = 10
            };
        }

        private static byte[] MakeImage(SKEncodedImageFormat format)
        {
            using var bitmap = new SKBitmap(20, 20);
            bitmap.Erase(SKColors.SteelBlue);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, 90);
            return data.ToArray();
        }

        private static IFormFile MakeFile(byte[] bytes, string fileName) =>
            new FormFile(new MemoryStream(bytes), 0, bytes.Length, "posterFile", fileName);

        private static async Task<Activity> Reload(TestDb db, int id) =>
            await db.Context.Activities.AsNoTracking().SingleAsync(a => a.ActivityID == id);

        private static async Task AssertOldPosterKept(TestDb db, int id)
        {
            var saved = await Reload(db, id);
            Assert.Equal(OldPoster, saved.PosterImage);
            Assert.Equal("image/jpeg", saved.PosterContentType);
        }

        // ---- Replacing with a valid image ----

        [Theory]
        [InlineData("new.png", SKEncodedImageFormat.Png, "image/png")]
        [InlineData("new.jpg", SKEncodedImageFormat.Jpeg, "image/jpeg")]
        public async Task TC21_NewImage_ReplacesTheOldPoster(
            string fileName, SKEncodedImageFormat format, string expectedContentType)
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var newImage = MakeImage(format);

            await controller.Edit(activity.ActivityID, FormFor(activity), MakeFile(newImage, fileName));

            var saved = await Reload(db, activity.ActivityID);
            Assert.Equal(newImage, saved.PosterImage);
            Assert.NotEqual(OldPoster, saved.PosterImage);
            Assert.Equal(expectedContentType, saved.PosterContentType);
            Assert.Equal(string.Empty, saved.PosterURL);
        }

        [Fact]
        public async Task TC21_NewImage_RedirectsToDetails_WithSuccessMessage()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var file = MakeFile(MakeImage(SKEncodedImageFormat.Png), "new.png");

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), file);

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            Assert.Equal("Activity updated and submitted for reapproval.",
                controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC21_NewImage_SendsTheActivityBackForApproval()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var file = MakeFile(MakeImage(SKEncodedImageFormat.Png), "new.png");

            await controller.Edit(activity.ActivityID, FormFor(activity), file);

            var saved = await Reload(db, activity.ActivityID);
            Assert.Equal(1, saved.ApprovalStatusID);   // Pending again
        }

        [Fact]
        public async Task TC21_TheActivityNowServesTheNewPoster()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var newImage = MakeImage(SKEncodedImageFormat.Png);

            await controller.Edit(activity.ActivityID, FormFor(activity), MakeFile(newImage, "new.png"));
            var result = await controller.Poster(activity.ActivityID);   // the owner can still view it

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal(newImage, file.FileContents);
            Assert.Equal("image/png", file.ContentType);
        }

        [Fact]
        public async Task TC21_NoNewFile_KeepsTheOldPoster()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);

            await controller.Edit(activity.ActivityID, FormFor(activity), null);

            await AssertOldPosterKept(db, activity.ActivityID);
        }

        // ---- Replacement rejected: the old poster must survive ----

        [Fact]
        public async Task TC21_FileOver5MB_IsRejected_AndTheOldPosterIsKept()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var tooBig = MakeFile(new byte[5 * 1024 * 1024 + 1], "big.png");

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), tooBig);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "The poster must not exceed 5 MB.");
            await AssertOldPosterKept(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC21_UnsupportedFileType_IsRejected_AndTheOldPosterIsKept()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var gif = MakeFile(MakeImage(SKEncodedImageFormat.Png), "new.gif");

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), gif);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Only JPG, JPEG, and PNG files are allowed.");
            await AssertOldPosterKept(db, activity.ActivityID);
        }

        [Fact]
        public async Task TC21_FileThatIsNotAnImage_IsRejected_AndTheOldPosterIsKept()
        {
            using var db = new TestDb();
            var (controller, _, activity) = Setup(db);
            var fake = MakeFile(Encoding.UTF8.GetBytes("not an image"), "new.png");

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), fake);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Invalid or damaged image.");
            await AssertOldPosterKept(db, activity.ActivityID);
        }

        // ---- Who may replace ----

        [Fact]
        public async Task TC21_AnotherOrganizer_CannotReplaceThePoster()
        {
            using var db = new TestDb();
            var (_, _, activity) = Setup(db);
            var other = TcHelpers.AddUserWithRole(db, "other", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, other.UserID, "OrganizationAdmin");
            var file = MakeFile(MakeImage(SKEncodedImageFormat.Png), "new.png");

            var result = await controller.Edit(activity.ActivityID, FormFor(activity), file);

            Assert.IsType<ForbidResult>(result);
            await AssertOldPosterKept(db, activity.ActivityID);
        }
    }
}