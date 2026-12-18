using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Controllers;
using OrgManagement.Models;
using OrgManagement.Services;
using Xunit;

namespace OrgManagement.Tests
{
   
    public class Tc20_OversizedImageTests
    {
        private const int FiveMB = 5 * 1024 * 1024;
        private const string TooBigMessage = "The poster must not exceed 5 MB.";

        private static ActivitiesController SetupController(TestDb db)
        {
            var owner = TcHelpers.AddUserWithRole(db, "owner", "OrganizationAdmin");
            return ControllerFactory.Create(db.Context, owner.UserID, "OrganizationAdmin");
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

        private static IFormFile MakeFile(int sizeInBytes, string fileName) =>
            new FormFile(new MemoryStream(new byte[sizeInBytes]), 0, sizeInBytes, "posterFile", fileName);

        

        [Theory]
        [InlineData("big.png")]
        [InlineData("big.jpg")]
        [InlineData("big.jpeg")]
        public async Task TC20_FileOver5MB_IsRejected_WithASizeError(string fileName)
        {
            using var db = new TestDb();
            var controller = SetupController(db);

            var result = await controller.Create(ValidForm(), MakeFile(FiveMB + 1, fileName));

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == TooBigMessage);
        }

        [Fact]
        public async Task TC20_FileOver5MB_DoesNotCreateTheActivity()
        {
            using var db = new TestDb();
            var controller = SetupController(db);

            await controller.Create(ValidForm(), MakeFile(FiveMB + 1, "big.png"));

            Assert.Empty(db.Context.Activities.AsNoTracking().ToList());
        }

        [Fact]
        public async Task TC20_FileOver5MB_KeepsWhatTheUserTyped_SoTheyCanTryAgain()
        {
            using var db = new TestDb();
            var controller = SetupController(db);

            var result = await controller.Create(ValidForm(), MakeFile(FiveMB + 1, "big.png"));

            var view = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<Activity>(view.Model);
            Assert.Equal("Tree Planting", model.ActivityName);
        }

        [Fact]
        public async Task TC20_AVeryLargeFile_IsRejected()
        {
            using var db = new TestDb();
            var controller = SetupController(db);

            var result = await controller.Create(ValidForm(), MakeFile(20 * 1024 * 1024, "huge.png"));

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState["posterFile"]!.Errors,
                e => e.ErrorMessage == TooBigMessage);
        }

        

        [Fact]
        public async Task TC20_FileOfExactly5MB_PassesTheSizeCheck()
        {
            using var db = new TestDb();
            var controller = SetupController(db);

            
            await controller.Create(ValidForm(), MakeFile(FiveMB, "limit.png"));

            var errors = controller.ModelState["posterFile"]!.Errors;
            Assert.DoesNotContain(errors, e => e.ErrorMessage == TooBigMessage);
            Assert.Contains(errors, e => e.ErrorMessage == "Invalid or damaged image.");
        }
    }
}