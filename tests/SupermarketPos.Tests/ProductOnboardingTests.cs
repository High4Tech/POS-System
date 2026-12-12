using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SupermarketPos.Application.Services;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Infrastructure.Persistence;

namespace SupermarketPos.Tests;

public sealed class ProductOnboardingTests
{
    [Fact]public void OpeningStockReferencesAreGeneratedWithoutPretendingToBeManufacturerLots()
    {
        var p=new Product("B","Opening",10,0,Unit.Piece,0,1);p.SetExpiryTracking(true);
        var date=new DateTime(2026,12,12);var expiry=DateOnly.FromDateTime(date.AddYears(1));
        var generated=p.RecordOpeningBatch(null,expiry,2,null,date);var scanned=p.RecordOpeningBatch("ACTUAL-LOT",expiry,3,null,date);
        Assert.True(generated.IsInternalReference);Assert.StartsWith("OPEN-",generated.Lot);Assert.Equal(20,generated.Lot.Length);
        Assert.False(scanned.IsInternalReference);Assert.Equal("ACTUAL-LOT",scanned.Lot);Assert.Equal(5,p.StockQuantity);
    }
    [Theory][InlineData("Panadol tablet 500mg","panadol",true)][InlineData("Paracetamol tablet","paracetmol",true)][InlineData("Samsung Galaxy A55 128GB","samsng galaxy",true)][InlineData("Panadol 500mg","amoxicillin",false)]
    public void SpellingSuggestionsNeverBecomeAutomaticIdentities(string name,string query,bool expected)=>Assert.Equal(expected,ProductSearch.Similar(name,query));

    [Fact]public async Task CatalogIdentityLookupDoesNotDependOnTheFirstSearchPage()
    {
        using var db=new TestDb();var catalog=new SupermarketPos.Infrastructure.Business.RetailReferenceCatalog(db.Context);
        var references=await catalog.SearchAsync("Samsung","model",10);Assert.NotEmpty(references);
        var found=await catalog.FindAsync(references[^1].Key);Assert.Equal(references[^1],found);
        Assert.Null(await catalog.FindAsync("model:999999999"));
        var misspelt=await catalog.SearchAsync("Samsng","model",10);Assert.NotEmpty(misspelt);
    }
    [Fact]public async Task AliasesResolveTheCorrectUnitAndDoNotReplaceOriginalCodes()
    {
        using var db=new TestDb();var category=new Category("Medicine");db.Context.Categories.Add(category);await db.Context.SaveChangesAsync();
        var product=new Product("PRIMARY","Medicine",10,0,Unit.Piece,100,category.Id);
        product.ConfigurePackaging("pack",20,"PACK",null,180,null);product.ConfigureMedicineUnits("tablet",10,95);
        product.AssociateBarcode("UNIT-ALTERNATE","tablet");product.AssociateBarcode("STRIP-ALTERNATE","strip");product.AssociateBarcode("PACK-ALTERNATE","pack");product.SetDefaultSellingUnit("strip");
        db.Context.Products.Add(product);await db.Context.SaveChangesAsync();
        var lookup=new RegisterBarcodeLookup(new ProductRepository(db.Context),new BarcodeService());
        var strip=await lookup.FindAsync("STRIP-ALTERNATE");Assert.Equal(10,strip!.Quantity);Assert.Equal("strip",strip.SellingUnit);Assert.False(strip.Packaged);
        var pack=await lookup.FindAsync("PACK-ALTERNATE");Assert.Equal(20,pack!.Quantity);Assert.True(pack.Packaged);
        Assert.Equal(product.Id,(await lookup.FindAsync("PRIMARY"))!.Product.Id);Assert.Equal(1,(await lookup.FindAsync("PRIMARY"))!.Quantity);Assert.Equal("tablet",(await lookup.FindAsync("PRIMARY"))!.SellingUnit);Assert.Equal(3,(await db.Context.Products.Include(p=>p.Barcodes).SingleAsync()).Barcodes.Count);
        Assert.Throws<DomainException>(()=>product.AssociateBarcode("PRIMARY","strip"));Assert.Throws<DomainException>(()=>product.AssociateBarcode("UNIT-ALTERNATE","strip"));
    }

    [Fact]public void DefaultsAreOptionalAndCannotEnableConflictingTracking()
    {
        var category=new Category("Accessories");category.ConfigureDefaults(.05m,false,true,3);
        Assert.Equal(.05m,category.DefaultVatRate);Assert.True(category.DefaultTrackSerial);
        Assert.Throws<DomainException>(()=>category.ConfigureDefaults(1.1m,null,null,null));
        Assert.Throws<DomainException>(()=>category.ConfigureDefaults(0,true,true,0));
        category.ConfigureDefaults(null,null,null,null);Assert.Null(category.DefaultVatRate);Assert.Null(category.DefaultTrackExpiry);
    }

