using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using OrgManagement.Controllers;
using OrgManagement.ViewModels;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-02: Login functions with invalid credentials - an error message is shown
    public class Tc02_InvalidLoginTests
    {
        // The message the code shows today. Your test case says "Invalid credentials",
        // so change this one line (and the two lines in AccountController.Login) to match.
        private const string InvalidMessage = "Invalid email or password.";

        private static void AssertShowsInvalidMessage(AccountController controller) =>
            Assert.Contains(controller.ModelState[string.Empty]!.Errors,
                e => e.ErrorMessage == InvalidMessage);

        // ---- Wrong details ----

        [Fact]
        public async Task TC02_UnknownEmail_ShowsTheErrorMessage_AndStaysOnTheLoginPage()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");
            var spy = new SignInSpy();
            var controller = spy.NewController(db);

            var result = await controller.Login(
                new LoginViewModel { Email = "nobody@test.com", Password = "Password123!" });

            Assert.IsType<ViewResult>(result);
            AssertShowsInvalidMessage(controller);
            Assert.Equal(0, spy.Count);   // not logged in
        }

        [Fact]
        public async Task TC02_WrongPassword_ShowsTheErrorMessage_AndStaysOnTheLoginPage()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");
            var spy = new SignInSpy();
            var controller = spy.NewController(db);

            var result = await controller.Login(
                new LoginViewModel { Email = "alice@test.com", Password = "WrongPassword!" });

            Assert.IsType<ViewResult>(result);
            AssertShowsInvalidMessage(controller);
            Assert.Equal(0, spy.Count);
        }

        [Fact]
        public async Task TC02_TheMessageDoesNotRevealWhetherTheEmailOrThePasswordWasWrong()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");

            var unknownEmail = new SignInSpy().NewController(db);
            await unknownEmail.Login(new LoginViewModel { Email = "nobody@test.com", Password = "Password123!" });

            var wrongPassword = new SignInSpy().NewController(db);
            await wrongPassword.Login(new LoginViewModel { Email = "alice@test.com", Password = "WrongPassword!" });

            Assert.Equal(
                unknownEmail.ModelState[string.Empty]!.Errors.Single().ErrorMessage,
                wrongPassword.ModelState[string.Empty]!.Errors.Single().ErrorMessage);
        }

        [Fact]
        public async Task TC02_TheTypedEmailIsKept_SoTheUserCanTryAgain()
        {
            using var db = new TestDb();
            var controller = new SignInSpy().NewController(db);

            var result = await controller.Login(
                new LoginViewModel { Email = "nobody@test.com", Password = "Password123!" });

            var model = Assert.IsType<LoginViewModel>(Assert.IsType<ViewResult>(result).Model);
            Assert.Equal("nobody@test.com", model.Email);
        }

        [Fact]
        public async Task TC02_AccountWithoutARole_CannotLogIn()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "norole", "Password123!");   // no roles
            var spy = new SignInSpy();
            var controller = spy.NewController(db);

            var result = await controller.Login(
                new LoginViewModel { Email = "norole@test.com", Password = "Password123!" });

            Assert.IsType<ViewResult>(result);
            Assert.Contains(controller.ModelState[string.Empty]!.Errors,
                e => e.ErrorMessage == "Your account has no assigned role.");
            Assert.Equal(0, spy.Count);
        }

        // ---- Missing details ----

        [Fact]
        public async Task TC02_AFormWithErrors_IsReturnedWithoutLoggingAnyoneIn()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");
            var spy = new SignInSpy();
            var controller = spy.NewController(db);
            controller.ModelState.AddModelError("Password", "The Password field is required.");

            var result = await controller.Login(new LoginViewModel { Email = "alice@test.com", Password = "" });

            Assert.IsType<ViewResult>(result);
            Assert.Equal(0, spy.Count);
        }

        [Fact]
        public void TC02_EmailAndPassword_AreRequiredFields()
        {
            var model = new LoginViewModel();   // both left empty
            var results = new List<ValidationResult>();

            bool valid = Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);

            Assert.False(valid);
            Assert.Contains(results, r => r.MemberNames.Contains(nameof(LoginViewModel.Email)));
            Assert.Contains(results, r => r.MemberNames.Contains(nameof(LoginViewModel.Password)));
        }

        // ---- Protection against guessing ----

        [Fact]
        public void TC02_LoginAttempts_AreRateLimited()
        {
            var post = typeof(AccountController).GetMethods()
                .Single(m => m.Name == "Login" && m.GetCustomAttribute<HttpPostAttribute>() != null);

            var limit = post.GetCustomAttribute<EnableRateLimitingAttribute>();

            Assert.NotNull(limit);
            Assert.Equal("LoginPolicy", limit!.PolicyName);
        }
    }
}