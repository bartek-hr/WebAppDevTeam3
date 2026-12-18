using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameShelf.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddBoxRemovalLoanRequestLinkAndRowVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "WishlistItems",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "Offers",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.AddColumn<int>(
                name: "LoanRequestId",
                table: "Loans",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "LoanRequests",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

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
                name: "RowVersion",
                table: "WishlistItems");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Offers");

            migrationBuilder.DropColumn(
                name: "LoanRequestId",
                table: "Loans");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "LoanRequests");

            migrationBuilder.DropColumn(
                name: "IsRemoved",
                table: "Boxes");
        }
    }
}
