using AutoWorkshop.Infrastructure;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoWorkshop.Infrastructure.Migrations;

[DbContext(typeof(WorkshopDbContext))]
[Migration("20261227000000_AddTotallInvLineAttributeValues")]
public sealed class AddTotallInvLineAttributeValues : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AddColumn<string>(
            name: "AttributeValuesJson",
            table: "TotallInvDocLines",
            type: "nvarchar(max)",
            nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(
            name: "AttributeValuesJson",
            table: "TotallInvDocLines");
}
