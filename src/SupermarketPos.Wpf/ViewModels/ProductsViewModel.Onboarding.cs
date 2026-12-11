using System.Windows.Controls;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.ViewModels;

public sealed partial class ProductsViewModel
{
    [ObservableProperty] private string _catalogSummary="";
    [ObservableProperty] private string _entryFeedback="";
    [ObservableProperty] private string _categoryVat="";
    [ObservableProperty] private string _categoryMinimum="";
    [ObservableProperty] private bool? _categoryExpiry;
    [ObservableProperty] private bool? _categorySerial;
    private bool _retailCatalogEnabled;
    public RetailReference? CatalogSelection {get;private set;}
    private bool _saveAndNext;
    private int? _entryLocationId;
    public event Action? EntrySaved;
    private async Task OpenExistingForAssociationAsync(int id)
    {
        var scanned=Editor.Barcode;
        try
        {
            await OpenProductAsync(id);CatalogSelection=null;CatalogSummary="";
            if(scanned.Length>0&&scanned!=Editor.Barcode&&await _products.GetByBarcodeAsync(scanned) is null)
                Editor.AdditionalBarcodes.Add(new(){Code=scanned,Unit=Editor.MedicineUnit.Length>0?Editor.MedicineUnit:"piece"});
        }
        catch(Exception){ProductError=LocalizationManager.Instance["Pharmacy_SearchError"];}
    }
    private void ApplyCategoryDefaults()
    {
        if(_categoryList.FirstOrDefault(c=>c.Id==Editor.CategoryId) is not{} category)return;
        var vat=((category.DefaultVatRate??_defaultVat)*100m).ToString("0.####",System.Globalization.CultureInfo.InvariantCulture);
        Editor.SetInheritedVat(vat);
        if(category.DefaultTrackExpiry is{} expiry&&!Editor.TrackSerial)Editor.TrackExpiry=expiry;
        if(category.DefaultTrackSerial is{} serial&&DeviceTrackingAvailable&&!Editor.TrackExpiry)Editor.TrackSerial=serial;
        if(category.DefaultMinimumStock is{} minimum&&Editor.MinimumStock.Length==0)Editor.MinimumStock=minimum.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    [RelayCommand] private void AddBarcode()=>Editor.AdditionalBarcodes.Add(new(){Unit=Editor.MedicineUnit.Length>0?Editor.MedicineUnit:"piece"});
    [RelayCommand] private void RemoveBarcode(ProductBarcodeDraft? entry){if(entry is not null)Editor.AdditionalBarcodes.Remove(entry);}
    [RelayCommand] private void DuplicateProduct(ProductRowViewModel? row)
    {
        if(!CanManageStock||row is null)return;
        OpenNewProduct(null);Editor.Name=row.Name;Editor.CategoryId=row.Product.CategoryId;Editor.Brand=row.Product.Brand;Editor.Model=row.Product.Model;
        Editor.VatPercent=(row.Product.VatRate*100m).ToString(System.Globalization.CultureInfo.InvariantCulture);
        Editor.SupplierId=row.Product.SupplierId??0;Editor.SellingMethod=row.Product.Unit==Domain.Common.Unit.Kilogram?"weight":row.Product.Unit==Domain.Common.Unit.Litre?"volume":"piece";
        // A new variant has no stock, identifiers, price or catalog identity until verified.
    }
    [RelayCommand] private async Task SaveNextAsync()
    {
        if(SaveCommand.IsRunning||!Editor.IsNew||IsScannerEntry)return;
        _saveAndNext=true;
        try{await SaveCommand.ExecuteAsync(null);}finally{_saveAndNext=false;}
    }
    public ComboBox CreateProductSearch()
    {
        var input=new ComboBox{IsEditable=true,IsTextSearchEnabled=false,DisplayMemberPath="Caption",MaxDropDownHeight=260};
        input.SetBinding(System.Windows.Automation.AutomationProperties.NameProperty,new Binding("[Products_Name]"){Source=LocalizationManager.Instance});
        input.SetBinding(ComboBox.TextProperty,new Binding(nameof(Editor.Name)){Source=Editor,Mode=BindingMode.TwoWay,UpdateSourceTrigger=UpdateSourceTrigger.PropertyChanged,ValidatesOnDataErrors=true});
        CancellationTokenSource? pending=null;bool choosing=false;
        input.AddHandler(TextBox.TextChangedEvent,new TextChangedEventHandler(async(_,_)=>
        {
            if(choosing||!input.IsKeyboardFocusWithin)return;
            pending?.Cancel();var request=pending=new();var term=input.Text.Trim();
            if(term.Length<2){input.ItemsSource=null;return;}
            try
            {
                await Task.Delay(150,request.Token);
                var existing=Products.Where(p=>new[]{p.Product.Name,p.Product.Barcode,p.Product.Sku,p.Product.Model,p.Product.Brand}.Any(s=>s.Contains(term,StringComparison.OrdinalIgnoreCase)||Domain.Common.ProductSearch.Similar(s,term)))
                    .OrderByDescending(p=>p.Product.Barcode==term||p.Product.Name.Equals(term,StringComparison.OrdinalIgnoreCase)).Take(12)
                    .Select(p=>new ProductChoice(p.Product.Id,null,p.Name+" · "+LocalizationManager.Instance["Products_Title"])).ToList();
                if(_retailCatalogEnabled)existing.AddRange((await _retailCatalog.SearchAsync(term,"model",12,request.Token)).Select(r=>new ProductChoice(null,r,r.Caption+" · "+LocalizationManager.Instance["Retail_Templates"])));
                if(request.IsCancellationRequested||input.Text.Trim()!=term)return;
                input.ItemsSource=existing;input.IsDropDownOpen=input.IsLoaded&&existing.Count>0;
            }
            catch(OperationCanceledException){}catch{ProductError=LocalizationManager.Instance["Pharmacy_SearchError"];}
        }));
        input.SelectionChanged+=async(_,_)=>
        {
            if(input.SelectedItem is not ProductChoice choice)return;
            choosing=true;pending?.Cancel();
            try
            {
                if(choice.Id is{} id)
                {
                    await OpenExistingForAssociationAsync(id);
                }
                else if(choice.Reference is{} reference)
                {
                    CatalogSelection=reference;Editor.Name=reference.Name;Editor.Brand=reference.Brand;Editor.Model=reference.Model;
                    Editor.CategoryId=_categoryList.FirstOrDefault(c=>c.Name.Equals(reference.Category,StringComparison.OrdinalIgnoreCase))?.Id??0;
                    Editor.CategoryFromCatalog=true;
                    Editor.CatalogDetails=Views.ReferenceText.Format(reference.Details);
                    CatalogSummary=string.Join(" · ",new[]{reference.Brand,reference.Model,reference.Category}.Where(s=>s.Length>0));
                }
                input.IsDropDownOpen=false;
            }
            catch(Exception){ProductError=LocalizationManager.Instance["Pharmacy_SearchError"];}
            finally{choosing=false;}
        };
        input.Unloaded+=(_,_)=>pending?.Cancel();return input;
    }
    private sealed record ProductChoice(int? Id,RetailReference? Reference,string Caption);
}
