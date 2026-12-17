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
    public class Tc19_UploadPosterTests
    {
        
        private static (ActivitiesController Controller, User Owner) Setup(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            var controller = ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
            return (controller, owner);
        }

       
        private static Activity ValidForm()
        {
            var start = ActivityStatusService.PhilippineNow().AddDays(14);
            return new Activity
            {
                ActivityName = "Tree Planting",
                CatchyPhrase = "Plant a tree",
                ActivityDate = start,
                ActivityEndDate = start.AddHours(3),
                Description = "Bring water.",
                ContactLink = "organizer@test.com",
                MaxParticipants = 10
            };
        }

        private static byte[] MakeImage(SKEncodedImageFormat format, int width = 20, int height = 20)
        {
            using var bitmap = new SKBitmap(width, height);
            bitmap.Erase(SKColors.SteelBlue);
            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(format, 90);
            return data.ToArray();
        }

        private static IFormFile MakeFile(byte[] bytes, string fileName) =>
            new FormFile(new MemoryStream(bytes), 0, bytes.Length, "posterFile", fileName);

        private static async Task<Activity> OnlyActivity(TestDb db) =>
            await db.Context.Activities.AsNoTracking().SingleAsync();

       

        [Theory]
        [InlineData("poster.jpg", SKEncodedImageFormat.Jpeg, "image/jpeg")]
        [InlineData("poster.jpeg", SKEncodedImageFormat.Jpeg, "image/jpeg")]
        [InlineData("poster.png", SKEncodedImageFormat.Png, "image/png")]
        [InlineData("POSTER.PNG", SKEncodedImageFormat.Png, "image/png")]
        public async Task TC19_ValidImage_IsAccepted_AndSaved(
            string fileName, SKEncodedImageFormat format, string expectedContentType)
        {
            using var db = new TestDb();
            var (controller, owner) = Setup(db);
            var image = MakeImage(format);

            var result = await controller.Create(ValidForm(), MakeFile(image, fileName));

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Details", redirect.ActionName);
            var saved = await OnlyActivity(db);
            Assert.Equal(image, saved.PosterImage);
            Assert.Equal(expectedContentType, saved.PosterContentType);
            Assert.Equal(string.Empty, saved.PosterURL);
            Assert.Equal(owner.UserID, saved.CreatedByUserID);
        }

        [Fact]
        public async Task TC19_NewActivity_WaitsForAdminApproval()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);

            await controller.Create(ValidForm(), MakeFile(MakeImage(SKEncodedImageFormat.Png), "poster.png"));

            var saved = await OnlyActivity(db);
            Assert.Equal(1, saved.ApprovalStatusID);   
            Assert.Equal(1, saved.EventStatusID);      
            Assert.Equal("Activity submitted for Admin approval.", controller.TempData["SuccessMessage"]);
        }

        [Fact]
        public async Task TC19_ImageAtTheMaximumSize_4096x4096_IsAccepted()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var wide = MakeImage(SKEncodedImageFormat.Png, width: 4096, height: 1);

            var result = await controller.Create(ValidForm(), MakeFile(wide, "wide.png"));

            Assert.IsType<RedirectToActionResult>(result);
        }

       

        [Theory]
        [InlineData("poster.png", SKEncodedImageFormat.Png, "image/png")]
        [InlineData("poster.jpg", SKEncodedImageFormat.Jpeg, "image/jpeg")]
        public async Task TC19_TheOrganizer_CanViewTheUploadedPoster(
            string fileName, SKEncodedImageFormat format, string expectedContentType)
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var image = MakeImage(format);
            await controller.Create(ValidForm(), MakeFile(image, fileName));
            var saved = await OnlyActivity(db);

            var result = await controller.Poster(saved.ActivityID);

            var file = Assert.IsType<FileContentResult>(result);
            Assert.Equal(image, file.FileContents);
            Assert.Equal(expectedContentType, file.ContentType);
            Assert.Equal("nosniff", controller.Response.Headers["X-Content-Type-Options"].ToString());
        }

        [Fact]
        public async Task TC19_AnApprovedPoster_IsVisibleToVisitorsWhoAreNotLoggedIn()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var image = MakeImage(SKEncodedImageFormat.Png);
            await controller.Create(ValidForm(), MakeFile(image, "poster.png"));
            var saved = await db.Context.Activities.SingleAsync();
            saved.ApprovalStatusID = 2;   
            db.Context.SaveChanges();
            var visitor = ControllerFactory.Create(db.Context);

            var result = await visitor.Poster(saved.ActivityID);

            Assert.Equal(image, Assert.IsType<FileContentResult>(result).FileContents);
        }

        [Fact]
        public async Task TC19_APendingPoster_IsHiddenFromVisitorsWhoAreNotLoggedIn()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            await controller.Create(ValidForm(), MakeFile(MakeImage(SKEncodedImageFormat.Png), "poster.png"));
            var saved = await OnlyActivity(db);
            var visitor = ControllerFactory.Create(db.Context);

            Assert.IsType<NotFoundResult>(await visitor.Poster(saved.ActivityID));
        }

        [Fact]
        public async Task TC19_Poster_ForAnActivityWithoutAnImage_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, owner) = Setup(db);
            var activity = db.AddActivity(owner.UserID);   

            Assert.IsType<NotFoundResult>(await controller.Poster(activity.ActivityID));
        }

        [Fact]
        public async Task TC19_Poster_ForAnActivityThatDoesNotExist_IsNotFound()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);

            Assert.IsType<NotFoundResult>(await controller.Poster(9999));
        }

       

        [Fact]
        public async Task TC19_NoFile_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);

            var result = await controller.Create(ValidForm(), null);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Please upload an activity poster.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Theory]
        [InlineData("poster.gif")]
        [InlineData("poster.bmp")]
        [InlineData("poster.pdf")]
        [InlineData("poster.webp")]
        public async Task TC19_UnsupportedFileType_IsRejected(string fileName)
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var file = MakeFile(MakeImage(SKEncodedImageFormat.Png), fileName);

            var result = await controller.Create(ValidForm(), file);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Only JPG, JPEG, and PNG files are allowed.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Theory]
        [InlineData("poster.png")]
        [InlineData("poster.jpg")]
        public async Task TC19_FileThatIsNotAnImage_IsRejected(string fileName)
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var fake = MakeFile(Encoding.UTF8.GetBytes("not an image"), fileName);

            var result = await controller.Create(ValidForm(), fake);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Invalid or damaged image.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC19_PngImageRenamedToJpg_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var disguised = MakeFile(MakeImage(SKEncodedImageFormat.Png), "poster.jpg");

            var result = await controller.Create(ValidForm(), disguised);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Invalid image format.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC19_JpegImageRenamedToPng_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var disguised = MakeFile(MakeImage(SKEncodedImageFormat.Jpeg), "poster.png");

            var result = await controller.Create(ValidForm(), disguised);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Invalid image format.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC19_ImageWiderThan4096Pixels_IsRejected()
        {
            using var db = new TestDb();
            var (controller, _) = Setup(db);
            var tooWide = MakeFile(MakeImage(SKEncodedImageFormat.Png, width: 4097, height: 1), "wide.png");

            var result = await controller.Create(ValidForm(), tooWide);

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == "Image dimensions must not exceed 4096 x 4096 pixels.");
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        
        [Fact]
        public async Task TC19_AVolunteer_CannotCreateAnActivity()
        {
            using var db = new TestDb();
            var volunteer = TcHelpers.AddUserWithRole(db, "volunteer", "Volunteer");
            var controller = ControllerFactory.Create(db.Context, volunteer.UserID, "Volunteer");

            var result = await controller.Create(
                ValidForm(), MakeFile(MakeImage(SKEncodedImageFormat.Png), "poster.png"));

            Assert.IsType<ForbidResult>(result);
            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }
    }
}