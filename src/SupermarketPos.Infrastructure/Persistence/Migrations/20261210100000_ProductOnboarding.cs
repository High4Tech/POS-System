using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace SupermarketPos.Infrastructure.Persistence.Migrations;

[DbContext(typeof(PosDbContext))]
[Migration("20261210100000_ProductOnboarding")]
public sealed class ProductOnboarding:Migration
{
    protected override void Up(MigrationBuilder m)
    {
        m.AddColumn<string>("CatalogDetails","Products",type:"TEXT",nullable:false,defaultValue:"");
        m.AddColumn<Guid>("RegistrationId","Products",type:"TEXT",nullable:true);
        m.CreateIndex("IX_Products_RegistrationId","Products","RegistrationId",unique:true);
        m.AddColumn<string>("DefaultVatRate","Categories",type:"TEXT",nullable:true);
        m.AddColumn<string>("DefaultMinimumStock","Categories",type:"TEXT",nullable:true);
        m.AddColumn<bool>("DefaultTrackExpiry","Categories",type:"INTEGER",nullable:true);
        m.AddColumn<bool>("DefaultTrackSerial","Categories",type:"INTEGER",nullable:true);
        m.DropIndex("IX_Products_CatalogKey","Products");
        m.CreateIndex("IX_Products_CatalogKey_Name_Model","Products",new[]{"CatalogKey","Name","Model"},unique:true,filter:"\"CatalogKey\" <> ''");
        m.CreateTable("ProductBarcodes",columns:t=>new
        {
            Id=t.Column<int>(type:"INTEGER",nullable:false).Annotation("Sqlite:Autoincrement",true),
            ProductId=t.Column<int>(type:"INTEGER",nullable:false),
            Code=t.Column<string>(type:"TEXT",maxLength:512,nullable:false),
            Unit=t.Column<string>(type:"TEXT",maxLength:24,nullable:false)
        },constraints:t=>{t.PrimaryKey("PK_ProductBarcodes",r=>r.Id);t.ForeignKey("FK_ProductBarcodes_Products_ProductId",r=>r.ProductId,"Products","Id",onDelete:ReferentialAction.Cascade);});
        m.CreateIndex("IX_ProductBarcodes_Code","ProductBarcodes","Code",unique:true);
        m.CreateIndex("IX_ProductBarcodes_ProductId","ProductBarcodes","ProductId");
        // Cross-column conflicts must also fail for concurrent import/receiving writers.
        foreach(var operation in new[]{"INSERT","UPDATE"})
        {
            m.Sql($"""
                CREATE TRIGGER ProductBarcodes_Conflict_{operation} BEFORE {operation} ON ProductBarcodes
                WHEN EXISTS(SELECT 1 FROM Products p WHERE p.Id<>NEW.ProductId AND (p.Barcode=NEW.Code OR p.PackageBarcode=NEW.Code))
                BEGIN SELECT RAISE(ABORT,'Scanner_DuplicateBarcode'); END;
                """);
            m.Sql($"""
                CREATE TRIGGER Products_AliasConflict_{operation} BEFORE {operation} ON Products
                WHEN EXISTS(SELECT 1 FROM ProductBarcodes b WHERE b.ProductId<>NEW.Id AND (b.Code=NEW.Barcode OR b.Code=NEW.PackageBarcode))
                BEGIN SELECT RAISE(ABORT,'Scanner_DuplicateBarcode'); END;
                """);
        }
    }
    protected override void Down(MigrationBuilder m)
    {
        foreach(var operation in new[]{"INSERT","UPDATE"})m.Sql($"DROP TRIGGER IF EXISTS Products_AliasConflict_{operation}");
        m.DropTable("ProductBarcodes");
        m.DropIndex("IX_Products_CatalogKey_Name_Model","Products");
        // Rollback fails rather than erasing variants if the old uniqueness rule no longer holds.
        m.CreateIndex("IX_Products_CatalogKey","Products","CatalogKey",unique:true,filter:"\"CatalogKey\" <> ''");
        m.DropColumn("CatalogDetails","Products");
        m.DropIndex("IX_Products_RegistrationId","Products");m.DropColumn("RegistrationId","Products");
        foreach(var name in new[]{"DefaultVatRate","DefaultMinimumStock","DefaultTrackExpiry","DefaultTrackSerial"})m.DropColumn(name,"Categories");
    }
}
