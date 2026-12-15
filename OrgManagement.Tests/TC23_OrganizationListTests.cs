using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrgManagement.Controllers;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-23: Access organization tab - display the list of organizations
    public class Tc23_OrganizationListTests
    {
        [Fact]
        public async Task TC23_Index_ReturnsTheOrganizationListPage()
        {
            using var db = new TestDb();
            var controller = TcOrganizationHelpers.CreateController(db);

            var result = await controller.Index(null);

            Assert.IsType<ViewResult>(result);
        }

        [Fact]
        public async Task TC23_Index_ListsEveryOrganization()
        {
            using var db = new TestDb();
            TcOrganizationHelpers.AddOrganization(db, "Computer Society", "CS", "Technology");
            TcOrganizationHelpers.AddOrganization(db, "Arts Guild", "AG", "Culture");
            TcOrganizationHelpers.AddOrganization(db, "Chess Club");
            var controller = TcOrganizationHelpers.CreateController(db);

            var list = TcOrganizationHelpers.ListFrom(await controller.Index(null));

            Assert.Equal(3, list.Count);
            Assert.Contains(list, o => o.OrganizationName == "Computer Society");
            Assert.Contains(list, o => o.OrganizationName == "Arts Guild");
            Assert.Contains(list, o => o.OrganizationName == "Chess Club");
        }

        [Fact]
        public async Task TC23_Index_IsSortedByName()
        {
            using var db = new TestDb();
            TcOrganizationHelpers.AddOrganization(db, "Zeta Club");
            TcOrganizationHelpers.AddOrganization(db, "Alpha Club");
            TcOrganizationHelpers.AddOrganization(db, "Mu Club");
            var controller = TcOrganizationHelpers.CreateController(db);

            var list = TcOrganizationHelpers.ListFrom(await controller.Index(null));

            Assert.Equal(new[] { "Alpha Club", "Mu Club", "Zeta Club" },
                list.Select(o => o.OrganizationName));
        }

        [Fact]
        public async Task TC23_Index_WithNoOrganizations_ReturnsAnEmptyList()
        {
            using var db = new TestDb();
            var controller = TcOrganizationHelpers.CreateController(db);

            var list = TcOrganizationHelpers.ListFrom(await controller.Index(null));

            Assert.Empty(list);
        }

        [Fact]
        public async Task TC23_Index_WithoutASearch_LeavesTheSearchBoxEmpty()
        {
            using var db = new TestDb();
            var controller = TcOrganizationHelpers.CreateController(db);

            await controller.Index(null);

            Assert.Null((string?)controller.ViewBag.CurrentSearch);
        }

        [Fact]
        public void TC23_OrganizationsPage_IsOpenToEveryone()
        {
            Assert.Null(typeof(OrganizationsController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.Null(typeof(OrganizationsController).GetMethod("Index")!.GetCustomAttribute<AuthorizeAttribute>());
        }
    }
}