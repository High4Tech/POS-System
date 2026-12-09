using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Application.Dtos;
using SupermarketPos.Domain.Business;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Domain.Localization;
using SupermarketPos.Domain.Pricing;
using SupermarketPos.Infrastructure.Persistence;

namespace SupermarketPos.Infrastructure.Business;

public sealed class BusinessReports(PosDbContext db,IAuthService auth)
{
    private static string Q(decimal value)=>value.ToString("0.###",CultureInfo.InvariantCulture);
    private static string M(decimal value)=>Money.Format(Money.Round2(value));
    private async Task<BusinessProfile> ProfileAsync(CancellationToken ct)
    {
        var configuration=await db.BusinessConfigurations.AsNoTracking().SingleOrDefaultAsync(ct);
        if(configuration?.Completed==true)return JsonSerializer.Deserialize<BusinessProfile>(configuration.ProfileJson)!;
        var settings=await db.Settings.AsNoTracking().SingleAsync(ct);
        return new(){StoreName=settings.StoreName,Language=settings.Language,InvoiceLanguage=settings.Language};
    }
    public async Task<BusinessStatement> BuildAsync(string kind,DateTime from,DateTime to,CancellationToken ct=default)
    {
        auth.RequireAdmin();
        if(from>=to)throw new DomainException("Dash_InvalidRange");
        var profile=await ProfileAsync(ct);var culture=PosText.Culture(profile.Language);
        string T(string key)=>PosText.Get(key,culture);
        var rows=new List<string[]>();var totals=new List<StatementTotal>();
        var notes=new List<string>{from.ToString("g",culture)+" – "+to.AddTicks(-1).ToString("g",culture)};
        string[] headers;
        switch(kind)
        {
            case "Purchases":
                headers=["Reports_Date","Purchase_Supplier","Purchase_ReferenceShort","Purchase_ReceivedBy","Pos_LineTotal","Statement_InitialPaid","Statement_InitialCredit"];
                var purchases=await db.Purchases.AsNoTracking().Include(p=>p.Lines).Where(p=>p.ReceivedAt>=from&&p.ReceivedAt<to).OrderBy(p=>p.ReceivedAt).ThenBy(p=>p.Id).ToListAsync(ct);
                foreach(var p in purchases)rows.Add([p.ReceivedAt.ToString("g",culture),p.Supplier,p.Reference,p.ReceivedBy,M(p.Total),M(p.InitialAmountPaid??p.Total),M(p.Total-(p.InitialAmountPaid??p.Total))]);
                totals.AddRange([new("Pos_Total",purchases.Sum(p=>p.Total)),new("Statement_InitialPaid",purchases.Sum(p=>p.InitialAmountPaid??p.Total)),new("Statement_InitialCredit",purchases.Sum(p=>p.Total-(p.InitialAmountPaid??p.Total)))]);
                notes.Add(T("Statement_PurchaseBasis"));break;
            case "Inventory":
                headers=["Products_Name","Products_Stock","Products_Unit","Statement_KnownValue","Statement_UnknownQuantity"];
                notes.Clear();notes.Add(T("Statement_CurrentStock"));
                var products=await db.Products.AsNoTracking().Include(p=>p.Batches).Where(p=>p.StockTracked&&p.Kind!="digital"&&p.BaseStockQuantity>0).OrderBy(p=>p.Name).ToListAsync(ct);
                var devices=(await db.SerializedUnits.AsNoTracking().Where(d=>d.SaleId==null).ToListAsync(ct)).ToLookup(d=>d.ProductId);
                decimal known=0;var missing=0;
                foreach(var p in products)
                {
                    decimal value=0,unknown=0;
                    if(p.TrackSerial)
                    {
                        var units=devices[p.Id].ToArray();
                        value=units.Sum(u=>u.PurchaseCost??0);unknown=p.StockQuantity-units.Count(u=>u.PurchaseCost.HasValue);
                    }
                    else
                    {
                        foreach(var batch in p.Batches){if(batch.PurchaseCost is{} batchCost)value+=batch.Quantity*batchCost;else unknown+=batch.Quantity;}
                        var remainder=p.StockQuantity-p.Batches.Sum(b=>b.Quantity);
                        if(p.PurchaseCost is{} unassignedCost)value+=remainder*unassignedCost;else unknown+=remainder;
                    }
                    if(unknown<0)throw new DomainException("Statement_StockMismatch");
                    if(unknown>0)missing++;known+=value;
                    rows.Add([p.Name,Q(p.StockQuantity),T("Measure_"+(p.Unit==Unit.Kilogram?"kg":p.Unit==Unit.Litre?"litre":p.SellingUnit)),M(value),Q(unknown)]);
                }
                totals.AddRange([new("Statement_KnownValue",Money.Round2(known)),new("Statement_UnknownProducts",missing,false)]);
                notes.Add(T("Statement_ValueBasis"));break;
            case "Movements":
                headers=["Reports_Date","Products_Name","Statement_Movement","Pos_Qty","Purchase_ReferenceShort","Batch_Lot"];
                var movements=await db.StockMovements.AsNoTracking().Where(m=>m.OccurredAt>=from&&m.OccurredAt<to).OrderBy(m=>m.OccurredAt).ThenBy(m=>m.Id).ToListAsync(ct);
                foreach(var m in movements)rows.Add([m.OccurredAt.ToString("g",culture),m.ProductName,T("Statement_Move"+m.Kind),Q(m.QuantityChange),m.Reference??"",m.BatchLot??""]);
                totals.Add(new("Statement_Entries",rows.Count,false));break;
            case "Cashiers":
                headers=["Statement_Cashier","Reports_SaleCount","Reports_Gross","Statement_CheckoutCash","Statement_CheckoutCard","Statement_ReturnGross","Statement_CashRefund","Statement_CardRefund"];
                var sales=await db.Sales.AsNoTracking().Where(s=>s.CreatedAt>=from&&s.CreatedAt<to).ToListAsync(ct);
                var returns=await db.SaleReturns.AsNoTracking().Where(r=>r.Status=="Posted"&&r.PostedAt>=from&&r.PostedAt<to).ToListAsync(ct);
                var ids=returns.Select(r=>r.SaleId).Distinct().ToArray();
                var originals=await db.Sales.AsNoTracking().Where(s=>ids.Contains(s.Id)).ToListAsync(ct);
                foreach(var cashier in sales.Concat(originals).DistinctBy(s=>s.CashierId).OrderBy(s=>s.CashierName))
                {
                    var group=sales.Where(s=>s.CashierId==cashier.CashierId).ToArray();
                    var owned=originals.Where(s=>s.CashierId==cashier.CashierId).Select(s=>s.Id).ToHashSet();var refunds=returns.Where(r=>owned.Contains(r.SaleId)).ToArray();
                    rows.Add([cashier.CashierName+" (#"+cashier.CashierId+")",group.Length.ToString(culture),M(group.Sum(s=>s.GrossTotal)),M(group.Where(s=>s.PaymentMethod is "CASH" or "CREDIT").Sum(s=>s.AmountPaid)),M(group.Where(s=>s.PaymentMethod=="CARD").Sum(s=>s.AmountPaid)),M(refunds.Sum(r=>r.Gross)),M(refunds.Sum(r=>r.CashRefund)),M(refunds.Sum(r=>r.CardRefund))]);
                }
                totals.AddRange([new("Reports_Gross",sales.Sum(s=>s.GrossTotal)),new("Statement_ReturnGross",returns.Sum(r=>r.Gross))]);
                notes.Add(T("Statement_CashierBasis"));break;
            default:throw new DomainException("Validation_Text");
        }
        return new("Statement_"+kind,profile.StoreName,profile.Language,DateTime.Now,headers,rows,totals,notes.ToArray());
    }
    public async Task<BusinessStatement> ReturnReceiptAsync(int returnId,CancellationToken ct=default)
    {
        auth.RequireAdmin();
        var record=await db.SaleReturns.AsNoTracking().SingleAsync(r=>r.Id==returnId,ct);
        if(record.Status!="Posted")throw new DomainException("Trade_ReturnInvalid");
        var sale=await db.Sales.AsNoTracking().SingleAsync(s=>s.Id==record.SaleId,ct);
        var profile=sale.InvoiceProfileJson is{} json?JsonSerializer.Deserialize<BusinessProfile>(json)!:await ProfileAsync(ct);
        var culture=PosText.Culture(profile.InvoiceLanguage);string T(string key)=>PosText.Get(key,culture);
        var rows=ReturnsService.Items(record).Select(l=>new[]{l.Name,Q(l.Quantity),T("Measure_"+l.Unit),M(l.Gross),M(l.Tax),T("Trade_Disposition"+(l.Disposition??(l.Restock?"Restocked":"NotRestocked")))}).ToArray();
        return new("Statement_ReturnReceipt",profile.StoreName,profile.InvoiceLanguage,record.PostedAt??record.CreatedAt,
            ["Products_Name","Pos_Qty","Products_Unit","Pos_LineTotal","Reports_Vat","Statement_Disposition"],
            rows,
            [new("Pos_Total",record.Gross),new("Reports_Vat",record.Tax),new("Statement_CashRefund",record.CashRefund),new("Statement_CardRefund",record.CardRefund),new("Statement_ReceivableReduction",record.ReceivableReduction),new("Statement_CustomerCredit",record.CustomerCredit)],
            [T("Statement_ReturnId")+": "+record.Id,T("Reports_ReceiptNo")+": "+sale.ReceiptNo,T("Customer_Name")+": "+sale.CustomerName,record.Operator,record.Reason]);
    }
}
