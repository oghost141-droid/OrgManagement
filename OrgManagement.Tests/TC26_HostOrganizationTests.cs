using Microsoft.AspNetCore.Mvc;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    // TC-26: Display host organization
    // The host organization is shown under each activity
    public class Tc26_HostOrganizationTests
    {
        private static Organization AddOrganization(TestDb db, string name, string? acronym = null)
        {
            var organization = new Organization { OrganizationName = name, Acronym = acronym };
            db.Context.Organizations.Add(organization);
            db.Context.SaveChanges();
            return organization;
        }

        private static Activity AddHostedActivity(TestDb db, int creatorId, Organization? host)
        {
            var activity = db.AddActivity(creatorId);   // approved and upcoming
            activity.OrganizationID = host?.OrganizationID;
            db.Context.SaveChanges();
            return activity;
        }

        [Fact]
        public async Task TC26_Index_LoadsTheHostOrganizationOfEachActivity()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var cs = AddOrganization(db, "Computer Society", "CS");
            var arts = AddOrganization(db, "Arts Guild", "AG");
            var first = AddHostedActivity(db, creator.UserID, cs);
            var second = AddHostedActivity(db, creator.UserID, arts);
            db.Context.ChangeTracker.Clear();   // so nothing is "already loaded" by accident

            var controller = ControllerFactory.Create(db.Context);   // anonymous visitor
            var view = Assert.IsType<ViewResult>(await controller.Index(null));
            var model = Assert.IsAssignableFrom<IEnumerable<Activity>>(view.Model).ToList();

            Assert.Equal("Computer Society", model.Single(a => a.ActivityID == first.ActivityID).Organization?.OrganizationName);
            Assert.Equal("Arts Guild", model.Single(a => a.ActivityID == second.ActivityID).Organization?.OrganizationName);
        }

        [Fact]
        public async Task TC26_Index_ActivityWithoutAHost_IsStillListed()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            AddHostedActivity(db, creator.UserID, host: null);
            db.Context.ChangeTracker.Clear();

            var controller = ControllerFactory.Create(db.Context);
            var view = Assert.IsType<ViewResult>(await controller.Index(null));
            var model = Assert.IsAssignableFrom<IEnumerable<Activity>>(view.Model).ToList();

            var only = Assert.Single(model);
            Assert.Null(only.Organization);
        }

        [Fact]
        public async Task TC26_Details_LoadsTheHostOrganization()
        {
            using var db = new TestDb();
            var creator = db.AddUser("creator");
            var cs = AddOrganization(db, "Computer Society", "CS");
            var activity = AddHostedActivity(db, creator.UserID, cs);
            db.Context.ChangeTracker.Clear();

            var controller = ControllerFactory.Create(db.Context);
            var view = Assert.IsType<ViewResult>(await controller.Details(activity.ActivityID));
            var model = Assert.IsType<Activity>(view.Model);

            Assert.Equal("Computer Society", model.Organization?.OrganizationName);
        }
    }
}