
using System.Linq;
using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using OrgManagement.Controllers;
using Xunit;

namespace OrgManagement.Tests
{
    public class ActivitiesControllerTests
    {
        // TC08: Admin Access
        [Fact]
        public void TC08_AdminAccess_RequiresAdminRole()
        {
            // Arrange
            var authorizeAttribute =
                typeof(AdminController)
                .GetCustomAttribute<AuthorizeAttribute>();

            // Act and Assert
            Assert.NotNull(authorizeAttribute);
            Assert.Equal("Admin", authorizeAttribute.Roles);
        }

        // TC09: Create Activity
        [Fact]
        public void TC09_CreateActivity_RequiresOrganizationAdminRole()
        {
            // Arrange
            var createMethods = typeof(ActivitiesController)
                .GetMethods()
                .Where(method => method.Name == "Create")
                .ToList();

            // Assert
            Assert.Equal(2, createMethods.Count);

            foreach (var method in createMethods)
            {
                var authorizeAttribute =
                    method.GetCustomAttribute<AuthorizeAttribute>();

                Assert.NotNull(authorizeAttribute);

                Assert.Equal(
                    "OrganizationAdmin",
                    authorizeAttribute.Roles
                );
            }
        }
    }
}
