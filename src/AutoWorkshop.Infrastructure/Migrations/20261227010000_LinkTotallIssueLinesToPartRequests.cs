using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

[DbContext(typeof(WorkshopDbContext))]
[Migration("20261227010000_LinkTotallIssueLinesToPartRequests")]
public sealed class LinkTotallIssueLinesToPartRequests : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "PartRequestId",
            table: "TotallInvDocLines",
            type: "int",
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "IX_TotallInvDocLines_PartRequestId",
            table: "TotallInvDocLines",
            column: "PartRequestId");

        migrationBuilder.AddForeignKey(
            name: "FK_TotallInvDocLines_PartRequests_PartRequestId",
            table: "TotallInvDocLines",
            column: "PartRequestId",
            principalTable: "PartRequests",
            principalColumn: "Id");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey(
            name: "FK_TotallInvDocLines_PartRequests_PartRequestId",
            table: "TotallInvDocLines");

        migrationBuilder.DropIndex(
            name: "IX_TotallInvDocLines_PartRequestId",
            table: "TotallInvDocLines");

        migrationBuilder.DropColumn(
            name: "PartRequestId",
            table: "TotallInvDocLines");
    }
}
