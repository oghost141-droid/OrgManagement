using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrgManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityPosterUpload : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "PosterContentType",
                table: "Activities",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "PosterImage",
                table: "Activities",
                type: "varbinary(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PosterContentType",
                table: "Activities");

            migrationBuilder.DropColumn(
                name: "PosterImage",
                table: "Activities");
        }
    }
}
