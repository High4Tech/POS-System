using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SupermarketPos.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PosDbContext))]
[Migration("20261129150000_RetailRecoveryQuestion")]
public sealed class RetailRecoveryQuestion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>("RecoveryQuestion", "BusinessConfigurations", type: "TEXT", nullable: true);
        migrationBuilder.AddColumn<string>("RecoveryAnswerHash", "BusinessConfigurations", type: "TEXT", nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn("RecoveryQuestion", "BusinessConfigurations");
        migrationBuilder.DropColumn("RecoveryAnswerHash", "BusinessConfigurations");
    }
}
