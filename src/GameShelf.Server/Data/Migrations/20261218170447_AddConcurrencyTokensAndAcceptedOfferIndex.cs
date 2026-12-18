using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameShelf.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddConcurrencyTokensAndAcceptedOfferIndex : Migration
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

            migrationBuilder.AddColumn<byte[]>(
                name: "RowVersion",
                table: "LoanRequests",
                type: "rowversion",
                rowVersion: true,
                nullable: false,
                defaultValue: new byte[0]);

            migrationBuilder.CreateIndex(
                name: "IX_Offers_WishlistItemId_Accepted",
                table: "Offers",
                column: "WishlistItemId",
                unique: true,
                filter: "[Status] = 'Accepted'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Offers_WishlistItemId_Accepted",
                table: "Offers");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "WishlistItems");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "Offers");

            migrationBuilder.DropColumn(
                name: "RowVersion",
                table: "LoanRequests");
        }
    }
}
