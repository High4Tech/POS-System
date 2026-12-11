using System.Collections.ObjectModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SupermarketPos.Application.Abstractions;
using SupermarketPos.Application.Services;
using SupermarketPos.Domain.Entities;
using SupermarketPos.Domain.Common;
using SupermarketPos.Domain.Pricing;
using SupermarketPos.Infrastructure.Scanning;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.Views;

namespace SupermarketPos.Wpf.ViewModels;

public sealed partial class PosViewModel : ObservableObject
{
    private readonly IProductRepository _products;
    private readonly ICategoryRepository _categoryRepo;
    private readonly IBarcodeService _barcode;
    private readonly ISaleService _sales;
    private readonly ReceiptPreviewDialog _receipts;
    private readonly IAuthService _auth;
    private readonly RegisterBarcodeLookup _lookup;
    private readonly ScannerController _scanner;
    private readonly ProductsViewModel _productEditor;
    private readonly ScannerFeedback _sound;
    private readonly PosStorage _storage;
    private readonly StockAlertsViewModel _alerts;
    private readonly StoreProfile _profile;
    private readonly ISaleRepository _saleHistory;
    private readonly ITradeLedger _ledger;
    private readonly IBusinessSetup _businessSetup;
    private readonly MedicineCatalogService _medicineCatalog;
    private readonly PharmacyInventory _pharmacyInventory;
    private readonly StockLocationService _stockLocations;

    private readonly Cart _cart = new();

    public PosViewModel(IProductRepository products, ICategoryRepository categoryRepo, IBarcodeService barcode,
                        ISaleService sales, ReceiptPreviewDialog receipts, IAuthService auth, RegisterBarcodeLookup lookup,
                        ScannerController scanner, ProductsViewModel productEditor, ScannerFeedback sound, PosStorage storage,
                        StockAlertsViewModel alerts, StoreProfile profile, ISaleRepository saleHistory, ITradeLedger ledger,IBusinessSetup businessSetup,MedicineCatalogService medicineCatalog,PharmacyInventory pharmacyInventory,StockLocationService stockLocations, SaleHistory history, InvoiceMarginService margin,
                        SupermarketPos.Infrastructure.Commercial.ProtectedLocalStore draftStorage,RetailInventory retailInventory,RetailReferenceCatalog retailCatalog,RetailCheckout retailCheckout,DigitalServiceLedger digitalLedger)
    {
        _products = products;
        _retailInventory=retailInventory;_retailCatalog=retailCatalog;_retailCheckout=retailCheckout;_digitalLedger=digitalLedger;
        _customerHistory = history;
        _margin = margin;
        _draftStorage = draftStorage;
        Customer.PropertyChanged += (_, _) => RefreshCustomerSummary();
        _categoryRepo = categoryRepo;
        _barcode = barcode;
        _sales = sales;
        _receipts = receipts;
        _auth = auth;
        _lookup = lookup;
        _scanner = scanner;
        _productEditor = productEditor;
        _sound = sound;
        _storage = storage;
        _alerts = alerts;
        _profile = profile;
        _saleHistory = saleHistory;
        _ledger = ledger;
        _businessSetup=businessSetup;
        _medicineCatalog=medicineCatalog;_pharmacyInventory=pharmacyInventory;_stockLocations=stockLocations;
        _registerPreferences=new(storage,"register-view.json");_registerList=_registerPreferences.Read()?.List??false;_registerSort=_registerPreferences.Read()?.Sort??"name";
        Recalculate();
    }

    public ObservableCollection<CartLineViewModel> Lines { get; } = new();
    public ObservableCollection<RegisterProductTile> ProductTiles { get; } = new();
    public ObservableCollection<CategoryTileViewModel> Categories { get; } = new();
    public ObservableCollection<VatLineViewModel> VatBreakdown { get; } = new();
    private Dictionary<int,MedicineMatch> _registerMetadata=[];

    [ObservableProperty] private int _selectedCategoryId;

