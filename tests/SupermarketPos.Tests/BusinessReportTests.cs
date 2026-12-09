using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using SupermarketPos.Application.Services;
using SupermarketPos.Domain.Business;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Domain.Pricing;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Infrastructure.Documents;
using SupermarketPos.Infrastructure.Persistence;

namespace SupermarketPos.Tests;

public sealed class BusinessReportTests
{
    private static async Task<(AuthService Auth,User Owner,Product Product)> Prepare(TestDb fixture)
    {
        var db=fixture.Context;var hash=new BCryptPasswordHasher();var owner=new User("owner",hash.Hash("test-owner-123"),"Owner",UserRole.Admin);
        db.Users.Add(owner);db.Categories.Add(new("General"));db.Settings.Add(new("Current shop","","en",5,[0m]));await db.SaveChangesAsync();
        var p=new Product("STATEMENT","Saved product",10,0,Unit.Piece,5,1);db.Products.Add(p);await db.SaveChangesAsync();
        var auth=new AuthService(new UserRepository(db),hash);await auth.LoginAsync("owner","test-owner-123");return(auth,owner,p);
    }
    private static Sale Sale(Product p,User cashier,DateTime date)=>new(Guid.NewGuid().ToString(),cashier.Id,cashier.DisplayName,[new(p.Id,p.Barcode,p.Name,10,0,1,null,10)],10,10,0,new CashPayment(10,10),date);

