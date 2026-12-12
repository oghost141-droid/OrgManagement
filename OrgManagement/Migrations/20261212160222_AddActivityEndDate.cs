using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrgManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddActivityEndDate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ActivityEndDate",
                table: "Activities",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ActivityEndDate",
                table: "Activities");
        }
    }
}
