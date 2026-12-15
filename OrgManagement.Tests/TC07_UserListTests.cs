using Microsoft.AspNetCore.Mvc;
using OrgManagement.ViewModels;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-07: Access user list
    public class Tc07_UserListTests
    {
        private static List<RegisteredUserViewModel> GetUsers(IActionResult result)
        {
            var view = Assert.IsType<ViewResult>(result);
            return Assert.IsAssignableFrom<IEnumerable<RegisteredUserViewModel>>(view.Model).ToList();
        }

        [Fact]
        public async Task TC07_UserList_ShowsEveryRegisteredUser_WithNameAndEmail()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            TcHelpers.AddUserWithRole(db, "alice", "Volunteer");
            TcHelpers.AddUserWithRole(db, "bob", "OrganizationAdmin");

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var users = GetUsers(await controller.Users());

            Assert.Equal(3, users.Count);

            var alice = Assert.Single(users, u => u.UserName == "alice");
            Assert.Equal("alice@test.com", alice.Email);
            var bob = Assert.Single(users, u => u.UserName == "bob");
            Assert.Equal("bob@test.com", bob.Email);
        }

        [Fact]
        public async Task TC07_UserList_ShowsEachUsersRole()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            TcHelpers.AddUserWithRole(db, "alice", "Volunteer");
            TcHelpers.AddUserWithRole(db, "bob", "OrganizationAdmin");

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var users = GetUsers(await controller.Users());

            Assert.Equal("Admin", Assert.Single(users.Single(u => u.UserName == "admin").Roles));
            Assert.Equal("Volunteer", Assert.Single(users.Single(u => u.UserName == "alice").Roles));
            Assert.Equal("OrganizationAdmin", Assert.Single(users.Single(u => u.UserName == "bob").Roles));
        }

        [Fact]
        public async Task TC07_UserList_ShowsAllRoles_OfAUserWithMoreThanOne()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            var carol = db.AddUser("carol");
            TcHelpers.GiveRole(db, carol, "Volunteer");
            TcHelpers.GiveRole(db, carol, "OrganizationAdmin");

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var users = GetUsers(await controller.Users());

            var roles = users.Single(u => u.UserName == "carol").Roles;
            Assert.Equal(2, roles.Count);
            Assert.Contains("Volunteer", roles);
            Assert.Contains("OrganizationAdmin", roles);
        }

        [Fact]
        public async Task TC07_UserList_ShowsAUserWithNoRole_WithAnEmptyRoleList()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            db.AddUser("norole");

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var users = GetUsers(await controller.Users());

            Assert.Empty(users.Single(u => u.UserName == "norole").Roles);
        }

        [Fact]
        public async Task TC07_UserList_IsOrderedByUserId()
        {
            using var db = new TestDb();
            var admin = TcHelpers.AddUserWithRole(db, "admin", "Admin");
            TcHelpers.AddUserWithRole(db, "alice", "Volunteer");
            TcHelpers.AddUserWithRole(db, "bob", "Volunteer");

            var controller = TcHelpers.CreateAdminController(db, admin.UserID, "Admin");
            var users = GetUsers(await controller.Users());

            Assert.Equal(users.OrderBy(u => u.UserID).Select(u => u.UserID),
                         users.Select(u => u.UserID));
        }
    }
}