    [Fact] public async Task PurchaseStatementKeepsReceivingPaymentSeparateFromLaterSettlement()
    {
        using var fixture=new TestDb();var (auth,owner,p)=await Prepare(fixture);var now=DateTime.Today;
        var purchase=new Purchase("Supplier","REF",now,owner.DisplayName,[new(p,1,4)],initialAmountPaid:1);purchase.RecordBalancePayment(3);fixture.Context.Purchases.Add(purchase);await fixture.Context.SaveChangesAsync();
        var report=await new BusinessReports(fixture.Context,auth).BuildAsync("Purchases",now,now.AddDays(1));
        Assert.Single(report.Rows);Assert.Equal(4,report.Totals[0].Amount);Assert.Equal(1,report.Totals[1].Amount);Assert.Equal(3,report.Totals[2].Amount);
        Assert.Empty((await new BusinessReports(fixture.Context,auth).BuildAsync("Purchases",now.AddDays(1),now.AddDays(2))).Rows);
    }
    [Fact] public async Task InventoryPreservesUnknownCostsAndRejectsCashierAccess()
    {
        using var fixture=new TestDb();var (auth,owner,p)=await Prepare(fixture);p.SetPurchaseCost(2);fixture.Context.Products.Add(new("UNKNOWN","Unknown cost",20,0,Unit.Piece,3,1));await fixture.Context.SaveChangesAsync();
        var reports=new BusinessReports(fixture.Context,auth);var report=await reports.BuildAsync("Inventory",DateTime.Today.AddYears(-1),DateTime.Today);
        Assert.Equal(10,report.Totals[0].Amount);Assert.Equal(1,report.Totals[1].Amount);Assert.Equal("3",report.Rows.Single(r=>r[0]=="Unknown cost")[4]);
        auth.Logout();fixture.Context.Users.Add(new("cashier",owner.PasswordHash,"Cashier",UserRole.Cashier));await fixture.Context.SaveChangesAsync();await auth.LoginAsync("cashier","test-owner-123");
        await Assert.ThrowsAsync<AuthException>(()=>reports.BuildAsync("Inventory",DateTime.Today,DateTime.Today.AddDays(1)));
    }
    [Fact] public async Task CashierReportIncludesReturnsForAnInvoiceBeforeTheSelectedPeriod()
    {
        using var fixture=new TestDb();var (auth,owner,p)=await Prepare(fixture);var old=Sale(p,owner,DateTime.Today.AddDays(-20));fixture.Context.Sales.Add(old);await fixture.Context.SaveChangesAsync();
        var returns=new ReturnsService(fixture.Context,new UnitOfWork(fixture.Context),auth);await returns.RecordAsync(old.Id,[new(old.Lines.Single().Id,1,false)],"Damaged",true,Guid.NewGuid());
        var report=await new BusinessReports(fixture.Context,auth).BuildAsync("Cashiers",DateTime.Today,DateTime.Today.AddDays(1));
        Assert.Single(report.Rows);Assert.Equal("0",report.Rows[0][1]);Assert.Equal(0,report.Totals[0].Amount);Assert.Equal(10,report.Totals[1].Amount);Assert.Equal(Money.Format(10),report.Rows[0][6]);
    }
    [Fact] public async Task InventoryUsesBatchAndDeviceCostsInsteadOfLaterProductPrices()
    {
        using var fixture=new TestDb();var (auth,owner,p)=await Prepare(fixture);p.SetPurchaseCost(0);
        var batch=new Product("BATCH-VALUE","Batch stock",10,0,Unit.Piece,0,1);batch.SetPurchaseCost(999);batch.SetExpiryTracking(true);batch.RecordBatch("LOT1",DateOnly.FromDateTime(DateTime.Today.AddYears(1)),3,null,DateTime.Now,purchaseCost:4);
        var device=new Product("DEVICE-VALUE","Device stock",20,0,Unit.Piece,2,1);device.SetSerialTracking(true,12);device.SetPurchaseCost(999);
        fixture.Context.Products.AddRange(batch,device);await fixture.Context.SaveChangesAsync();
        fixture.Context.SerializedUnits.AddRange(new(device.Id,UnitIdentifiers.Create("VALUE-1",null,null),null,DateTime.Now,7),new(device.Id,UnitIdentifiers.Create("VALUE-2",null,null),null,DateTime.Now));await fixture.Context.SaveChangesAsync();
        var report=await new BusinessReports(fixture.Context,auth).BuildAsync("Inventory",DateTime.Today,DateTime.Today.AddDays(1));
        Assert.Equal(19,report.Totals[0].Amount);Assert.Equal(1,report.Totals[1].Amount);Assert.Equal("1",report.Rows.Single(r=>r[0]=="Device stock")[4]);Assert.Equal(Money.Format(12),report.Rows.Single(r=>r[0]=="Batch stock")[3]);
    }
    [Fact] public async Task PostedReturnReceiptUsesOriginalHeaderAndImmutableAmounts()
    {
        using var fixture=new TestDb();var (auth,owner,p)=await Prepare(fixture);var sale=Sale(p,owner,DateTime.Today);sale.CaptureInvoiceProfile(JsonSerializer.Serialize(new BusinessProfile{StoreName="Original shop",InvoiceLanguage="ur"}));fixture.Context.Sales.Add(sale);await fixture.Context.SaveChangesAsync();
        var returns=new ReturnsService(fixture.Context,new UnitOfWork(fixture.Context),auth);var record=await returns.RecordAsync(sale.Id,[new(sale.Lines.Single().Id,1,false)],"Damaged",true,Guid.NewGuid());
        p.SetPrice(999);await fixture.Context.SaveChangesAsync();var report=await returns.ReceiptAsync(record.Id);
        Assert.Equal("Original shop",report.StoreName);Assert.Equal("ur",report.Language);Assert.Equal(10,report.Totals[0].Amount);Assert.Equal(10,record.CashRefund);Assert.Equal(report.Headers.Length,report.Rows.Single().Length);
        QuestPDF.Settings.License=QuestPDF.Infrastructure.LicenseType.Community;var pdf=new StatementDocument(report).GeneratePdf();Assert.True(pdf.Length>1000);
    }
    [Fact] public async Task MovementReportIsReadOnlyAndRejectsInvalidRangesAndPendingReceipts()
    {
        using var fixture=new TestDb();var (auth,owner,p)=await Prepare(fixture);fixture.Context.StockMovements.Add(new(p.Id,p.Name,2,StockMovementKind.ManualAdjustment,DateTime.Today,"Adjustment"));var sale=Sale(p,owner,DateTime.Today);fixture.Context.Sales.Add(sale);await fixture.Context.SaveChangesAsync();
        var pending=new SaleReturn{SaleId=sale.Id,ConfirmationId=Guid.NewGuid(),Status="Pending",CreatedAt=DateTime.Now};fixture.Context.SaleReturns.Add(pending);await fixture.Context.SaveChangesAsync();
        var reports=new BusinessReports(fixture.Context,auth);Assert.Single((await reports.BuildAsync("Movements",DateTime.Today,DateTime.Today.AddDays(1))).Rows);
        Assert.Equal(5,(await fixture.Context.Products.SingleAsync()).StockQuantity);await Assert.ThrowsAsync<DomainException>(()=>reports.BuildAsync("Movements",DateTime.Today,DateTime.Today));await Assert.ThrowsAsync<DomainException>(()=>reports.ReturnReceiptAsync(pending.Id));
    }
}
