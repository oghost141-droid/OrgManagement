using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Moq;
using OrgManagement.Controllers;
using OrgManagement.Models;

namespace OrgManagement.Tests
{
    // Stands in for the cookie login and records what the controller signed in
    public sealed class SignInSpy
    {
        public Mock<IAuthenticationService> Service { get; } = new();
        public int Count { get; private set; }
        public string? Scheme { get; private set; }
        public ClaimsPrincipal? Principal { get; private set; }
        public AuthenticationProperties? Properties { get; private set; }

        public SignInSpy()
        {
            Service.Setup(x => x.SignInAsync(
                    It.IsAny<HttpContext>(),
                    It.IsAny<string>(),
                    It.IsAny<ClaimsPrincipal>(),
                    It.IsAny<AuthenticationProperties>()))
                .Callback<HttpContext, string, ClaimsPrincipal, AuthenticationProperties?>(
                    (_, scheme, principal, properties) =>
                    {
                        Count++;
                        Scheme = scheme;
                        Principal = principal;
                        Properties = properties;
                    })
                .Returns(Task.CompletedTask);
        }

        public AccountController NewController(TestDb db) =>
            TcHelpers.CreateAccountController(db, Service);
    }

    public static class TcLoginHelpers
    {
        // A user with a real password hash and the given roles
        public static User AddAccount(TestDb db, string name, string password, params string[] roles)
        {
            var user = db.AddUser(name);   // email becomes name@test.com
            user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
            db.Context.SaveChanges();

            foreach (var role in roles)
                TcHelpers.GiveRole(db, user, role);

            return user;
        }
    }
}