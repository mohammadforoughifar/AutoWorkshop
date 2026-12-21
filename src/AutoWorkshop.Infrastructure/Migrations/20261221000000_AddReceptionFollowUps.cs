using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

public partial class AddReceptionFollowUps : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "Type", table: "Receptions", type: "int", nullable: false, defaultValue: 0);
        migrationBuilder.AddColumn<int>(
            name: "RelatedReceptionId", table: "Receptions", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(
            name: "ComebackReason", table: "Receptions", type: "int", nullable: true);
        migrationBuilder.AddColumn<string>(
            name: "ComebackDescription", table: "Receptions", type: "nvarchar(max)", nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_Receptions_RelatedReceptionId", table: "Receptions", column: "RelatedReceptionId");
        migrationBuilder.AddForeignKey(
            name: "FK_Receptions_Receptions_RelatedReceptionId", table: "Receptions", column: "RelatedReceptionId",
            principalTable: "Receptions", principalColumn: "Id", onDelete: ReferentialAction.NoAction);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(name: "FK_Receptions_Receptions_RelatedReceptionId", table: "Receptions");
        migrationBuilder.DropIndex(name: "IX_Receptions_RelatedReceptionId", table: "Receptions");
        migrationBuilder.DropColumn(name: "Type", table: "Receptions");
        migrationBuilder.DropColumn(name: "RelatedReceptionId", table: "Receptions");
        migrationBuilder.DropColumn(name: "ComebackReason", table: "Receptions");
        migrationBuilder.DropColumn(name: "ComebackDescription", table: "Receptions");
    }
}
