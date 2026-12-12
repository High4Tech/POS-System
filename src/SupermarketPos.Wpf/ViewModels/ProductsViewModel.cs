using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Application.Services;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Infrastructure.Scanning;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.ViewModels;

public sealed partial class ProductsViewModel : ObservableObject
{
    [ObservableProperty] private bool _isPharmacy;
    [ObservableProperty] private bool _deviceTrackingAvailable=true;
    [ObservableProperty] private bool _showProductImages;
    [ObservableProperty] private bool _warehousingAvailable;
    private readonly IProductRepository _products;
    private readonly SupermarketPos.Infrastructure.Business.SaleHistory _saleSnapshots;
    private readonly ICategoryRepository _categories;
    private readonly ISettingsRepository _settings;
    private readonly IShelfLabelService _labels;
    private readonly IUnitOfWork _uow;
    private readonly PosStorage _storage;
    private readonly IInventoryService _inventory;
    private readonly IBarcodeService _barcodes;
    private readonly RegisterBarcodeLookup _lookup;
    private readonly ScannerController _scanner;
    private readonly ScannerFeedback _sound;
    private readonly IPurchaseService _purchases;
    private readonly BulkRecordService _bulk;
    private readonly ITradeLedger _ledger;
    private readonly IAuthService _auth;
    public bool CanManageStock => _auth.CurrentUser?.IsAdmin == true;
    private bool _readingCapture;
    private bool _inventoryActive;
    private bool _importDialogOpen;

    private decimal _lowStockThreshold = 5m;
    private decimal _defaultVat;
    private List<Category> _categoryList = new();
    private bool _categoryImageChanged;
    private string? _categoryImageSource;

    public ProductsViewModel(IProductRepository products, ICategoryRepository categories,
                             ISettingsRepository settings, IShelfLabelService labels, IUnitOfWork uow,
                             PosStorage storage, IInventoryService inventory, IBarcodeService barcodes,
                             ScannerController scanner, ScannerFeedback sound, IPurchaseService purchases, BulkRecordService bulk,
                             RegisterBarcodeLookup lookup, ITradeLedger ledger,IBusinessSetup businessSetup,SupermarketPos.Infrastructure.Business.MedicineCatalogService medicineCatalog,SupermarketPos.Infrastructure.Business.PharmacyInventory pharmacyInventory,SupermarketPos.Infrastructure.Business.StockLocationService stockLocations, SupermarketPos.Infrastructure.Business.SaleHistory saleSnapshots, IAuthService auth,SupermarketPos.Infrastructure.Business.RetailInventory retailInventory,SupermarketPos.Infrastructure.Business.RetailReferenceCatalog retailCatalog)
    {
        _products = products;_retailInventory=retailInventory;_retailCatalog=retailCatalog;
        _auth = auth;
        _saleSnapshots = saleSnapshots;
        _categories = categories;
        _settings = settings;
        _labels = labels;
        _uow = uow;
        _storage = storage;
        _inventory = inventory;
        _barcodes = barcodes;
        _lookup = lookup;
        _scanner = scanner;
        _sound = sound;
        _purchases = purchases;
        _bulk = bulk;
        _ledger = ledger;
        Editor.PropertyChanged += (_, e) =>
        {
            if(e.PropertyName==nameof(Editor.CategoryId)&&Editor.IsNew)ApplyCategoryDefaults();
            if(e.PropertyName is nameof(Editor.IsNew) or nameof(Editor.TrackExpiry) or nameof(Editor.Stock))
            { OnPropertyChanged(nameof(ShowPharmacyOpeningStock)); OnPropertyChanged(nameof(ShowPharmacyOpeningBatch));OnPropertyChanged(nameof(ContinuousEntry));OnPropertyChanged(nameof(DefaultSave)); }
        };
        _businessSetup=businessSetup;
        _medicineCatalog=medicineCatalog;_pharmacyInventory=pharmacyInventory;_stockLocations=stockLocations;
        VisibleProducts = CollectionViewSource.GetDefaultView(Products);
        VisibleProducts.Filter = item => MatchesFilter((ProductRowViewModel)item);
    }

    public ObservableCollection<ProductRowViewModel> Products { get; } = new();
    private readonly IBusinessSetup _businessSetup;
    public ICollectionView VisibleProducts { get; }
    public ProductEditViewModel Editor { get; } = new();
    public int SelectedCount => Products.Count(row => row.IsSelected);
    public bool HasSelection => SelectedCount > 0;
    public bool HasBulkSelection => SelectedCount > 1;
    public bool? VisibleSelectionState => !HasSelection ? false :
        VisibleProducts.Cast<ProductRowViewModel>().All(row => row.IsSelected) ? true : null;
    public string SelectionText => LocalizationManager.Instance.Format("Bulk_Selected", SelectedCount);
    public IReadOnlyList<Category> BulkCategories =>
        new[] { new Category(LocalizationManager.Instance["Bulk_NoChange"]) }.Concat(_categoryList).ToArray();

