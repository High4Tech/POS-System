using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Infrastructure.Commercial;
using SupermarketPos.Infrastructure.Scanning;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.Views;

namespace SupermarketPos.Wpf.ViewModels;

public sealed partial class ProductsViewModel
{
    private ProductEntryPanel? _entryPanel;
    public ProtectedLocalStore EntryDraftStore=>new(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(_storage.DatabasePath)!,"Protected"));
    public string EntryDraftKey=>"product-entry-"+(_auth.CurrentUser?.Id??0);

    [RelayCommand]private async Task QuickEntryAsync()
    {
        if(!CanManageStock||IsEditorOpen||InAppDialog.IsOpen)return;
        _quickAddOpen=true;Action close=()=>{};
        try
        {
            _entryPanel=new(this,()=>close());UpdateInventoryWorkflow();
            await InAppDialog.ShowAsync(_entryPanel,c=>close=c,contentWidth:1140,sizeToContent:true,canClose:()=>_entryPanel?.IsSaving!=true);
        }
        finally{_entryPanel=null;_quickAddOpen=false;UpdateInventoryWorkflow();await RefreshAsync();}
    }

    private async Task<ScanOutcome> CaptureEntryBarcodeAsync(ScanRequest request)
    {
        var panel=_entryPanel;if(panel is null||panel.IsSaving)return new("paused");
        var code=_barcodes.Normalize(request.Gs1?.Gtin??request.Barcode??"");
        if(WarehousingAvailable&&code.StartsWith("POSLOC:",StringComparison.OrdinalIgnoreCase))
        {
            var location=await _stockLocations.FindAsync(code);
            if(panel!=_entryPanel||!_scanner.CanApply(this,request.Epoch))return new("paused");
            if(location is null)return new("invalid");
            _entryLocationId=location.Id;panel.SetLocation(location.Id);return new("location_selected",location.Name);
        }
        if(code.Length is 0 or >Domain.Entities.Product.MaxBarcodeLength)return new("invalid");
        var existing=await _products.GetByBarcodeAsync(code);
        if(panel!=_entryPanel||!_scanner.CanApply(this,request.Epoch))return new("paused");
        if(existing is not null)return new("duplicate",existing.Name);
        if(panel.Rows.Any(r=>r.Barcode==code))return new("duplicate");
        panel.AddScan(code,request.Gs1);return new("captured");
    }

    public sealed record EntryChoice(string Name,string Caption,int? ProductId=null,MedicineMatch? Medicine=null,RetailReference? Reference=null);
    public async Task<IReadOnlyList<EntryChoice>> FindEntryChoicesAsync(string term,CancellationToken ct=default)
    {
        term=term.Trim();if(term.Length<2)return [];
        if(IsPharmacy)
            return (await _medicineCatalog.SearchAsync(term,20,ct)).Select(m=>new EntryChoice(m.Name,m.Name+" · "+m.Details+(m.ProductId is not null?" · "+LocalizationManager.Instance["Products_Title"]:""),m.ProductId,m)).ToArray();
        var inventory=Products.Where(p=>new[]{p.Name,p.Product.Barcode,p.Product.Brand,p.Product.Model,p.Product.Sku}.Any(s=>s.Contains(term,StringComparison.OrdinalIgnoreCase)||Domain.Common.ProductSearch.Similar(s,term)))
            .OrderByDescending(p=>p.Barcode==term||p.Name.Equals(term,StringComparison.OrdinalIgnoreCase)).Take(12)
            .Select(p=>new EntryChoice(p.Name,p.Name+" · "+LocalizationManager.Instance["Products_Title"],p.Id)).ToList();
        if(_retailCatalogEnabled)inventory.AddRange((await _retailCatalog.SearchAsync(term,"model",20,ct)).Select(r=>new EntryChoice(r.Name,r.Caption,Reference:r)));
        return inventory;
    }
    public void SelectEntryChoice(ProductEntryRow row,EntryChoice choice)
    {
        row.Name=choice.Name;row.CatalogKey=choice.Reference?.Key??"";row.MedicineReferenceId=choice.Medicine?.ReferenceId;row.Medicine=choice.Medicine;
        row.Error=choice.ProductId is not null?LocalizationManager.Instance["Scanner_DuplicateBarcode"]:"";
        if(choice.Reference is{} reference)row.Category=reference.Category;
        if(choice.Medicine is{} medicine)
        {
            row.Category="Medicines";
            row.Unit=medicine.Formulation.Trim().ToLowerInvariant() switch{"tablet" or "tablets"=>"tablet","capsule" or "capsules"=>"capsule","bottle"=>"bottle","vial"=>"vial","sachet"=>"sachet","tube"=>"tube",_=>""};
        }
    }

    public async Task SaveEntryRowAsync(ProductEntryRow row)
    {
        if(row.Saved)return;_auth.RequireAdmin();
        if(SaveCommand.IsRunning)throw new InvalidOperationException(LocalizationManager.Instance["Scanner_ProductSaveError"]);
        if(await _products.GetByRegistrationAsync(row.EntryId) is not null){row.Saved=true;row.Error=LocalizationManager.Instance["Settings_Saved"];return;}
        ProductSaved=false;SavedProductId=null;CatalogSelection=null;CatalogSummary="";
        Editor.LoadNew(0,_defaultVat);Editor.RegistrationId=row.EntryId;Editor.Name=row.Name;Editor.Barcode=row.Barcode;
        Editor.CategoryId=_categoryList.FirstOrDefault(c=>c.Name.Equals(row.Category,StringComparison.OrdinalIgnoreCase))?.Id??0;
        Editor.Price=row.Price;Editor.PurchaseCost=row.Cost;Editor.Stock=row.Stock;Editor.SupplierId=row.SupplierId;
        if(row.Vat.Length>0)Editor.VatPercent=row.Vat;
        Editor.SellingMethod=row.Unit switch{"kg" or "weight"=>"weight","litre" or "volume"=>"volume",_=>"piece"};
        if(!IsPharmacy&&row.Unit is not ("piece" or "kg" or "weight" or "litre" or "volume")){row.Error=LocalizationManager.Instance["Pharmacy_InvalidUnits"];return;}
        if(row.PackageSize.Length>0)
        {
            if(!Editor.PackagesEnabled||!int.TryParse(row.PackageSize,out var size)||size<2){row.Error=LocalizationManager.Instance["Measure_InvalidPackage"];return;}
            Editor.SellingMethod="pack";Editor.UnitsPerPackage=row.PackageSize;Editor.PurchaseUnit=row.PackageUnit;Editor.PackagePrice=row.PackagePrice;Editor.PackageCost=row.PackageCost;Editor.PackageBarcode=row.PackageBarcode;
        }
        Editor.UnitsPerStrip=row.StripSize;Editor.StripPrice=row.StripPrice;Editor.OpeningIdentifiers=row.Serials;
        if(row.Serials.Length>0){if(!DeviceTrackingAvailable){row.Error=LocalizationManager.Instance["Pharmacy_Only"];return;}Editor.TrackSerial=true;}
        if(IsPharmacy)
        {
            var matches=row.Medicine is{} snapshot&&snapshot.ReferenceId==row.MedicineReferenceId?new[]{snapshot}:await _medicineCatalog.SearchAsync(row.Name,30);
            var exact=matches.Where(m=>row.MedicineReferenceId is{} id?m.ReferenceId==id:m.Name.Equals(row.Name,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(row.MedicineReferenceId is not null&&exact.Length==0){row.Error=LocalizationManager.Instance["Products_SelectExactCatalog"];return;}
            if(exact.Any(m=>m.ProductId is not null)){row.Error=LocalizationManager.Instance["Scanner_DuplicateBarcode"];return;}
            if(exact.Length>1){row.Error=LocalizationManager.Instance["Products_SelectExactCatalog"];return;}
            if(exact.Length==1){var m=exact[0];Editor.MedicineReferenceId=m.ReferenceId;Editor.MedicineGeneric=m.GenericName;Editor.MedicineStrength=m.Strength;Editor.MedicineForm=m.Formulation;Editor.MedicineManufacturer=m.Manufacturer;}
            Editor.MedicineUnit=row.Unit;Editor.OpeningStockUnit=Editor.DefaultSellingUnit=Editor.MedicineUnit;
            if(decimal.TryParse(row.Stock,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var stock)&&stock>0)Editor.TrackExpiry=true;
        }
        else if(_retailCatalogEnabled)
        {
            var references=row.CatalogKey.Length>0?new[]{await _retailCatalog.FindAsync(row.CatalogKey)}.OfType<RetailReference>().ToArray():(await _retailCatalog.SearchAsync(row.Name,"model",30)).Where(r=>r.Name.Equals(row.Name,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(references.Length>1){row.Error=LocalizationManager.Instance["Products_SelectExactCatalog"];return;}
            if(references.Length==1){CatalogSelection=references[0];Editor.Brand=references[0].Brand;Editor.Model=references[0].Model;Editor.CategoryFromCatalog=true;}
        }
        Editor.OpeningStockUnit=row.StockUnit.Length>0?row.StockUnit:IsPharmacy?Editor.MedicineUnit:"";
        Editor.BatchLot=row.Lot;
        if(row.Expiry.Length>0)
        {
            if(!DateTime.TryParseExact(row.Expiry,new[]{"yyyy-MM-dd","yyyy-MM-dd HH:mm:ss","dd/MM/yyyy"},CultureInfo.InvariantCulture,DateTimeStyles.None,out var expiry)){row.Error=LocalizationManager.Instance["Batch_ExpiryRequired"];return;}
            Editor.BatchExpiry=expiry;Editor.TrackExpiry=true;
        }
        if(WarehousingAvailable)Editor.DefaultLocationId=row.LocationId>0?row.LocationId:_entryLocationId??0;
        IsScannerEntry=true;
        try
        {
            await SaveCommand.ExecuteAsync(null);row.Saved=ProductSaved;row.Error=ProductSaved?LocalizationManager.Instance["Settings_Saved"]:ProductError??LocalizationManager.Instance["Scanner_ProductSaveError"];
            if(ProductSaved&&SavedProductId is{} id&&!Products.Any(p=>p.Id==id)&&await _products.GetByIdAsync(id) is{} added)
            {var saved=new ProductRowViewModel(added,_lowStockThreshold);saved.PropertyChanged+=SelectionChanged;Products.Add(saved);}
        }
        finally{IsScannerEntry=false;}
    }
}