    partial void OnSelectedCategoryIdChanged(int value)
    {
        foreach (var category in Categories)
            category.IsSelected = category.Category.Id == value;
    }

    /// <summary>Loads the colorful category tiles; called when navigating to the POS screen.</summary>
    public async Task InitializeAsync()
    {
        Customer.SetExisting(await _saleHistory.GetCustomerSalesAsync());
        _business=(await _businessSetup.LoadAsync()).Profile;OnPropertyChanged(nameof(IsPharmacy));OnPropertyChanged(nameof(ShowProductImages));OnPropertyChanged(nameof(EnableLooseGoods));OnPropertyChanged(nameof(EnablePackagedUnits));OnPropertyChanged(nameof(EnableGoodsPanel));OnPropertyChanged(nameof(EnableDigitalServices));OnPropertyChanged(nameof(EnableMobileRecharge));
        _serviceProviders=await _digitalLedger.ProvidersAsync();_servicePackages=await _digitalLedger.PackagesAsync();
        foreach(var line in Lines)line.SetServiceOptions(_serviceProviders,_servicePackages);
        if(IsPharmacy&&PharmacyWorkspace is null)
        {
            PharmacyWorkspace=new PharmacySalePanel(_medicineCatalog,_pharmacyInventory,_products,_stockLocations,AddMedicineAsync);
            PharmacyWorkspace.PendingChanged+=UpdateScanWorkflow;
            PharmacyWorkspace.Search.Input.SetBinding(System.Windows.Controls.TextBox.TextProperty,new System.Windows.Data.Binding(nameof(SearchText)){Source=this,Mode=System.Windows.Data.BindingMode.TwoWay,UpdateSourceTrigger=System.Windows.Data.UpdateSourceTrigger.PropertyChanged});
            PharmacyWorkspace.Search.Selected+=async match=>await SelectMedicineAsync(match);
            PharmacyWorkspace.Search.BarcodeSubmitted+=async code=>{await _scanner.DispatchPhysicalAsync(code);};
        }
        if(PharmacyWorkspace is not null)PharmacyWorkspace.WarehousingAvailable=_business.WarehousingAvailable;
        var cats = await _categoryRepo.GetAllAsync();
        var allProducts = await _products.GetAllAsync();
        var digitalCategories = allProducts.Where(p=>p.Kind=="digital").Select(p=>p.CategoryId).Except(allProducts.Where(p=>p.Kind!="digital").Select(p=>p.CategoryId)).ToHashSet();
        Categories.Clear();
        var i = 0;
        foreach (var c in cats.Where(c=>!digitalCategories.Contains(c.Id)))
            Categories.Add(new CategoryTileViewModel(c, i++, _storage.CategoryImagePath(c.ImageFileName))
                { IsSelected = c.Id == SelectedCategoryId });
        foreach (var line in Lines)
            line.UpdateAvailability(line.Line.Product.Id==0?line.Line.Product:await _products.GetCurrentForRegisterAsync(line.Line.Product.Id));
        _registerProducts=allProducts.Where(p=>p.IsActive&&p.Kind!="digital").ToArray();
        _registerMetadata=IsPharmacy||_business.WarehousingAvailable?await _medicineCatalog.DescribeAsync(_registerProducts):[];
        if(!_business.WarehousingAvailable)_registerMetadata=_registerMetadata.ToDictionary(p=>p.Key,p=>p.Value with{Locations=""});
        if(!Categories.Any(tile=>tile.IsSelected))SelectedCategoryId=0;
        ApplyRegisterFilter();
    }

    [RelayCommand]
    private Task SelectCategory(CategoryTileViewModel? tile)
    {
        if (tile is null || !CanReadBarcode()) return Task.CompletedTask;
        if (SelectedCategoryId == tile.Category.Id)
        {
            SelectedCategoryId = 0;
            ApplyRegisterFilter();
            Status = null;
            return Task.CompletedTask;
        }

        _readingBarcode = true;
        NotifyPaymentAvailability();
        try
        {
            var items = _registerProducts.Where(p=>p.CategoryId==tile.Category.Id).ToArray();
            if (!CanKeepScan()) return Task.CompletedTask;
            SelectedCategoryId = tile.Category.Id;
            SearchText = string.Empty;
            ShowProductTiles(items);
            Status = items.Length == 0 ? Text["Pos_NotFound"] : null;
        }
        finally
        {
            _readingBarcode = false;
            NotifyPaymentAvailability();
        }
        return Task.CompletedTask;
    }

