using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ShelfAndSound.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLoanExtendedAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExtendedAt",
                table: "Loans",
                type: "datetimeoffset",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExtendedAt",
                table: "Loans");
        }
    }
}
