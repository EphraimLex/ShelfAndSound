using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShelfAndSound.Api.Migrations
{
    /// <inheritdoc />
    public partial class RemoveBookSeedKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Books_SeedKey",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "SeedKey",
                table: "Books");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "SeedKey",
                table: "Books",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Books_SeedKey",
                table: "Books",
                column: "SeedKey",
                unique: true,
                filter: "[SeedKey] IS NOT NULL");
        }
    }
}
