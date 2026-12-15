using System.Reflection;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using OrgManagement.Controllers;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-05: Logout function
    public class Tc05_LogoutTests
    {
        private static Mock<IAuthenticationService> FakeAuthService()
        {
            var auth = new Mock<IAuthenticationService>();
            auth.Setup(x => x.SignOutAsync(
                    It.IsAny<HttpContext>(),
                    It.IsAny<string>(),
                    It.IsAny<AuthenticationProperties>()))
                .Returns(Task.CompletedTask);
            return auth;
        }

        [Fact]
        public async Task TC05_Logout_SignsOutOfTheCookieScheme_ExactlyOnce()
        {
            using var db = new TestDb();
            var auth = FakeAuthService();
            var controller = TcHelpers.CreateAccountController(db, auth);

            await controller.Logout();

            auth.Verify(x => x.SignOutAsync(
                It.IsAny<HttpContext>(),
                CookieAuthenticationDefaults.AuthenticationScheme,
                It.IsAny<AuthenticationProperties>()), Times.Once);
        }

        [Fact]
        public async Task TC05_Logout_RedirectsToHomePage()
        {
            using var db = new TestDb();
            var controller = TcHelpers.CreateAccountController(db, FakeAuthService());

            var result = await controller.Logout();

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal("Home", redirect.ControllerName);
        }

        [Fact]
        public void TC05_Logout_IsPostOnly_AndRequiresALoggedInUser()
        {
            var logout = typeof(AccountController).GetMethod(nameof(AccountController.Logout))!;

            Assert.NotNull(logout.GetCustomAttribute<HttpPostAttribute>());
            Assert.NotNull(logout.GetCustomAttribute<AuthorizeAttribute>());
            Assert.NotNull(logout.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
        }
    }
}