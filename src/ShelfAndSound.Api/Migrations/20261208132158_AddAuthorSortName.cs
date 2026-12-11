using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShelfAndSound.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAuthorSortName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AuthorSortName",
                table: "Books",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AuthorSortName",
                table: "Books");
        }
    }
}
