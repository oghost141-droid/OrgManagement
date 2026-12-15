using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-25: View organization details - display organization information
    public class Tc25_OrganizationDetailsTests
    {
        private static Organization AddFullOrganization(TestDb db) =>
            TcOrganizationHelpers.AddOrganization(db,
                name: "Computer Society",
                acronym: "CS",
                category: "Technology",
                description: "Promotes computing and technology.",
                logoUrl: "https://example.com/cs.png");

        private static async Task<Organization> OpenDetails(TestDb db, int id)
        {
            var controller = TcOrganizationHelpers.CreateController(db);
            var view = Assert.IsType<ViewResult>(await controller.Details(id));
            return Assert.IsType<Organization>(view.Model);
        }

        // ---- The organization's information ----

        [Fact]
        public async Task TC25_Details_ShowsTheOrganizationInformation()
        {
            using var db = new TestDb();
            var organization = AddFullOrganization(db);

            var model = await OpenDetails(db, organization.OrganizationID);

            Assert.Equal("Computer Society", model.OrganizationName);
            Assert.Equal("CS", model.Acronym);
            Assert.Equal("Technology", model.Category);
            Assert.Equal("Promotes computing and technology.", model.Description);
            Assert.Equal("https://example.com/cs.png", model.LogoURL);
        }

        [Fact]
        public async Task TC25_Details_OnlyShowsTheChosenOrganization()
        {
            using var db = new TestDb();
            var chosen = AddFullOrganization(db);
            TcOrganizationHelpers.AddOrganization(db, "Arts Guild", "AG", "Culture");

            var model = await OpenDetails(db, chosen.OrganizationID);

            Assert.Equal(chosen.OrganizationID, model.OrganizationID);
            Assert.Equal("Computer Society", model.OrganizationName);
        }

        [Theory]
        [InlineData(9999)]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task TC25_Details_UnknownOrganization_IsNotFound(int id)
        {
            using var db = new TestDb();
            AddFullOrganization(db);
            var controller = TcOrganizationHelpers.CreateController(db);

            Assert.IsType<NotFoundResult>(await controller.Details(id));
        }

        // ---- Its activities ----

        [Fact]
        public async Task TC25_Details_ListsOnlyTheApprovedActivitiesOfThisOrganization()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var organization = AddFullOrganization(db);
            var other = TcOrganizationHelpers.AddOrganization(db, "Arts Guild");

            var approved = TcOrganizationHelpers.AddActivityFor(db, organization, creator.UserID, approvalStatusId: 2);
            TcOrganizationHelpers.AddActivityFor(db, organization, creator.UserID, approvalStatusId: 1);   // pending
            TcOrganizationHelpers.AddActivityFor(db, organization, creator.UserID, approvalStatusId: 3);   // rejected
            TcOrganizationHelpers.AddActivityFor(db, other, creator.UserID, approvalStatusId: 2);          // someone else's

            var model = await OpenDetails(db, organization.OrganizationID);

            Assert.Equal(approved.ActivityID, Assert.Single(model.Activities).ActivityID);
        }

        [Fact]
        public async Task TC25_Details_ListsActivitiesByDate_EarliestFirst()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var organization = AddFullOrganization(db);
            var later = TcOrganizationHelpers.AddActivityFor(db, organization, creator.UserID, date: DateTime.Now.AddDays(20));
            var sooner = TcOrganizationHelpers.AddActivityFor(db, organization, creator.UserID, date: DateTime.Now.AddDays(3));

            var model = await OpenDetails(db, organization.OrganizationID);

            Assert.Equal(new[] { sooner.ActivityID, later.ActivityID },
                model.Activities.Select(a => a.ActivityID));
        }

        [Fact]
        public async Task TC25_Details_LoadsTheStatusOfEachActivity()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var organization = AddFullOrganization(db);
            TcOrganizationHelpers.AddActivityFor(db, organization, creator.UserID);

            var model = await OpenDetails(db, organization.OrganizationID);

            Assert.All(model.Activities, a =>
            {
                Assert.NotNull(a.EventStatus);
                Assert.NotNull(a.ApprovalStatus);
            });
        }

        [Fact]
        public async Task TC25_Details_OrganizationWithoutActivities_ShowsAnEmptyList()
        {
            using var db = new TestDb();
            var organization = AddFullOrganization(db);

            var model = await OpenDetails(db, organization.OrganizationID);

            Assert.Empty(model.Activities);
        }

        [Fact]
        public void TC25_Details_IsOpenToEveryone()
        {
            Assert.Null(typeof(OrganizationsController).GetCustomAttribute<AuthorizeAttribute>());
            Assert.Null(typeof(OrganizationsController).GetMethod("Details")!.GetCustomAttribute<AuthorizeAttribute>());
        }
    }
}