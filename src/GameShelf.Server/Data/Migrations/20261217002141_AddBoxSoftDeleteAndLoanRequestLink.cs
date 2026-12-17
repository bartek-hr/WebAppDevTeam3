using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameShelf.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBoxSoftDeleteAndLoanRequestLink : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LoanRequestId",
                table: "Loans",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsRemoved",
                table: "Boxes",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "IX_Loans_LoanRequestId",
                table: "Loans",
                column: "LoanRequestId",
                unique: true,
                filter: "[LoanRequestId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Loans_LoanRequests_LoanRequestId",
                table: "Loans",
                column: "LoanRequestId",
                principalTable: "LoanRequests",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Loans_LoanRequests_LoanRequestId",
                table: "Loans");

            migrationBuilder.DropIndex(
                name: "IX_Loans_LoanRequestId",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "LoanRequestId",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "IsRemoved",
                table: "Boxes");
        }
    }
}
