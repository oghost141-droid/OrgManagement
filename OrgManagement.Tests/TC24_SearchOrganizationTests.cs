using Xunit;

namespace OrgManagement.Tests
{
    // TC-24: Search organization by name or category - display matching organizations
    public class Tc24_SearchOrganizationTests
    {
        private static void SeedSample(TestDb db)
        {
            TcOrganizationHelpers.AddOrganization(db, "Computer Society", "CS", "Technology");
            TcOrganizationHelpers.AddOrganization(db, "Arts Guild", "AG", "Culture");
            TcOrganizationHelpers.AddOrganization(db, "Red Cross Youth", category: "Community Service");
            TcOrganizationHelpers.AddOrganization(db, "Chess Club");   // no acronym, no category
        }

        private static async Task<List<string>> NamesFoundBy(TestDb db, string? term)
        {
            var controller = TcOrganizationHelpers.CreateController(db);
            var result = await controller.Index(term);
            return TcOrganizationHelpers.ListFrom(result).Select(o => o.OrganizationName).ToList();
        }

        // ---- Matching by name ----

        [Theory]
        [InlineData("Computer", "Computer Society")]
        [InlineData("Society", "Computer Society")]
        [InlineData("Club", "Chess Club")]
        public async Task TC24_Search_ByName_FindsTheOrganization(string term, string expected)
        {
            using var db = new TestDb();
            SeedSample(db);

            Assert.Equal(new[] { expected }, await NamesFoundBy(db, term));
        }

        // ---- Matching by acronym ----

        [Theory]
        [InlineData("CS", "Computer Society")]
        [InlineData("AG", "Arts Guild")]
        public async Task TC24_Search_ByAcronym_FindsTheOrganization(string term, string expected)
        {
            using var db = new TestDb();
            SeedSample(db);

            Assert.Equal(new[] { expected }, await NamesFoundBy(db, term));
        }

        // ---- Matching by category ----

        [Theory]
        [InlineData("Tech", "Computer Society")]
        [InlineData("Culture", "Arts Guild")]
        public async Task TC24_Search_ByCategory_FindsTheOrganization(string term, string expected)
        {
            using var db = new TestDb();
            SeedSample(db);

            Assert.Equal(new[] { expected }, await NamesFoundBy(db, term));
        }

        [Fact]
        public async Task TC24_Search_MatchingSeveralFields_ReturnsEveryMatch_SortedByName()
        {
            using var db = new TestDb();
            SeedSample(db);

            // "Com" is in the name "Computer Society" and the category "Community Service"
            var names = await NamesFoundBy(db, "Com");

            Assert.Equal(new[] { "Computer Society", "Red Cross Youth" }, names);
        }

        // ---- Nothing matches / no search ----

        [Fact]
        public async Task TC24_Search_WithNoMatch_ReturnsAnEmptyList()
        {
            using var db = new TestDb();
            SeedSample(db);

            Assert.Empty(await NamesFoundBy(db, "Zzzz"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public async Task TC24_Search_WithAnEmptySearch_ReturnsEveryOrganization(string? term)
        {
            using var db = new TestDb();
            SeedSample(db);

            Assert.Equal(4, (await NamesFoundBy(db, term)).Count);
        }

        // ---- The search box ----

        [Fact]
        public async Task TC24_Search_IgnoresSpacesAroundTheSearchText_AndKeepsItInTheBox()
        {
            using var db = new TestDb();
            SeedSample(db);
            var controller = TcOrganizationHelpers.CreateController(db);

            var list = TcOrganizationHelpers.ListFrom(await controller.Index("  Computer  "));

            Assert.Equal("Computer Society", Assert.Single(list).OrganizationName);
            Assert.Equal("Computer", (string?)controller.ViewBag.CurrentSearch);
        }
    }
}