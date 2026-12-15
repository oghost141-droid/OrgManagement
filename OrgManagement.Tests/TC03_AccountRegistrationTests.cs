using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OrgManagement.Models;
using OrgManagement.ViewModels;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-03: Account registration
    public class Tc03_AccountRegistrationTests
    {
        private static RegisterViewModel NewModel(string roleName, string name = "newuser") => new()
        {
            UserName = name,
            Email = $"{name}@test.com",
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            SelectedRole = roleName
        };

        [Theory]
        [InlineData("Volunteer")]
        [InlineData("OrganizationAdmin")]
        public async Task TC03_ValidRegistration_RedirectsToLogin_WithSuccessMessage(string roleName)
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, roleName);
            var controller = TcHelpers.CreateAccountController(db);

            var result = await controller.Register(NewModel(roleName));

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Login", redirect.ActionName);
            Assert.Equal("Registration successful! You may now log in.",
                controller.TempData["SuccessMessage"]);
        }

        [Theory]
        [InlineData("Volunteer")]
        [InlineData("OrganizationAdmin")]
        public async Task TC03_ValidRegistration_CreatesUser_WithTheChosenRoleOnly(string roleName)
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, roleName);
            var controller = TcHelpers.CreateAccountController(db);

            await controller.Register(NewModel(roleName));

            var saved = await db.Context.Users.SingleAsync(u => u.Email == "newuser@test.com");
            Assert.Equal("newuser", saved.UserName);

            var assignedRoles = await db.Context.UserRoles
                .Where(ur => ur.UserID == saved.UserID)
                .Select(ur => ur.Role.RoleName)
                .ToListAsync();

            Assert.Equal(roleName, Assert.Single(assignedRoles));
        }

        [Fact]
        public async Task TC03_ValidRegistration_StoresAHashedPassword_NotPlainText()
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, "Volunteer");
            var controller = TcHelpers.CreateAccountController(db);

            await controller.Register(NewModel("Volunteer"));

            var saved = await db.Context.Users.SingleAsync(u => u.Email == "newuser@test.com");
            Assert.NotEqual("Password123!", saved.PasswordHash);

            var hasher = new PasswordHasher<User>();
            Assert.NotEqual(PasswordVerificationResult.Failed,
                hasher.VerifyHashedPassword(saved, saved.PasswordHash, "Password123!"));
            Assert.Equal(PasswordVerificationResult.Failed,
                hasher.VerifyHashedPassword(saved, saved.PasswordHash, "WrongPassword!"));
        }

        [Fact]
        public async Task TC03_CannotRegisterAsAdmin()
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, "Admin");
            var controller = TcHelpers.CreateAccountController(db);
            int usersBefore = await db.Context.Users.CountAsync();

            var result = await controller.Register(NewModel("Admin"));

            Assert.IsType<ViewResult>(result);   // stays on the form
            Assert.Contains(controller.ModelState["SelectedRole"]!.Errors,
                e => e.ErrorMessage == "Invalid role selected.");
            Assert.Equal(usersBefore, await db.Context.Users.CountAsync());
        }
    }
}