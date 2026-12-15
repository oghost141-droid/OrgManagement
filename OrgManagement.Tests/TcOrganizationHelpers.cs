using Microsoft.AspNetCore.Mvc;
using OrgManagement.Controllers;
using OrgManagement.Models;
using Xunit;

namespace OrgManagement.Tests
{
    public static class TcOrganizationHelpers
    {
        public static Organization AddOrganization(
            TestDb db, string name, string? acronym = null, string? category = null,
            string? description = null, string? logoUrl = null)
        {
            var organization = new Organization
            {
                OrganizationName = name,
                Acronym = acronym,
                Category = category,
                Description = description,
                LogoURL = logoUrl
            };
            db.Context.Organizations.Add(organization);
            db.Context.SaveChanges();
            return organization;
        }

        // An activity hosted by the organization (approved by default)
        public static Activity AddActivityFor(
            TestDb db, Organization organization, int creatorId,
            int approvalStatusId = 2, DateTime? date = null)
        {
            var activity = db.AddActivity(creatorId, approvalStatusId: approvalStatusId, date: date);
            activity.OrganizationID = organization.OrganizationID;
            db.Context.SaveChanges();
            return activity;
        }

        public static OrganizationsController CreateController(TestDb db) => new(db.Context);

        public static List<Organization> ListFrom(IActionResult result)
        {
            var view = Assert.IsType<ViewResult>(result);
            return Assert.IsAssignableFrom<IEnumerable<Organization>>(view.Model).ToList();
        }
    }
}