    [ObservableProperty] private string _searchText = string.Empty;
    [ObservableProperty] private bool _showResults;
    [ObservableProperty] private string? _status;

    [ObservableProperty] private string _grossTotalText = MoneyText.Format(0m);
    [ObservableProperty] private string _netTotalText = MoneyText.Format(0m);
    [ObservableProperty] private string _vatTotalText = MoneyText.Format(0m);
    [ObservableProperty] private string _itemCountText = "0";

    // Cart discount inputs
    [ObservableProperty] private string _cartDiscountPercent = string.Empty;
    [ObservableProperty] private string _cartDiscountAmount = string.Empty;
    [ObservableProperty] private string? _cartDiscountText;

    // Payment overlay
    [ObservableProperty] private bool _isPaymentOpen;
    public CustomerFieldsViewModel Customer { get; } = new();
    [ObservableProperty] private bool _isCash = true;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCardInstructions))]
    private bool _isCredit;
    [ObservableProperty] private string _creditPaidNow = "0";
    partial void OnCreditPaidNowChanged(string value) => OnPropertyChanged(nameof(CreditBalanceSummary));
    [ObservableProperty] private DateTime? _creditDueDate;
    [ObservableProperty] private string _creditNote="";
    public bool ShowCardInstructions => !IsCash && !IsCredit;
    partial void OnIsCashChanged(bool value) => OnPropertyChanged(nameof(ShowCardInstructions));
    [ObservableProperty] private string _tendered = string.Empty;
    [ObservableProperty] private string _changeText = MoneyText.Format(0m);

    public bool IsCashCollection=>CurrentGross>=0;
    public string CashChangeLabel=>Text[IsCashCollection?"Pos_Change":"Retail_CashPayout"];
    private decimal CurrentGross => PricingService.GrossTotal(_cart.GoodsOnly())+Lines.Where(l=>l.IsFinancialService).Sum(l=>l.ServiceCash);

    private void ShowProductTiles(IReadOnlyList<Product> products)
    {
        ProductTiles.Clear();
        foreach (var product in products)
            ProductTiles.Add(new RegisterProductTile(product, QuantityInCart(product.Id),_registerMetadata.GetValueOrDefault(product.Id),IsPharmacy));
        ShowResults = ProductTiles.Count > 0;
        OnPropertyChanged(nameof(CollectionTitle));
        OnPropertyChanged(nameof(CollectionCount));
        ProductPage=0;OnPropertyChanged(nameof(CardTiles));OnPropertyChanged(nameof(HasProductPages));OnPropertyChanged(nameof(ProductPageText));
    }

    // ---------- adding products ----------

    [RelayCommand]
    private async Task SubmitSearchAsync()
    {
        if(CanQuickAddProduct){await QuickAddProductAsync();return;}
        var input = _barcode.Normalize(SearchText);
        if (input.Length == 0 || !CanReadBarcode()) return;
        _readingBarcode = true;
        NotifyPaymentAvailability();
        try
        {
            var gs1 = Gs1Barcode.IsMarked(SearchText, null) ? Gs1Barcode.Parse(SearchText, Today) : null;
            if (gs1 is null && Gs1Barcode.IsMarked(SearchText, null))
            {
                Status = Text["Batch_InvalidBarcode"];
                _sound.PlayWarning();
                return;
            }
            var match = gs1 is null ? await _lookup.FindAsync(input) : await _lookup.FindGs1Async(gs1);
            if (!CanKeepScan()) return;
            if (match is null && gs1 is null && await _ledger.FindUnitAsync(input) is not null)
            {
                await ApplyBarcodeAsync(null, input);
                return;
            }
            if (match is not null || gs1 is not null)
            {
                await ApplyBarcodeAsync(match, gs1?.Gtin ?? input, gs1: gs1);
                return;
            }

            var matches = await _products.SearchByNameAsync(input);
            if (!CanKeepScan()) return;
            if (matches.Count == 1)
            {
                var selected = await _products.GetCurrentForRegisterAsync(matches[0].Id);
                if (CanKeepScan())
                    await ApplyBarcodeAsync(selected is null ? null : new BarcodeMatch(selected, null), input);
            }
            else
            {
                if (matches.Count > 0 || SelectedCategoryId == 0)
                {
                    SelectedCategoryId = 0;
                    ShowProductTiles(matches);
                }
                if (matches.Count == 0 && input.Length is >= 4 and <= 64 &&
                    input.Any(char.IsAsciiDigit) && !input.Any(char.IsWhiteSpace))
                    await ApplyBarcodeAsync(null, input);
                else
                    Status = matches.Count == 0 ? Text["Pos_NotFound"] : null;
            }
        }
        finally
        {
            _readingBarcode = false;
            NotifyPaymentAvailability();
        }
    }

    public event Action<CartLineViewModel>? ManualProductAdded;
    [RelayCommand]
    private async Task AddFromResultsAsync(Product? product)
    {
        if (product is null || !CanReadBarcode()) return;
        _readingBarcode = true;
        NotifyPaymentAvailability();
        try
        {
            var current = await _products.GetCurrentForRegisterAsync(product.Id);
            if (CanKeepScan())
            {
                if (current is null)
                {
                    Status = StockWarning = Text.Format("Scanner_Inactive", product.Name);
                    _sound.PlayWarning();
                }
                else
                {
                    await ApplyBarcodeAsync(new BarcodeMatch(current, null), product.Barcode);
                    if (SelectedCartLine is { } line && line.Line.Product.Id == product.Id)
                        ManualProductAdded?.Invoke(line);
                }
            }
        }
        finally
        {
            _readingBarcode = false;
            NotifyPaymentAvailability();
        }
    }

    [RelayCommand]
    private void DecreaseFromResults(Product? product)
    {
        if (product is null || !CanReadBarcode() || FindCartLine(product.Id) is not { } line) return;
        if (line.Quantity <= 1m) RemoveLine(line);
        else line.Quantity -= 1m;
        Status = null;
    }

    private void AddProduct(Product product, decimal? quantity, InventoryBatch? batch, string? serial,bool packaged=false,string? sellingUnit=null)
    {
        var qty = quantity ?? (product.Unit == Domain.Common.Unit.Kilogram ? 1.000m : 1m);
        var unit=sellingUnit??(IsPharmacy?packaged?product.PurchaseUnit:quantity.HasValue?product.SellingUnit:product.DefaultSellingUnit:null);
        if(IsPharmacy&&quantity is null)qty=product.SellingUnitSize(unit!);
        var added = _cart.AddOrIncrement(product, qty, batch, serial,packaged,medicineUnit:unit,merge:!product.IsFinancialService);
        if (Lines.FirstOrDefault(item => ReferenceEquals(item.Line, added)) is { } existing)
            existing.Refresh();
        else Lines.Add(CreateCartLine(added));

        SelectedCartLine = Lines.First(item => ReferenceEquals(item.Line, added));
        Status = null;
        Recalculate();
    }

    private bool ApproveCartQuantity(CartLineViewModel line, decimal quantity)
    {
        if (quantity <= 0m || line.Line.SerialNumber is not null && quantity != (line.Line.IsPackage?line.Line.PackageSize:1m)) return false;
        if(!line.Line.Product.StockTracked&&line.IsAvailable)return true;
        if (quantity < line.Line.Quantity)
        {
            StockWarning = null;
            return true;
        }
        var other = QuantityInCart(line.Line.Product.Id, line.Line.BatchId) - line.Line.Quantity;
        var sourceOther=Lines.Where(l=>!ReferenceEquals(l,line)&&l.Line.Product.Id==line.Line.Product.Id&&l.Line.BatchId==line.Line.BatchId&&l.Line.LocationId==line.Line.LocationId).Sum(l=>l.Line.Quantity);
        if (line.IsAvailable && CartStock.CanAdd(line.AvailableStock, other, quantity)&&(line.LocationStock is null||CartStock.CanAdd(line.LocationStock.Value,sourceOther,quantity)))
        {
            StockWarning = other + quantity == line.AvailableStock ? Text.Format("Scanner_LastStock", line.Name) : null;
            return true;
        }
        StockWarning = !line.IsAvailable ? Text.Format("Scanner_Inactive", line.Name)
            : Text.Format("Scanner_StockQuantity", line.Name, line.AvailableStock);
        _sound.PlayWarning();
        return false;
    }

    [RelayCommand]
    private void RemoveLine(CartLineViewModel? line)
    {
        if (line is null) return;
        _cart.Remove(line.Line);
        Lines.Remove(line);
          if (_cart.IsEmpty) { Customer.Load(null); _checkoutId = Guid.NewGuid(); }
        StockWarning = null;
        Recalculate();
    }

    // ---------- discounts ----------

    [RelayCommand]
    private void ApplyCartDiscount()
    {
        Discount? discount = null;
        if (TryParse(CartDiscountPercent, out var pct) && pct > 0)
            discount = new PercentageDiscount(pct / 100m);
        else if (TryParse(CartDiscountAmount, out var amt) && amt > 0)
            discount = new FixedAmountDiscount(amt);

        _cart.ApplyCartDiscount(discount);
        CartDiscountText = discount?.Describe();
        Recalculate();
    }

    private bool _clearConfirmation;
    private bool CanClearCart() => !InAppDialog.IsOpen&&!_cart.IsEmpty&&!_clearConfirmation&&!_checkoutBusy && !IsPaymentOpen && !_readingBarcode && !IsAddingScannedProduct;

    [RelayCommand(CanExecute = nameof(CanClearCart))]
    private async Task ClearCartAsync()
    {
        if(!CanClearCart())return;_clearConfirmation=true;UpdateScanWorkflow();NotifyPaymentAvailability();Action close=()=>{};
        try
        {
            var body=new System.Windows.Controls.StackPanel{VerticalAlignment=System.Windows.VerticalAlignment.Center};body.Children.Add(new System.Windows.Controls.TextBlock{Text=Text["Pos_ConfirmClear"],TextWrapping=System.Windows.TextWrapping.Wrap,Margin=new System.Windows.Thickness(8)});
            var actions=new System.Windows.Controls.WrapPanel();actions.Children.Add(BusinessForm.Button("Common_Cancel",(_,_)=>close(),"GhostButton"));actions.Children.Add(BusinessForm.Button("Pos_Clear",(_,_)=>{CancelBatch();PharmacyWorkspace?.CancelEntry();Status=null;ResetCart();close();},"DangerButton"));body.Children.Add(actions);
            await InAppDialog.ShowAsync(body,c=>close=c);
        }
        finally{_clearConfirmation=false;UpdateScanWorkflow();NotifyPaymentAvailability();}
    }

    private void ResetCart()
    {
        _checkoutId = Guid.NewGuid();
        _cart.Clear();
        Lines.Clear();
        Customer.Load(null);
        StockWarning = null;
        CartDiscountPercent = string.Empty;
        CartDiscountAmount = string.Empty;
        CartDiscountText = null;
        Recalculate();
    }

    // ---------- payment ----------

    private bool CanOpenPayment() => System.Windows.Application.Current.MainWindow?.DataContext is not MainViewModel { IsReadOnly: true } &&
        !InAppDialog.IsOpen&&PharmacyWorkspace?.HasPendingEntry!=true&&!_clearConfirmation&&!_cart.IsEmpty && !_readingBarcode && !IsAddingScannedProduct && BatchPrompt is null &&
        !_checkoutBusy && !Lines.Any(line => line.HasInvalidQuantity||line.HasInvalidPrice||line.HasInvalidTax||line.HasInvalidName);
    private bool CanStartPayment()=>!IsPaymentOpen&&CanOpenPayment();

    [RelayCommand(CanExecute = nameof(CanStartPayment))]
    private void OpenCash()
    {
        if (!CanStartPayment()) return;
        IsCash = true;
        IsCredit = false;
        Customer.IncludeDetails = false;
        Tendered = Math.Max(0,CurrentGross).ToString("0.00", CultureInfo.InvariantCulture);
        UpdateChange();
        IsPaymentOpen = true;
    }

    [RelayCommand(CanExecute = nameof(CanStartPayment))]
    private void OpenCard()
    {
        if (!CanStartPayment()) return;
        if(Lines.Any(l=>l.IsFinancialService)){Status=Text["Retail_ServiceCashOnly"];return;}
        IsCash = false;
        IsCredit = false;
        Customer.IncludeDetails = false;
        IsPaymentOpen = true;
    }

    [RelayCommand(CanExecute = nameof(CanStartPayment))]
    private void OpenCredit()
    {
        if (!CanStartPayment()) return;
        if(Lines.Any(l=>l.IsFinancialService)){Status=Text["Retail_ServiceCashOnly"];return;}
        IsCash = false;
        IsCredit = true;
        CreditPaidNow = "0";
        CreditDueDate=null;CreditNote="";
        Customer.IncludeDetails = false;
        IsPaymentOpen = true;
    }

    [RelayCommand]
    private void CancelPayment() => IsPaymentOpen = false;

    partial void OnTenderedChanged(string value) => UpdateChange();

    private void UpdateChange()
    {
        var change = TryParse(Tendered, out var t) ? t - CurrentGross : 0m;
        ChangeText = MoneyText.Format(change < 0 ? 0m : change);
    }

    [RelayCommand]
    private async Task CompletePaymentAsync()
    {
        if (!CanOpenPayment() || _auth.CurrentUser is null) return;
        var total = CurrentGross;
        _checkoutBusy = true;
        UpdateScanWorkflow();

        try
        {
            if(IsPharmacy)await CompletePendingMedicineSetupAsync();
            var servicePayments=new List<RetailServicePayment>();
            foreach(var line in Lines.Where(l=>l.IsFinancialService))
            {try{line.EditError=null;servicePayments.Add(line.BuildServicePayment());}catch(DomainException e){line.EditError=Text[e.Message];throw;}}
            Payment? payment = total<0?null:IsCredit ? new CreditPayment(total, ParseOrThrow(CreditPaidNow),CreditDueDate,CreditNote) : IsCash
                ? new CashPayment(total, ParseOrThrow(Tendered))
                : new CardPayment(total);

            var result=IsPharmacy?new RetailCheckoutResult(await _sales.CheckoutAsync(_cart,payment!,_auth.CurrentUser,customer:Customer.Build(),checkoutId:_checkoutId),[]):
                await _retailCheckout.CheckoutAsync(_cart,payment,IsCash?ParseOrThrow(Tendered):0,_auth.CurrentUser,Customer.Build(),_checkoutId,servicePayments);
            var sale=result.Sale;
            IsPaymentOpen = false;
            Status = sale is null?Text["Service_Saved"]:LocalizationManager.Instance.Format("Msg_SaleComplete", sale.ReceiptNo);
            ResetCart();

            await _alerts.RefreshAsync();
            Customer.SetExisting(await _saleHistory.GetCustomerSalesAsync());
            await InitializeAsync();
            if(sale is not null)await _receipts.ShowAsync(sale);
            var postings=(await _digitalLedger.PostingsAsync()).ToDictionary(p=>p.TransactionId);
            foreach(var service in result.Services.Where(t=>t.Status=="Confirmed"))await _receipts.ShowServiceAsync(service,postings[service.Id],_business);
        }
        catch (Exception ex)
        {
            _sound.PlayWarning();
            NoticeDialog.Show(ex is Domain.Common.DomainException or Infrastructure.Commercial.CommercialException ? Text[ex.Message] : ex.Message, Text["Common_Error"]);
        }
        finally
        {
            _checkoutBusy = false;
            UpdateScanWorkflow();
        }
    }

    // ---------- recompute ----------

    private void Recalculate()
    {
        OnPropertyChanged(nameof(ShowPendingTax));
        var summary = PricingService.Summarize(_cart.GoodsOnly());
        GrossTotalText = MoneyText.Format(CurrentGross);
        OnPropertyChanged(nameof(IsCashCollection));OnPropertyChanged(nameof(CashChangeLabel));
        OnPropertyChanged(nameof(CreditBalanceSummary));
        NetTotalText = MoneyText.Format(summary.NetTotal);
        VatTotalText = MoneyText.Format(summary.VatTotal);
        ItemCountText = _cart.ItemCount.ToString("0.###", CultureInfo.InvariantCulture);
        foreach (var tile in ProductTiles)
            tile.CartQuantity = QuantityInCart(tile.Product.Id);

        VatBreakdown.Clear();
        foreach (var g in summary.VatBreakdown)
            VatBreakdown.Add(new VatLineViewModel(g));

        NotifyPaymentAvailability();
        UpdateChange();
    }

    private static bool TryParse(string? s, out decimal value) =>
        decimal.TryParse((s ?? string.Empty).Replace(',', '.'), NumberStyles.Any,
            CultureInfo.InvariantCulture, out value);

    private static decimal ParseOrThrow(string s) =>
        TryParse(s, out var v) ? v : throw new SupermarketPos.Domain.Common.DomainException(LocalizationManager.Instance["Common_InvalidNumber"]);
}

