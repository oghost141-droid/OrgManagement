using Microsoft.AspNetCore.Mvc;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-35: Display newly added organizations - all new records appear
    public class Tc35_NewOrganizationsTests
    {
        private static async Task<List<Organization>> OpenList(TestDb db, string? search = null)
        {
            var controller = TcOrganizationHelpers.CreateController(db);
            return TcOrganizationHelpers.ListFrom(await controller.Index(search));
        }

        [Fact]
        public async Task TC35_ANewlyAddedOrganization_AppearsInTheList()
        {
            using var db = new TestDb();
            TcOrganizationHelpers.AddOrganization(db, "Computer Society");
            TcOrganizationHelpers.AddOrganization(db, "Arts Guild");
            Assert.Equal(2, (await OpenList(db)).Count);   // before

            TcOrganizationHelpers.AddOrganization(db, "Photography Society");   // newly added

            var after = await OpenList(db);
            Assert.Equal(3, after.Count);
            Assert.Contains(after, o => o.OrganizationName == "Photography Society");
        }

        [Fact]
        public async Task TC35_EveryNewlyAddedOrganization_Appears()
        {
            using var db = new TestDb();
            var added = new[] { "Debate Team", "Film Circle", "Robotics Club" };
            foreach (var name in added)
                TcOrganizationHelpers.AddOrganization(db, name);

            var names = (await OpenList(db)).Select(o => o.OrganizationName).ToList();

            Assert.Equal(added.Length, names.Count);
            Assert.All(added, name => Assert.Contains(name, names));
        }

        [Fact]
        public async Task TC35_ANewOrganization_AppearsInItsAlphabeticalPlace()
        {
            using var db = new TestDb();
            TcOrganizationHelpers.AddOrganization(db, "Alpha Club");
            TcOrganizationHelpers.AddOrganization(db, "Gamma Club");

            TcOrganizationHelpers.AddOrganization(db, "Beta Club");

            var names = (await OpenList(db)).Select(o => o.OrganizationName);
            Assert.Equal(new[] { "Alpha Club", "Beta Club", "Gamma Club" }, names);
        }

        [Fact]
        public async Task TC35_ANewOrganizationWithOnlyAName_IsStillDisplayed()
        {
            using var db = new TestDb();
            TcOrganizationHelpers.AddOrganization(db, "Bare Organization");   // no acronym, category, description, logo

            var only = Assert.Single(await OpenList(db));

            Assert.Equal("Bare Organization", only.OrganizationName);
            Assert.Null(only.Acronym);
            Assert.Null(only.Category);
        }

        [Fact]
        public async Task TC35_ANewOrganization_CanBeFoundBySearch()
        {
            using var db = new TestDb();
            TcOrganizationHelpers.AddOrganization(db, "Computer Society");
            TcOrganizationHelpers.AddOrganization(db, "Photography Society", "PS", "Arts");

            var found = await OpenList(db, "Photography");

            Assert.Equal("Photography Society", Assert.Single(found).OrganizationName);
        }

        [Fact]
        public async Task TC35_ANewOrganization_HasADetailsPage_WithNoActivitiesYet()
        {
            using var db = new TestDb();
            var created = TcOrganizationHelpers.AddOrganization(db, "Photography Society", "PS", "Arts");
            var controller = TcOrganizationHelpers.CreateController(db);

            var view = Assert.IsType<ViewResult>(await controller.Details(created.OrganizationID));
            var model = Assert.IsType<Organization>(view.Model);

            Assert.Equal("Photography Society", model.OrganizationName);
            Assert.Empty(model.Activities);
        }
    }
}