    [Fact]public void PromotingAnAliasToPrimaryKeepsItsUnitConsistent()
    {
        var p=new Product("PRIMARY","Test",10,0,Unit.Piece,20,1);p.ConfigureMedicineUnits("tablet",10,90);p.AssociateBarcode("NEXT","tablet");
        p.SetBarcode("NEXT");
        p.ChangeBarcodeUnit("NEXT","tablet");Assert.Throws<DomainException>(()=>p.ChangeBarcodeUnit("NEXT","strip"));
    }

    [Fact]public async Task ExplicitAliasCorrectionsPersistWithoutChangingPrimaryCodeOrStock()
    {
        using var db=new TestDb();db.Context.Categories.Add(new Category("Medicine"));await db.Context.SaveChangesAsync();
        var p=new Product("PRIMARY","Test",10,0,Unit.Piece,20,1);p.ConfigureMedicineUnits("tablet",10,90);p.AssociateBarcode("CORRECT-ME","tablet");p.AssociateBarcode("REMOVE-ME","tablet");db.Context.Products.Add(p);await db.Context.SaveChangesAsync();
        p.ChangeBarcodeUnit("CORRECT-ME","strip");p.RemoveBarcode("REMOVE-ME");await db.Context.SaveChangesAsync();
        var lookup=new RegisterBarcodeLookup(new ProductRepository(db.Context),new BarcodeService());Assert.Equal(10,(await lookup.FindAsync("CORRECT-ME"))!.Quantity);Assert.Null(await lookup.FindAsync("REMOVE-ME"));Assert.Equal("PRIMARY",p.Barcode);Assert.Equal(20,p.StockQuantity);
    }

    [Fact]public async Task MigrationKeepsLegacyInventoryAndRejectsCrossProductCodeConflicts()
    {
        using var connection=new SqliteConnection("Data Source=:memory:");await connection.OpenAsync();
        await using var db=new PosDbContext(new DbContextOptionsBuilder<PosDbContext>().UseSqlite(connection).Options);
        await db.GetService<IMigrator>().MigrateAsync("20261119010000_AccountsAndDevices");
        await db.Database.ExecuteSqlRawAsync("""
            INSERT INTO Categories(Id,Name) VALUES(1,'Legacy');
            INSERT INTO Products(Id,Barcode,Name,UnitPrice,VatRate,Unit,StockQuantity,CategoryId,TrackSerial) VALUES(1,'ORIGINAL','Original','100','0.05',0,'3',1,0);
            """);
        await db.Database.MigrateAsync();Assert.False(db.Database.HasPendingModelChanges());
        var original=await db.Products.SingleAsync();Assert.Equal(3,original.StockQuantity);Assert.Equal(100,original.UnitPrice);Assert.Equal(.05m,original.VatRate);
        original.AssociateBarcode("SECOND-CODE","piece");await db.SaveChangesAsync();
        var other=new Product("SECOND-CODE","Other",20,0,Unit.Piece,0,1);db.Products.Add(other);
        await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
        Assert.Single(await db.Products.ToArrayAsync());Assert.Equal("ORIGINAL",(await db.Products.SingleAsync()).Barcode);
        other=new Product("OTHER","Other",20,0,Unit.Piece,0,1);other.AssociateBarcode("ORIGINAL","piece");db.Products.Add(other);
        await Assert.ThrowsAsync<DbUpdateException>(()=>db.SaveChangesAsync());db.ChangeTracker.Clear();
        Assert.Single(await db.Products.ToArrayAsync());
    }

    [Fact]public async Task RegisteredVariantsHaveIndependentStockAndStableRetryKeys()
    {
        using var db=new TestDb();db.Context.Categories.Add(new Category("Phones"));await db.Context.SaveChangesAsync();
        var id=Guid.NewGuid();var a=new Product("A","Phone blue",100,0,Unit.Piece,0,1);a.SetCatalogKey("model:1");a.SetRegistrationId(id);
        var b=new Product("B","Phone black",110,0,Unit.Piece,2,1);b.SetCatalogKey("model:1");b.SetCatalogDetails("{\"colour\":\"black\"}");db.Context.Products.AddRange(a,b);await db.Context.SaveChangesAsync();
        Assert.Equal(a.Id,(await new ProductRepository(db.Context).GetByRegistrationAsync(id))!.Id);Assert.Equal(2,b.StockQuantity);Assert.Equal(0,a.StockQuantity);
        Assert.Throws<DomainException>(()=>a.SetRegistrationId(Guid.NewGuid()));
    }
}
