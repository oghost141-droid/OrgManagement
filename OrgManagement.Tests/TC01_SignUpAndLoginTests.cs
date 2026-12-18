using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrgManagement.Controllers;
using OrgManagement.ViewModels;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-01: Sign up and log in functions - a user can sign up and log in
    public class Tc01_SignUpAndLoginTests
    {
        private static RegisterViewModel SignUpForm(string role, string name = "newuser") => new()
        {
            UserName = name,
            Email = $"{name}@test.com",
            Password = "Password123!",
            ConfirmPassword = "Password123!",
            SelectedRole = role
        };

        // ---- The pages ----

        [Fact]
        public void TC01_SignUpAndLoginPages_ShowTheirForms()
        {
            using var db = new TestDb();
            var controller = new SignInSpy().NewController(db);

            Assert.IsType<RegisterViewModel>(Assert.IsType<ViewResult>(controller.Register()).Model);
            Assert.IsType<LoginViewModel>(Assert.IsType<ViewResult>(controller.Login()).Model);
        }

        [Fact]
        public void TC01_SignUpAndLoginPages_AreOpenToEveryone()
        {
            Assert.Null(typeof(AccountController).GetCustomAttribute<AuthorizeAttribute>());

            var pages = typeof(AccountController).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.Name is "Login" or "Register");
            Assert.All(pages, m => Assert.Null(m.GetCustomAttribute<AuthorizeAttribute>()));
        }

        // ---- The whole journey ----

        [Theory]
        [InlineData("Volunteer")]
        [InlineData("OrganizationAdmin")]
        public async Task TC01_ANewUser_CanSignUp_ThenLogIn_WithTheSameDetails(string role)
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, role);
            var spy = new SignInSpy();

            // Sign up
            var signUp = await spy.NewController(db).Register(SignUpForm(role));
            var toLogin = Assert.IsType<RedirectToActionResult>(signUp);
            Assert.Equal("Login", toLogin.ActionName);

            // Log in with the same email and password
            var login = await spy.NewController(db).Login(
                new LoginViewModel { Email = "newuser@test.com", Password = "Password123!" });

            var toHome = Assert.IsType<RedirectToActionResult>(login);
            Assert.Equal("Index", toHome.ActionName);
            Assert.Equal("Home", toHome.ControllerName);
            Assert.Equal(1, spy.Count);
        }

        [Fact]
        public async Task TC01_SigningUp_DoesNotLogTheUserInYet()
        {
            using var db = new TestDb();
            TcHelpers.EnsureRole(db, "Volunteer");
            var spy = new SignInSpy();

            await spy.NewController(db).Register(SignUpForm("Volunteer"));

            Assert.Equal(0, spy.Count);
        }

        // ---- What logging in does ----

        [Fact]
        public async Task TC01_LogIn_UsesTheCookieSignIn()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");
            var spy = new SignInSpy();

            await spy.NewController(db).Login(new LoginViewModel { Email = "alice@test.com", Password = "Password123!" });

            Assert.Equal(1, spy.Count);
            Assert.Equal(CookieAuthenticationDefaults.AuthenticationScheme, spy.Scheme);
        }

        [Fact]
        public async Task TC01_LogIn_SignsInTheRightUser_WithTheirDetailsAndRole()
        {
            using var db = new TestDb();
            var alice = TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");
            TcLoginHelpers.AddAccount(db, "bob", "OtherPassword1!", "OrganizationAdmin");
            var spy = new SignInSpy();

            await spy.NewController(db).Login(new LoginViewModel { Email = "alice@test.com", Password = "Password123!" });

            var principal = spy.Principal!;
            Assert.Equal(alice.UserID.ToString(), principal.FindFirst(ClaimTypes.NameIdentifier)!.Value);
            Assert.Equal("alice", principal.FindFirst(ClaimTypes.Name)!.Value);
            Assert.Equal("alice@test.com", principal.FindFirst(ClaimTypes.Email)!.Value);
            Assert.Equal("Volunteer", Assert.Single(principal.FindAll(ClaimTypes.Role)).Value);
        }

        [Fact]
        public async Task TC01_LogIn_AUserWithTwoRoles_GetsBothRoleClaims()
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "carol", "Password123!", "Volunteer", "OrganizationAdmin");
            var spy = new SignInSpy();

            await spy.NewController(db).Login(new LoginViewModel { Email = "carol@test.com", Password = "Password123!" });

            var roles = spy.Principal!.FindAll(ClaimTypes.Role).Select(c => c.Value).OrderBy(r => r).ToList();
            Assert.Equal(new[] { "OrganizationAdmin", "Volunteer" }, roles);
        }

        [Theory]
        [InlineData("Volunteer", "Home")]
        [InlineData("OrganizationAdmin", "Home")]
        [InlineData("Admin", "Admin")]
        public async Task TC01_LogIn_SendsEachRoleToTheRightPage(string role, string expectedController)
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "user", "Password123!", role);
            var spy = new SignInSpy();

            var result = await spy.NewController(db).Login(
                new LoginViewModel { Email = "user@test.com", Password = "Password123!" });

            var redirect = Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Index", redirect.ActionName);
            Assert.Equal(expectedController, redirect.ControllerName);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task TC01_LogIn_RememberMe_DecidesWhetherTheLoginLastsBeyondTheBrowser(bool rememberMe)
        {
            using var db = new TestDb();
            TcLoginHelpers.AddAccount(db, "alice", "Password123!", "Volunteer");
            var spy = new SignInSpy();

            await spy.NewController(db).Login(new LoginViewModel
            {
                Email = "alice@test.com",
                Password = "Password123!",
                RememberMe = rememberMe
            });

            Assert.Equal(rememberMe, spy.Properties!.IsPersistent);
        }
    }
}