    [ObservableProperty] private bool _lowStockOnly;
    [ObservableProperty] private bool _isEditorOpen;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(ContinuousEntry),nameof(DefaultSave))] private bool _isScannerEntry;
    [ObservableProperty][NotifyPropertyChangedFor(nameof(ShowPharmacyOpeningStock),nameof(ShowPharmacyOpeningBatch),nameof(ContinuousEntry),nameof(DefaultSave))] private bool _isPurchaseEntry;
    public bool ContinuousEntry=>Editor.IsNew&&!IsScannerEntry&&!IsPurchaseEntry;
    public bool DefaultSave=>!ContinuousEntry;
    public bool ShowPharmacyOpeningStock => Editor.IsNew && !IsPurchaseEntry;
    public bool ShowPharmacyOpeningBatch => ShowPharmacyOpeningStock && Editor.TrackExpiry && !string.IsNullOrWhiteSpace(Editor.Stock);
    [ObservableProperty] private bool _isCaptureArmed;
    [ObservableProperty] private Product? _matchingProduct;
    [ObservableProperty] private string? _productError;
    public bool ProductSaved { get; private set; }
    public int? SavedProductId { get; private set; }
    [ObservableProperty] private string? _importMessage;
    [ObservableProperty] private string? _importError;
    [ObservableProperty] private string _restockAmount = string.Empty;
    [ObservableProperty] private string _filter = string.Empty;
    [ObservableProperty] private bool _isBulkEditorOpen;
    [ObservableProperty] private string _bulkPrice = string.Empty;
    [ObservableProperty] private string _bulkStock = string.Empty;
    [ObservableProperty] private string _bulkVatPercent = string.Empty;
    [ObservableProperty] private int _bulkCategoryId;
    [ObservableProperty] private bool _isCategoryEditorOpen;
    [ObservableProperty] private Category? _selectedCategory;
    [ObservableProperty] private string _categoryName = string.Empty;
    [ObservableProperty] private string _categoryColor = "#2563EB";
    [ObservableProperty] private BitmapSource? _categoryImagePreview;
    [ObservableProperty] private string? _categoryError;

    partial void OnLowStockOnlyChanged(bool value) => _ = RefreshAsync();
    partial void OnFilterChanged(string value)
    {
        foreach (var row in Products.Where(row => row.IsSelected && !MatchesFilter(row)))
            row.IsSelected = false;
        VisibleProducts.Refresh();
        OnPropertyChanged(nameof(FilterSummary));
        UpdateSelection();
    }

    private bool MatchesFilter(ProductRowViewModel row)
    {
        var query = (Filter??"").Trim();
        if(!MatchesPharmacyFilters(row))return false;
        return (!NeedsSetupOnly||row.NeedsSetup)&&(row.Name.Contains(query, StringComparison.CurrentCultureIgnoreCase) ||
               row.Details.Contains(query,StringComparison.CurrentCultureIgnoreCase)||
               row.Barcode.Contains(query, StringComparison.OrdinalIgnoreCase) ||
               new[]{row.Product.Sku,row.Product.Brand,row.Product.Model,row.Product.MedicineGeneric,row.Product.MedicineStrength,row.Product.MedicineManufacturer}.Any(s=>s.Contains(query,StringComparison.OrdinalIgnoreCase))||row.Product.Barcodes.Any(b=>b.Code.Contains(query,StringComparison.OrdinalIgnoreCase))||
               row.CategoryName.Contains(query, StringComparison.CurrentCultureIgnoreCase));
    }

    public async Task RefreshAsync()
    {
        var settings = await _settings.GetAsync();
        _lowStockThreshold = settings.LowStockThreshold;
        await LoadEditorOptionsAsync(settings);

        var items = LowStockOnly
            ? await _products.GetLowStockAsync(_lowStockThreshold)
            : await _products.GetAllAsync();
        var medicineDetails=IsPharmacy||WarehousingAvailable?await _medicineCatalog.DescribeAsync(items):new Dictionary<int,MedicineMatch>();

        foreach (var row in Products)
            row.PropertyChanged -= SelectionChanged;
        Products.Clear();
        foreach (var p in items.Where(p=>p.Kind!="digital"))
        {
            var row = new ProductRowViewModel(p, _lowStockThreshold,medicineDetails.GetValueOrDefault(p.Id),WarehousingAvailable);
            row.PropertyChanged += SelectionChanged;
            Products.Add(row);
        }
        UpdateSelection();
        var savedFilters=(StockState,SetupState,ExpiryState,BatchFilter,ManufacturerFilter,FormFilter,BarcodeState);
        foreach(var field in new[]{nameof(StockStates),nameof(SetupStates),nameof(ExpiryStates),nameof(BatchFilters),nameof(ManufacturerFilters),nameof(FormFilters)})OnPropertyChanged(field);
        (StockState,SetupState,ExpiryState,BatchFilter,ManufacturerFilter,FormFilter,BarcodeState)=savedFilters;
        foreach(var field in new[]{nameof(FilterCategoryId),nameof(StockState),nameof(SetupState),nameof(ExpiryState),nameof(BatchFilter),nameof(ManufacturerFilter),nameof(FormFilter),nameof(BarcodeState),nameof(FilterSummary)})OnPropertyChanged(field);
        if(WarehousingAvailable){var locations=await _stockLocations.LocationsAsync();LocationFilters=new[]{new ProductEditViewModel.ProductLocationOption(0,LocalizationManager.Instance["Pharmacy_AllLocations"]),new(-1,LocalizationManager.Instance["Pharmacy_Unassigned"])}.Concat(locations.Select(l=>new ProductEditViewModel.ProductLocationOption(l.Id,(l.ParentId is{} parent?locations.FirstOrDefault(p=>p.Id==parent)?.Name+" / ":"")+l.Name))).ToArray();await ApplyLocationFilterAsync(SelectedLocationFilter);}
        else await ApplyLocationFilterAsync(0);
    }

    private async Task LoadEditorOptionsAsync(AppSettings settings)
    {
        OnPropertyChanged(nameof(CanManageStock));
        var business=(await _businessSetup.LoadAsync()).Profile;
        _retailCatalogEnabled=business.RetailTemplate=="pakistan-tech";
        WarehousingAvailable=business.WarehousingAvailable;Editor.WarehousingAvailable=WarehousingAvailable;
        if(IsPharmacy!=business.IsPharmacy)ClearPharmacyFilters();
        DeviceTrackingAvailable=business.DeviceTrackingAvailable;IsPharmacy=Editor.IsPharmacy=business.IsPharmacy;Editor.LooseEnabled=business.LooseGoodsAvailable;Editor.PackagesEnabled=business.PackagingAvailable;
        ShowProductImages=Editor.ShowProductImages=business.EnableCatalogImages;
        PrepareMedicineSearch();
        Editor.RetailBrands=business.RetailTemplate=="pakistan-tech"?await _retailCatalog.BrandsAsync():[];
        _categoryList = (await _categories.GetAllAsync()).ToList();
        OnPropertyChanged(nameof(FilterCategories));
        OnPropertyChanged(nameof(BulkCategories));
        Editor.Categories.Clear();
        foreach (var c in _categoryList) Editor.Categories.Add(c);
        Editor.Suppliers.Clear();
        Editor.Suppliers.Add(new SupplierOption(0, LocalizationManager.Instance["Supplier_None"]));
        foreach (var supplier in await _purchases.GetSuppliersAsync())
            Editor.Suppliers.Add(new SupplierOption(supplier.Id, supplier.Name));
        Editor.Locations.Clear();Editor.Locations.Add(new(0,LocalizationManager.Instance["Pharmacy_Unassigned"]));
        if(WarehousingAvailable){var locations=await _stockLocations.LocationsAsync();foreach(var location in locations)Editor.Locations.Add(new(location.Id,(location.ParentId is{} parent?locations.FirstOrDefault(l=>l.Id==parent)?.Name+" / ":"")+location.Name));}
        _defaultVat = IsPharmacy?0:settings.VatRates.Contains(0.20m) ? 0.20m : settings.VatRates.FirstOrDefault();
        if(decimal.TryParse(business.DefaultProductVatPercent,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out var defaultVat))_defaultVat=defaultVat/100m;
        Editor.RefreshSelections();OnPropertyChanged(nameof(FilterCategoryId));
    }

    public async Task BeginScannerEntryAsync(string? barcode, bool purchasing = false, int? supplierId = null,
        string? productName = null, bool trackExpiry = false)
    {
        _auth.RequireAdmin();
        await LoadEditorOptionsAsync(await _settings.GetAsync());
        OpenNewProduct(barcode, scannerEntry: true, purchasing: purchasing);
        Editor.SupplierId = supplierId ?? 0;
        Editor.TrackExpiry = trackExpiry;
        if (productName is not null) Editor.Name = productName;
    }

    public async Task OpenProductAsync(int productId)
    {
        if (await _products.GetCurrentForRegisterAsync(productId) is { } product)
            Edit(new ProductRowViewModel(product, _lowStockThreshold,IsPharmacy?(await _medicineCatalog.DescribeAsync([product])).GetValueOrDefault(product.Id):null));
    }

    [RelayCommand]
    private void New(){if (CanManageStock) OpenNewProduct(null);}

    private void OpenNewProduct(string? barcode, bool scannerEntry = false, bool purchasing = false)
    {
        IsScannerEntry = scannerEntry;
        IsPurchaseEntry = purchasing;
        MatchingProduct = null;
        ProductSaved = false;
        SavedProductId = null;
        ProductError = null;
        CatalogSelection=null;CatalogSummary="";
        Editor.LoadNew(IsPharmacy?0:_categoryList.FirstOrDefault()?.Id ?? 0, _defaultVat);
        ApplyCategoryDefaults();EntryFeedback="";
        if(WarehousingAvailable&&_entryLocationId is{} entryLocation)Editor.DefaultLocationId=entryLocation;
        if (purchasing) Editor.Stock = "0";
        if (barcode is not null) Editor.Barcode = barcode;
        Editor.RefreshSelections();
        IsCaptureArmed = barcode is null && !scannerEntry;
        IsEditorOpen = true;
    }

    [RelayCommand]
    private void Edit(ProductRowViewModel? row)
    {
        CatalogSelection=null;CatalogSummary="";
        if (row is null) return;
        if (!CanManageStock) { ProductInformationCommand.Execute(row.Product); return; }
        IsCaptureArmed = false;
        IsScannerEntry = false;
        IsPurchaseEntry = false;
        MatchingProduct = null;
        ProductError = null;
        Editor.Load(row.Product);
        if(IsPharmacy&&row.Medicine is{} medicine)
        {if(Editor.MedicineGeneric.Length==0)Editor.MedicineGeneric=medicine.GenericName;if(Editor.MedicineStrength.Length==0)Editor.MedicineStrength=medicine.Strength;if(Editor.MedicineForm.Length==0)Editor.MedicineForm=medicine.Formulation;if(Editor.MedicineManufacturer.Length==0)Editor.MedicineManufacturer=medicine.Manufacturer;}
        RestockAmount = string.Empty;
        IsEditorOpen = true;
    }

    [RelayCommand]
    private Task ProductInformationAsync(Product? product) => product is not null && !InAppDialog.IsOpen
        ? Views.ProductInformation.ShowAsync(product, IsPharmacy) : Task.CompletedTask;

    [RelayCommand]
    private void CancelEdit() => IsEditorOpen = false;

    partial void OnIsEditorOpenChanged(bool value)
    {
        if (!value)
        {
            IsCaptureArmed = false;
            MatchingProduct = null;
            ProductError = null;
        }
        UpdateInventoryWorkflow();
    }

    partial void OnIsCaptureArmedChanged(bool value) => UpdateInventoryWorkflow();
    partial void OnIsCategoryEditorOpenChanged(bool value) => UpdateInventoryWorkflow();
    partial void OnIsBulkEditorOpenChanged(bool value) => UpdateInventoryWorkflow();

    public void SetInventoryActive(bool active)
    {
        if(!active)_entryLocationId=null;
        _inventoryActive = active;
        UpdateInventoryWorkflow();
    }

    private bool CanCapturePhone => _inventoryActive && !_quickAddOpen && !_importDialogOpen && !IsBulkEditorOpen && !IsCategoryEditorOpen
        && (!IsEditorOpen || (IsCaptureArmed && !IsScannerEntry));

    private void UpdateInventoryWorkflow() =>
        _scanner.SetWorkflow(this, _inventoryActive&&_entryPanel is not null||CanCapturePhone ? ScanMode.ProductCapture : ScanMode.Idle, _entryPanel is not null?CaptureEntryBarcodeAsync:CapturePhoneAsync);

    [RelayCommand]
    private void ToggleCapture()
    {
        if (!IsEditorOpen || IsScannerEntry || Editor.IsNew) return;
        IsCaptureArmed = !IsCaptureArmed;
        ProductError = null;
        if (IsCaptureArmed && !_scanner.IsPaired) _scanner.OpenPanelCommand.Execute(null);
    }

    private Task<ScanOutcome> CapturePhoneAsync(ScanRequest request) =>
        CaptureBarcodeAsync(request.Gs1?.Gtin ?? request.Barcode!, request.Epoch, request.Gs1);

    [RelayCommand]
    private async Task ValidateBarcodeAsync() => await CaptureBarcodeAsync(Editor.Barcode);

    public void AttachBarcodeField(System.Windows.Controls.TextBox field,bool package=false)=>_scanner.AttachBarcodeField(field,
        (request,current)=>CaptureBarcodeAsync(request.Gs1?.Gtin??request.Barcode!,request.Epoch,request.Gs1,current,package));

    private async Task<ScanOutcome> CaptureBarcodeAsync(string raw, Guid? epoch = null, Gs1Barcode? gs1 = null,Func<bool>? fieldCurrent=null,bool package=false)
    {
        if (_readingCapture || SaveCommand.IsRunning ||
            (fieldCurrent is not null ? !fieldCurrent()||!IsEditorOpen : epoch is null ? !IsEditorOpen || IsScannerEntry : !CanCapturePhone))
            return new ScanOutcome("paused");
        var code = _barcodes.Normalize(raw);
        if(code.StartsWith("POSLOC:",StringComparison.OrdinalIgnoreCase)&&WarehousingAvailable)
        {
            if(await _stockLocations.FindAsync(code) is not{} location)return new("invalid");
            if(fieldCurrent is not null?!fieldCurrent():epoch is{} current&&(!CanCapturePhone||!_scanner.CanApply(this,current)))return new("paused");
            _entryLocationId=location.Id;if(IsEditorOpen)Editor.DefaultLocationId=location.Id;
            else if(fieldCurrent is null&&!await ApplyLocationFilterAsync(location.Id,epoch,location.Name))return new("paused");
            return new("location_selected",location.Name);
        }
        if (code.Length is 0 or > Product.MaxBarcodeLength)
        {
            ProductError = LocalizationManager.Instance["Scanner_ProductFields"];
            if (epoch is null) _sound.PlayWarning();
            return new ScanOutcome("invalid");
        }

        _readingCapture = true;
        var editorWasOpen = IsEditorOpen;
        try
        {
            var match = gs1 is null ? await _products.GetByBarcodeAsync(code) : await _lookup.FindTradeItemAsync(gs1.Gtin);
            if (IsEditorOpen != editorWasOpen ||
                (fieldCurrent is not null ? !fieldCurrent() : epoch is { } active && (!CanCapturePhone || !_scanner.CanApply(this, active))))
                return new ScanOutcome("paused");
            if(code.StartsWith("POSLOC:",StringComparison.OrdinalIgnoreCase))return fieldCurrent is not null?new ScanOutcome("invalid"):await FilterLocationAsync(code,epoch);

            MatchingProduct = !editorWasOpen || match?.Id != Editor.Id ? match : null;
            if (MatchingProduct is not null)
            {
                ProductError = LocalizationManager.Instance.Format("Scanner_DuplicateNamed", MatchingProduct.Name);
                if (epoch is null) _sound.PlayWarning();
                return new ScanOutcome("duplicate", MatchingProduct.Name);
            }
            if (editorWasOpen)
            {
                if(package)Editor.PackageBarcode=code;else Editor.Barcode = code;
                IsCaptureArmed = false;
            }
            else if(IsPharmacy&&gs1?.HasTrackingData()!=true){await QuickAddMedicineAsync(code);return new ScanOutcome("captured");}
            else OpenNewProduct(code);
            if (gs1?.HasTrackingData() == true && Editor.IsNew)
            {
                if(gs1.Batch is not null||gs1.ExpiryDate is not null||IsPharmacy)Editor.TrackExpiry = true;
                else if(DeviceTrackingAvailable&&gs1.SerialNumber is{} serial){Editor.TrackSerial=true;Editor.OpeningIdentifiers=serial;}
                Editor.BatchLot = gs1.Batch ?? "";
                Editor.BatchExpiry = gs1.ExpiryDate?.ToDateTime(TimeOnly.MinValue);
            }
            ProductError = null;
            return new ScanOutcome("captured");
        }
        catch (Exception)
        {
            ProductError = LocalizationManager.Instance["Scanner_LookupError"];
            if (epoch is null) _sound.PlayWarning();
            return new ScanOutcome("error");
        }
        finally { _readingCapture = false; }
    }

    [RelayCommand]
    private void ViewMatchingProduct()
    {
        if (MatchingProduct is not { } match) return;
        Edit(new ProductRowViewModel(match, _lowStockThreshold));
    }

    [RelayCommand]
    private async Task ShowStockHistoryAsync()
    {
        if (Editor.Id is not { } id) return;
        try
        {
            IsCaptureArmed = false;
            var rows = (await _products.GetMovementsAsync(id)).Select(m => new
            {
                m.OccurredAt, m.QuantityChange, m.Reference, m.BatchLot,
                Kind = LocalizationManager.Instance["Stock_" + m.Kind]
            }).ToArray();
            new Views.StockHistoryWindow
            {
                Owner = System.Windows.Application.Current.MainWindow,
                Title = LocalizationManager.Instance["Stock_History"] + " · " + Editor.Name,
                DataContext = rows
            }.ShowDialog();
        }
        catch (Exception)
        {
            ProductError = LocalizationManager.Instance["Stock_LoadError"];
            _sound.PlayWarning();
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (!CanManageStock) return;
        IsCaptureArmed = false;
        ProductError = null;
        var text = LocalizationManager.Instance;
        if(Editor.FirstFieldError is{Length:>0} fieldError){ProductError=fieldError;return;}
        try
        {
            var price = IsPharmacy ? ParseOptional(Editor.Price) ?? 0m : ParseDecimal(Editor.Price);
            var stock = IsPurchaseEntry || IsPharmacy && !Editor.IsNew ? 0m : ParseOptional(Editor.Stock) ?? 0m;
            if(IsPharmacy&&stock!=0&&Editor.OpeningStockUnit!=Editor.MedicineUnit)
            {
                var source=Editor.OpeningStockUnit=="strip"?Editor.UnitsPerStrip:Editor.UsesPackaging&&Editor.OpeningStockUnit==Editor.PurchaseUnit?Editor.UnitsPerPackage:throw new DomainException("Pharmacy_InvalidUnits");
                if(!int.TryParse(source,out var factor)||factor<=0)throw new DomainException("Pharmacy_InvalidUnits");stock=checked(stock*factor);
            }
            if(!IsPharmacy&&Editor.IsNew&&stock!=0&&Editor.OpeningStockUnit.Length>0&&Editor.OpeningStockUnit!=(Editor.SellingMethod=="weight"?"kg":Editor.SellingMethod=="volume"?"litre":"piece"))
            {
                if(!Editor.UsesPackaging||Editor.OpeningStockUnit!=Editor.PurchaseUnit||!int.TryParse(Editor.UnitsPerPackage,out var factor)||factor<2)throw new DomainException("Measure_InvalidPackage");
                stock=checked(stock*factor);
            }
            var assignment = Editor.TrackExpiry && !Editor.IsNew ? ParseOptional(Editor.BatchQuantity) ?? 0m : 0m;
            if (assignment < 0m) throw new DomainException(text["Batch_PositiveQuantity"]);
            var purchaseCost = ParseOptional(Editor.PurchaseCost);
            var code = _barcodes.Normalize(Editor.BarcodeForSave);
            var unit = Editor.SellingMethod=="weight"?Unit.Kilogram:Editor.SellingMethod=="volume"?Unit.Litre:Unit.Piece;
            if(code.Length==0)code="INTERNAL-"+Guid.NewGuid().ToString("N");
            if (code.Length is 0 or > Product.MaxBarcodeLength || string.IsNullOrWhiteSpace(Editor.Name) || Editor.CategoryId == 0&&!IsPharmacy&&CatalogSelection is null)
                throw new DomainException(text["Scanner_ProductFields"]);
            var vatRate = (ParseOptional(Editor.VatPercent) ?? (IsPharmacy ? 0m : (decimal?)null)) / 100m;
            if (vatRate is null or < 0 or > 1)
                throw new DomainException(text["Products_InvalidVat"]);
            if (!int.TryParse(Editor.WarrantyMonths, out var warrantyMonths)) throw new DomainException("Enter warranty months as a whole number.");
            Editor.ImagePath = _storage.ImportImage(Editor.ImagePath);

            SavedProductId = await _uow.ExecuteInTransactionAsync(async token =>
            {
                var categoryId=Editor.CategoryId;
                if(CatalogSelection is{} reference)
                {
                    if((await _products.GetAllAsync(token)).Any(p=>p.CatalogKey==reference.Key&&p.Model==Editor.Model&&p.Name==Editor.Name&&p.Id!=Editor.Id))throw new DomainException("Scanner_DuplicateBarcode");
                    if(categoryId==0)
                    {
                        var category=(await _categories.GetAllAsync(token)).FirstOrDefault(c=>c.Name.Equals(reference.Category,StringComparison.OrdinalIgnoreCase));
                        if(category is null){category=new Category(reference.Category);await _categories.AddAsync(category,token);await _uow.SaveChangesAsync(token);}categoryId=category.Id;
                    }
                }
                if(IsPharmacy&&categoryId==0){var category=(await _categories.GetAllAsync(token)).FirstOrDefault(c=>c.Name=="Medicines");if(category is null){category=new Category("Medicines");await _categories.AddAsync(category,token);await _uow.SaveChangesAsync(token);}categoryId=category.Id;}
                if (await _products.GetByBarcodeAsync(code, token) is { } duplicate && duplicate.Id != Editor.Id)
                    throw new DomainException(text["Scanner_DuplicateBarcode"]);
                if(Editor.IsNew&&string.IsNullOrWhiteSpace(Editor.Barcode)&&(await _products.SearchByNameAsync(Editor.Name,token)).Any(p=>p.Name.Equals(Editor.Name.Trim(),StringComparison.OrdinalIgnoreCase)&&p.Brand==Editor.Brand&&p.Model==Editor.Model&&p.Unit==unit&&p.UnitsPerPackage==(Editor.UsesPackaging&&int.TryParse(Editor.UnitsPerPackage,out var count)?count:1)))throw new DomainException("Scanner_DuplicateBarcode");
                if (Editor.TrackExpiry && await _lookup.FindTradeItemAsync(code, token) is { } tradeItem && tradeItem.Id != Editor.Id)
                    throw new DomainException(text["Scanner_DuplicateBarcode"]);

                if (IsPharmacy && Editor.MedicineReferenceId is int medicineId)
                    await _pharmacyInventory.CheckReferenceAvailableAsync(medicineId, Editor.Id, token);
                Product product;
                InventoryBatch? assigned = null;
                var now = DateTime.Now;
                if (Editor.IsNew)
                {
                    product = new Product(code, Editor.Name, price, vatRate.Value, unit, Editor.TrackExpiry ? 0m : stock, categoryId);
                    if(Editor.RegistrationId is{} registration)product.SetRegistrationId(registration);
                    if(!IsPurchaseEntry&&string.IsNullOrWhiteSpace(Editor.Stock))product.MarkStockUntracked();
                    if(!IsPharmacy)product.SetRetailKind(Editor.RetailType=="loose"?"loose":unit==Unit.Piece?"labeled":"loose");
                    product.SetExpiryTracking(Editor.TrackExpiry);
                    product.SetSerialTracking(Editor.TrackSerial, warrantyMonths);product.SetWarrantyPolicy(Editor.WarrantyDaysForSave,Editor.WarrantyDateForSave);
                    if(DeviceTrackingAvailable)product.SetRetailDetails(Editor.Brand,Editor.Model,Editor.Sku);
                    if(CatalogSelection is{} source){product.SetCatalogKey(source.Key);product.SetCatalogDetails(Editor.CatalogDetails.Length>0?Editor.CatalogDetails:Views.ReferenceText.Format(source.Details));}
                    product.SetImagePath(Editor.ImagePath);
                    product.SetActive(Editor.IsActive);
                    product.SetPurchaseCost(purchaseCost);
                    product.SetSupplier(Editor.SupplierId == 0 ? null : Editor.SupplierId);
                    if (Editor.TrackExpiry && stock != 0m)
                        assigned = product.RecordOpeningBatch(Editor.BatchLot, RequireBatchExpiry(), stock, product.SupplierId, now,purchaseCost:product.PurchaseCost);
                    await _products.AddAsync(product, token);
                    await _uow.SaveChangesAsync(token);
                    if (stock != 0m)
                        _uow.RecordMovement(new StockMovement(product.Id, product.Name, stock,
                            StockMovementKind.OpeningStock, now, batch: assigned));
                }
                else
                {
                    product = await _products.GetByIdAsync(Editor.Id!.Value, token)
                                  ?? throw new DomainException("Product not found.");
                    var previousCode=product.Barcode;
                    product.SetBarcode(code);
                    if(previousCode!=code&&!previousCode.StartsWith("INTERNAL-",StringComparison.Ordinal))product.AssociateBarcode(previousCode,product.SellingUnit);
                    product.SetName(Editor.Name);
                    product.SetPrice(price);
                    product.SetVatRate(vatRate.Value);
                    product.SetUnit(unit);
                    if(!IsPharmacy)product.SetRetailKind(unit==Unit.Piece?"labeled":"loose");
                    var adjustment = IsPharmacy || Editor.TrackExpiry ? 0m : stock - product.StockQuantity;
                    product.SetExpiryTracking(Editor.TrackExpiry);
                    product.SetSerialTracking(Editor.TrackSerial, warrantyMonths);product.SetWarrantyPolicy(Editor.WarrantyDaysForSave,Editor.WarrantyDateForSave);
                    if(DeviceTrackingAvailable)product.SetRetailDetails(Editor.Brand,Editor.Model,Editor.Sku);
                    if(!product.StockTracked&&stock!=0)throw new DomainException("Pharmacy_VerifyStockFirst");
                    if (!IsPharmacy&&!Editor.TrackExpiry&&product.StockTracked) product.SetStock(stock);
                    if (adjustment != 0m)
                        _uow.RecordMovement(new StockMovement(product.Id, product.Name, adjustment,
                            StockMovementKind.ManualAdjustment, DateTime.Now));
                    product.SetCategory(categoryId);
                    product.SetCatalogDetails(Editor.CatalogDetails);
                    product.SetImagePath(Editor.ImagePath);
                    product.SetActive(Editor.IsActive);
                    product.SetPurchaseCost(purchaseCost);
                    product.SetSupplier(Editor.SupplierId == 0 ? null : Editor.SupplierId);
                    if (assignment > 0m)
                    {
                        assigned = product.RecordOpeningBatch(Editor.BatchLot, RequireBatchExpiry(), assignment, product.SupplierId, now, fromExistingStock: true,purchaseCost:product.PurchaseCost);
                        await _uow.SaveChangesAsync(token);
                        _uow.RecordMovement(new StockMovement(product.Id, product.Name, 0m, StockMovementKind.BatchAssignment,
                            now, assignment.ToString("0.###", CultureInfo.InvariantCulture), assigned));
                    }
                }
                if(!int.TryParse(Editor.UnitsPerPackage,out var packageUnits))throw new DomainException(text["Measure_InvalidPackage"]);
                if(Editor.PackageBarcode.Length>0&&await _products.GetByBarcodeAsync(Editor.PackageBarcode,token) is{} other&&other.Id!=product.Id)throw new DomainException(text["Scanner_DuplicateBarcode"]);
                product.ConfigurePackaging(Editor.PurchaseUnit,Editor.UsesPackaging?packageUnits:1,Editor.UsesPackaging?Editor.PackageBarcode:null,Editor.UsesPackaging?ParseOptional(Editor.PackageCost):null,Editor.UsesPackaging?ParseOptional(Editor.PackagePrice):null,ParseOptional(Editor.MinimumStock));
                if(IsPharmacy)
                {
                    if(product.TrackSerial||product.HasWarranty)throw new DomainException("Pharmacy_Only");
                    if(!int.TryParse(Editor.UnitsPerStrip,out var stripUnits))throw new DomainException("Pharmacy_InvalidUnits");
                    if (Editor.MedicineUnit.Length == 0) product.LeaveSellingUnitUnspecified();
                    else
                    {
                        product.ConfigureMedicineUnits(Editor.MedicineUnit,stripUnits,ParseOptional(Editor.StripPrice));
                        product.SetDefaultSellingUnit(Editor.DefaultSellingUnit.Length==0?Editor.MedicineUnit:Editor.DefaultSellingUnit);
                    }
                    product.SetMedicineDetails(Editor.MedicineGeneric,Editor.MedicineStrength,Editor.MedicineForm,Editor.MedicineManufacturer);
                    if(Editor.MedicineReferenceId is{} referenceId)product.LinkMedicine(referenceId);
                    if(product.RequiresPrescription!=Editor.RequiresPrescription || product.RequiresDispensingReference!=Editor.RequiresDispensingReference)
                        product.ReviewDispensingRules(Editor.RequiresPrescription,Editor.RequiresDispensingReference);
                }
                if(WarehousingAvailable)
                {
                    product.SetDefaultLocation(Editor.DefaultLocationId==0?null:Editor.DefaultLocationId);
                    if(Editor.IsNew&&stock>0&&product.DefaultLocationId is int location){await _uow.SaveChangesAsync(token);await _stockLocations.PlaceReceivedAsync(product.Id,assigned?.Id,product.BaseStockQuantity,location,token);}
                }
                var aliases=Editor.AdditionalBarcodes.Where(b=>!string.IsNullOrWhiteSpace(b.Code)).ToArray();
                if(aliases.GroupBy(b=>_barcodes.Normalize(b.Code)).Any(g=>g.Count()>1))throw new DomainException("Scanner_DuplicateBarcode");
                foreach(var original in Editor.OriginalBarcodeCodes.Where(c=>!aliases.Any(b=>_barcodes.Normalize(b.Code)==c)))product.RemoveBarcode(original);
                foreach(var alias in aliases)
                {
                    var aliasCode=_barcodes.Normalize(alias.Code);
                    if(await _ledger.FindUnitAsync(aliasCode,token) is not null)throw new DomainException("Products_BarcodeNotSerial");
                    if(await _products.GetByBarcodeAsync(aliasCode,token) is{} owner&&owner.Id!=product.Id)throw new DomainException("Scanner_DuplicateBarcode");
                    if(Editor.OriginalBarcodeCodes.Contains(aliasCode)&&product.Barcodes.Any(b=>b.Code==aliasCode))product.ChangeBarcodeUnit(aliasCode,alias.Unit);
                    else product.AssociateBarcode(aliasCode,alias.Unit);
                }
                foreach(var alias in product.Barcodes)_=product.SellingUnitSize(alias.Unit);
                if(product.Sku.Length==0)product.SetRetailDetails(product.Brand,product.Model,"SKU-"+product.Id.ToString("D8",CultureInfo.InvariantCulture));
                if(Editor.IsNew&&product.TrackSerial&&stock>0)
                {
                    IReadOnlyList<UnitIdentifiers> identifiers;
                    try{identifiers=Views.SerialEntryWindow.Parse(Editor.OpeningIdentifiers);}catch(InvalidOperationException){throw new DomainException("Products_OpeningIdentifiers");}
                    if(identifiers.Count!=stock)throw new DomainException("Products_OpeningIdentifiers");
                    await _uow.SaveChangesAsync(token);await _ledger.RegisterExistingAsync(product.Id,identifiers,token);
                }
                await _ledger.ValidateProductTrackingAsync(product, token);
                await _uow.SaveChangesAsync(token);
                return product.Id;
            });
            ProductSaved = true;
            IsEditorOpen = false;
            if (!IsScannerEntry&&!_saveAndNext) await RefreshAsync();
            if(_saveAndNext&&!IsScannerEntry)
            {
                var category=Editor.CategoryId;var supplier=Editor.SupplierId;var location=Editor.DefaultLocationId;
                if(SavedProductId is{} id&&await _products.GetByIdAsync(id) is{} added){category=added.CategoryId;var row=new ProductRowViewModel(added,_lowStockThreshold);row.PropertyChanged+=SelectionChanged;Products.Add(row);}
                OpenNewProduct(null);Editor.CategoryId=category;Editor.SupplierId=supplier;Editor.DefaultLocationId=location;
                EntryFeedback=text["Settings_Saved"];
                EntrySaved?.Invoke();
            }
        }
        catch (Exception ex)
        {
            ProductError = ex is DomainException ? text[ex.Message] : text["Scanner_ProductSaveError"];
            _sound.PlayWarning();
        }
    }

    [RelayCommand]
    private void ShowDevices()
    {
        if(DeviceTrackingAvailable) new Views.SerialRecordsWindow(_ledger)
        { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
    }

    [RelayCommand]
    private async Task ShowProductDevicesAsync()
    {
        if (!DeviceTrackingAvailable || Editor.Id is not { } id) return;
        if (await _products.GetByIdAsync(id) is { } product)
            new Views.SerialRecordsWindow(_ledger, product) { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog();
    }

    [RelayCommand]
    private async Task ProductSalesAsync(int? productId)
    {
        if ((productId ?? Editor.Id) is not int id || InAppDialog.IsOpen) return;
        try
        {
            await Views.HistoryTable.ShowProductSalesAsync(_saleSnapshots, id, IsPharmacy, DeviceTrackingAvailable, CanManageStock);
        }
        catch (Exception) { ProductError=LocalizationManager.Instance["Reports_LoadError"]; }
    }

    private DateOnly RequireBatchExpiry() => Editor.BatchExpiry is { } expiry
        ? DateOnly.FromDateTime(expiry) : throw new DomainException(LocalizationManager.Instance["Batch_ExpiryRequired"]);

    [RelayCommand]
    private async Task ViewBatchesAsync()
    {
        if (Editor.Id is not { } id || await _products.GetCurrentForRegisterAsync(id) is not { } product) return;
        _scanner.WhileScanPaused(() => new Views.InventoryBatchesWindow(product,IsPharmacy?async(id,reason,hold)=>{await _pharmacyInventory.SetBatchHoldAsync(id,reason,hold);product.Batches.Single(b=>b.Id==id).SetHold(hold?reason:"");}:null)
            { Owner = System.Windows.Application.Current.MainWindow }.ShowDialog());
        await RefreshAsync();
    }

    [RelayCommand]
    private void DownloadProductTemplate()
    {
        if (_importDialogOpen) return;
        _importDialogOpen = true;
        UpdateInventoryWorkflow();
        try { BulkFiles.SaveTemplate("POS Products.csv", BulkRecordService.ProductTemplate); }
        catch (Exception error) when (error is System.IO.IOException or UnauthorizedAccessException) { ImportError = error.Message; }
        finally
        {
            _importDialogOpen = false;
            UpdateInventoryWorkflow();
        }
    }

    [RelayCommand]private Task ImportProductsAsync()=>QuickEntryCommand.ExecuteAsync(null);

    [RelayCommand]
    private void EditCategories()
    {
        NewCategory();
        IsCategoryEditorOpen = true;
    }

    [RelayCommand]
    private void NewCategory()
    {
        SelectedCategory = null;
        LoadCategory(null);
    }

    partial void OnSelectedCategoryChanged(Category? value) => LoadCategory(value);

    private void LoadCategory(Category? category)
    {
        CategoryVat=(category?.DefaultVatRate*100m)?.ToString(CultureInfo.InvariantCulture)??"";
        CategoryMinimum=category?.DefaultMinimumStock?.ToString(CultureInfo.InvariantCulture)??"";
        CategoryExpiry=category?.DefaultTrackExpiry;CategorySerial=category?.DefaultTrackSerial;
        CategoryName = category?.Name ?? string.Empty;
        var color = CategoryColorConverter.Brush(category?.ColorHex, category?.Id ?? 5).Color;
        CategoryColor = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        CategoryImagePreview = null;
        _categoryImageSource = null;
        _categoryImageChanged = false;
        if (_storage.CategoryImagePath(category?.ImageFileName) is { } path)
        {
            try { CategoryImagePreview = PosStorage.ReadCategoryThumbnail(path); }
            catch (Exception) { }
        }
        CategoryError = null;
    }

    [RelayCommand]
    private void BrowseCategoryImage()
    {
        var dialog = new OpenFileDialog
        {
            Title = LocalizationManager.Instance["Category_ChooseImage"],
            Filter = "PNG, JPG, BMP, GIF|*.png;*.jpg;*.jpeg;*.bmp;*.gif"
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            CategoryImagePreview = PosStorage.ReadCategoryThumbnail(dialog.FileName);
            _categoryImageSource = dialog.FileName;
            _categoryImageChanged = true;
            CategoryError = null;
        }
        catch (Exception)
        {
            CategoryError = LocalizationManager.Instance["Category_ImageError"];
        }
    }

    [RelayCommand]
    private void RemoveCategoryImage()
    {
        CategoryImagePreview = null;
        _categoryImageSource = null;
        _categoryImageChanged = true;
        CategoryError = null;
    }

    [RelayCommand]
    private void CloseCategoryEditor() => IsCategoryEditorOpen = false;

    [RelayCommand]
    private async Task SaveCategoryAsync()
    {
        if (!CanManageStock) return;
        var text = LocalizationManager.Instance;
        var name = CategoryName.Trim();
        var id = SelectedCategory?.Id;
        var color = CategoryColor;
        var imageChanged = _categoryImageChanged;
        var imageSource = _categoryImageSource;
        if (name.Length == 0)
        {
            CategoryError = text["Category_NameRequired"];
            return;
        }

        try
        {
            var current = await _categories.GetAllAsync();
            if (current.Any(c => c.Id != id && string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
            {
                CategoryError = text["Category_Duplicate"];
                return;
            }

            var importedFile = imageChanged ? _storage.ImportImage(imageSource) : null;
            await _uow.ExecuteInTransactionAsync(async token =>
            {
                var category = id is { } key
                    ? await _categories.GetByIdAsync(key, token) ?? throw new DomainException(text["Category_SaveError"])
                    : new Category(name);
                category.Rename(name);
                category.SetColor(color);
                category.ConfigureDefaults(ParseOptional(CategoryVat)/100m,CategoryExpiry,CategorySerial,ParseOptional(CategoryMinimum));
                if (imageChanged) category.SetImage(importedFile);
                if (id is null) await _categories.AddAsync(category, token);
                await _uow.SaveChangesAsync(token);
                return category;
            });
        }
        catch (Exception)
        {
            CategoryError = text["Category_SaveError"];
            return;
        }
        IsCategoryEditorOpen = false;
        await RefreshAsync();
    }

    [RelayCommand]
    private async Task RestockAsync()
    {
        if (!CanManageStock) return;
        if (Editor.IsNew || !decimal.TryParse(RestockAmount.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var amount) || amount <= 0)
            return;
        try
        {
            var product = await _products.GetByIdAsync(Editor.Id!.Value)
                          ?? throw new DomainException("Product not found.");
            await _inventory.RestockAsync(product.Id, amount);
            Editor.Load(product);
            RestockAmount = string.Empty;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Error(ex.Message);
        }
    }

    [RelayCommand]
    private async Task DeleteAsync(ProductRowViewModel? row)
    {
        if (row is null) return;
        if (!Views.NoticeDialog.ConfirmDelete($"{row.Name}?", LocalizationManager.Instance["Common_Delete"])) return;
        try
        {
            await _inventory.DeleteProductsAsync(new[] { row.Id });
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Error(ex.Message);
        }
    }

    [RelayCommand]
    private void SelectVisible()
    {
        foreach (var row in VisibleProducts.Cast<ProductRowViewModel>())
            row.IsSelected = true;
    }

    [RelayCommand(CanExecute = nameof(HasSelection))]
    private void ClearSelection()
    {
        foreach (var row in Products)
            row.IsSelected = false;
    }

    private bool HasVisibleProducts() => !VisibleProducts.IsEmpty;

    [RelayCommand(CanExecute = nameof(HasVisibleProducts))]
    private void ToggleVisibleSelection()
    {
        if (VisibleSelectionState == true) ClearSelection();
        else SelectVisible();
    }

    [RelayCommand(CanExecute = nameof(HasBulkSelection))]
    private void OpenBulkEdit()
    {
        BulkPrice = BulkStock = BulkVatPercent = string.Empty;
        BulkCategoryId = 0;
        IsBulkEditorOpen = true;
    }

    [RelayCommand]
    private void CancelBulkEdit() => IsBulkEditorOpen = false;

    [RelayCommand]
    private async Task ApplyBulkEditAsync()
    {
        try
        {
            var change = new ProductBatchUpdate(
                ParseOptional(BulkPrice), ParseOptional(BulkStock),
                ParseOptional(BulkVatPercent) / 100m,
                BulkCategoryId == 0 ? null : BulkCategoryId);
            if (change is { Price: null, Stock: null, VatRate: null, CategoryId: null })
            {
                Error(LocalizationManager.Instance["Bulk_ChangeRequired"]);
                return;
            }

            await _inventory.UpdateProductsAsync(SelectedIds(), change);
            IsBulkEditorOpen = false;
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Error(ex.Message);
        }
    }

    [RelayCommand(CanExecute = nameof(HasBulkSelection))]
    private async Task DeleteSelectedAsync()
    {
        var ids = SelectedIds();
        var text = LocalizationManager.Instance;
        if (!Views.NoticeDialog.ConfirmDelete(text.Format("Bulk_ConfirmDelete", ids.Length), text["Bulk_Delete"])) return;

        try
        {
            await _inventory.DeleteProductsAsync(ids);
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            Error(ex.Message);
        }
    }

    private void SelectionChanged(object? sender, PropertyChangedEventArgs e) => UpdateSelection();

    private void UpdateSelection()
    {
        OnPropertyChanged(nameof(SelectionText));
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(HasBulkSelection));
        OnPropertyChanged(nameof(VisibleSelectionState));
        ToggleVisibleSelectionCommand.NotifyCanExecuteChanged();
        ClearSelectionCommand.NotifyCanExecuteChanged();
        OpenBulkEditCommand.NotifyCanExecuteChanged();
        DeleteSelectedCommand.NotifyCanExecuteChanged();
    }

    private int[] SelectedIds() => Products.Where(row => row.IsSelected).Select(row => row.Id).ToArray();

    private static decimal? ParseOptional(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return decimal.TryParse(value, NumberStyles.Number & ~NumberStyles.AllowThousands, CultureInfo.InvariantCulture, out var number)
            ? number : throw new DomainException(LocalizationManager.Instance["Bulk_NumberFormat"]);
    }

    [RelayCommand]
    private async Task PrintLabelsAsync()
    {
        if (Products.Count == 0) return;
        try
        {
            var items = Products.Select(r => r.Product).ToList();
            var path = _storage.ChoosePdfPath($"ShelfLabels_{DateTime.Now:yyyyMMdd}.pdf");
            if (path is null) return;

            await _labels.SavePdfAsync(items, path);
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path) { UseShellExecute = true }); }
            catch { /* no viewer */ }
        }
        catch (Exception ex)
        {
            Error(ex.Message);
        }
    }

    private static decimal ParseDecimal(string s) =>
        decimal.TryParse((s ?? string.Empty).Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out var v)
            ? v : throw new DomainException(LocalizationManager.Instance["Common_InvalidNumber"]);

    private void Error(string msg)
    {
        _sound.PlayWarning();
        Views.NoticeDialog.Show(msg, LocalizationManager.Instance["Common_Error"]);
    }
}
