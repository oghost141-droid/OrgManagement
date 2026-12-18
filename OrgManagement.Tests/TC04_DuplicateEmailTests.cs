using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.ViewModels;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-04: Registration with existing email
    public class Tc04_DuplicateEmailTests
    {
        private static RegisterViewModel ModelWithExistingEmail() => new()
        {
            UserName = "someoneelse",
            Email = "existing@test.com",   // already registered in each test below
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            SelectedRole = "Volunteer"
        };

        [Fact]
        public async Task TC04_ExistingEmail_IsRejected_WithAnEmailError()
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, "Volunteer");
            db.AddUser("existing");   // creates existing@test.com
            var controller = TcHelpers.CreateAccountController(db);

            var result = await controller.Register(ModelWithExistingEmail());

            Assert.IsType<ViewResult>(result);   // stays on the registration form
            Assert.Contains(controller.ModelState["Email"]!.Errors,
                e => e.ErrorMessage == "Email is already registered.");
            Assert.False(controller.TempData.ContainsKey("SuccessMessage"));
        }

        [Fact]
        public async Task TC04_ExistingEmail_DoesNotCreateASecondAccount_OrRole()
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, "Volunteer");
            db.AddUser("existing");
            int usersBefore = await db.Context.Users.CountAsync();
            int rolesAssignedBefore = await db.Context.UserRoles.CountAsync();
            var controller = TcHelpers.CreateAccountController(db);

            await controller.Register(ModelWithExistingEmail());

            Assert.Equal(usersBefore, await db.Context.Users.CountAsync());
            Assert.Equal(rolesAssignedBefore, await db.Context.UserRoles.CountAsync());
        }

        [Fact]
        public async Task TC04_ExistingEmail_LeavesTheOriginalAccountUntouched()
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, "Volunteer");
            var original = db.AddUser("existing");
            string originalHash = original.PasswordHash;
            var controller = TcHelpers.CreateAccountController(db);

            await controller.Register(ModelWithExistingEmail());

            var saved = await db.Context.Users.AsNoTracking()
                .SingleAsync(u => u.Email == "existing@test.com");
            Assert.Equal("existing", saved.UserName);
            Assert.Equal(originalHash, saved.PasswordHash);
        }
    }
}