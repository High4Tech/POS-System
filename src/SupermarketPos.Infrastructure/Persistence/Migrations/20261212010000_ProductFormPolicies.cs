using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SupermarketPos.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PosDbContext))]
[Migration("20261212010000_ProductFormPolicies")]
public sealed class ProductFormPolicies:Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<int>("WarrantyDays","Products",type:"INTEGER",nullable:false,defaultValue:0);
        m.AddColumn<DateTime>("WarrantyFixedUntil","Products",type:"TEXT",nullable:true);
        m.AddColumn<bool>("IsInternalReference","InventoryBatches",type:"INTEGER",nullable:false,defaultValue:false);
    }
    protected override void Down(MigrationBuilder m)
    {
        m.DropColumn("WarrantyDays","Products");m.DropColumn("WarrantyFixedUntil","Products");m.DropColumn("IsInternalReference","InventoryBatches");
    }
}