public sealed class VatLineViewModel
{
    public VatLineViewModel(VatGroup g)
    {
        RateText = $"{g.Rate * 100:0.####}%";
        NetText = MoneyText.Format(g.Net);
        VatText = MoneyText.Format(g.Vat);
    }

    public string RateText { get; }
    public string NetText { get; }
    public string VatText { get; }
}

public sealed partial class RegisterProductTile(Product product, decimal cartQuantity,MedicineMatch? medicine=null,bool pharmacy=false) : ObservableObject
{
    [ObservableProperty] private bool _searchSelected;
    public Product Product => product;
    public string Details=>pharmacy?string.Join(" · ",new[]{medicine?.Strength??product.MedicineStrength,medicine?.Formulation??product.MedicineForm}.Where(s=>s.Length>0)):product.Category?.Name??"";
    public string LocationText=>medicine?.Locations??"";
    public string PriceText=>pharmacy?(product.SellingPriceFor(product.DefaultSellingUnit) is>0?MoneyText.Format(product.SellingPriceFor(product.DefaultSellingUnit)!.Value):LocalizationManager.Instance["Pharmacy_MissingPrice"]):MoneyText.Format(product.UnitPrice);
    public string StockText=>!product.StockTracked?LocalizationManager.Instance["Pharmacy_StockUntracked"]:$"{product.AvailableForSale(DateOnly.FromDateTime(DateTime.Today)):0.###} {LocalizationManager.Instance[product.Unit==Unit.Kilogram?"Unit_Kg":product.Unit==Unit.Litre?"Measure_litre":"Measure_"+product.SellingUnit]}";
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasCartQuantity))]
    private decimal _cartQuantity = cartQuantity;

    public bool HasCartQuantity => CartQuantity > 0;
}

public sealed partial class CategoryTileViewModel : ObservableObject
{
    [ObservableProperty] private bool _isSelected;
    public Category Category { get; }
    public System.Windows.Media.Brush Color { get; }
    public string? ImagePath { get; }

    public CategoryTileViewModel(Category category, int index, string? imagePath)
    {
        Category = category;
        Color = CategoryColorConverter.TileBrush(category.ColorHex, index);
        ImagePath = imagePath;
    }

    public string Name => Category.Name;
}
