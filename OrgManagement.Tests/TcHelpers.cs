using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using OrgManagement.Controllers;
using OrgManagement.Models;

namespace OrgManagement.Tests
{
    public static class TcHelpers
    {
        // Reuses a role that already exists (seeded by the DbContext) and creates it only if missing.
        public static Role EnsureRole(TestDb db, string roleName)
        {
            var role = db.Context.Roles.FirstOrDefault(r => r.RoleName == roleName);
            if (role == null)
            {
                role = new Role { RoleName = roleName };
                db.Context.Roles.Add(role);
                db.Context.SaveChanges();
            }
            return role;
        }

        public static void GiveRole(TestDb db, User user, string roleName)
        {
            var role = EnsureRole(db, roleName);
            bool alreadyHas = db.Context.UserRoles
                .Any(ur => ur.UserID == user.UserID && ur.RoleID == role.RoleID);

            if (!alreadyHas)
            {
                db.Context.UserRoles.Add(new UserRole { UserID = user.UserID, RoleID = role.RoleID });
                db.Context.SaveChanges();
            }
        }

        public static User AddUserWithRole(TestDb db, string name, string roleName)
        {
            var user = db.AddUser(name);   // email becomes name@test.com
            GiveRole(db, user, roleName);
            return user;
        }

        public static AccountController CreateAccountController(
            TestDb db, Mock<IAuthenticationService>? auth = null)
        {
            var services = new ServiceCollection();
            if (auth != null) services.AddSingleton(auth.Object);

            var httpContext = new DefaultHttpContext
            {
                RequestServices = services.BuildServiceProvider()
            };

            return new AccountController(db.Context, new PasswordHasher<User>())
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>()),
                Url = Mock.Of<IUrlHelper>()
            };
        }

        // userId = null means "no login claim"
        public static AdminController CreateAdminController(
            TestDb db, int? userId, params string[] roles)
        {
            var claims = new List<Claim>();
            if (userId != null)
                claims.Add(new Claim(ClaimTypes.NameIdentifier, userId.Value.ToString()));
            claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));

            var identity = new ClaimsIdentity(claims, "TestAuth");
            var httpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) };

            return new AdminController(db.Context)
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
                TempData = new TempDataDictionary(httpContext, Mock.Of<ITempDataProvider>())
            };
        }
    }
}