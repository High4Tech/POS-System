using CommunityToolkit.Mvvm.ComponentModel;
namespace SupermarketPos.Wpf.ViewModels;
public sealed partial class ProductEntryRow:ObservableObject
{
    public Guid EntryId{get;set;}=Guid.NewGuid();
    public string CatalogKey{get;set;}="";
    public int? MedicineReferenceId{get;set;}
    public SupermarketPos.Domain.Entities.MedicineMatch? Medicine{get;set;}
    public int SupplierId{get;set;}
    public int LocationId{get;set;}
    [ObservableProperty]private string _name="";
    [ObservableProperty]private string _barcode="";
    [ObservableProperty]private string _category="";
    [ObservableProperty]private string _price="";
    [ObservableProperty]private string _cost="";
    [ObservableProperty]private string _stock="";
    [ObservableProperty]private string _unit="piece";
    [ObservableProperty]private string _vat="";
    [ObservableProperty]private string _lot="";
    [ObservableProperty]private string _expiry="";
    [ObservableProperty]private string _packageSize="";
    [ObservableProperty]private string _packageUnit="pack";
    [ObservableProperty]private string _packagePrice="";
    [ObservableProperty]private string _packageCost="";
    [ObservableProperty]private string _packageBarcode="";
    [ObservableProperty]private string _stripSize="1";
    [ObservableProperty]private string _stripPrice="";
    [ObservableProperty]private string _stockUnit="";
    [ObservableProperty]private string _serials="";
    [ObservableProperty]private string _error="";
    [ObservableProperty]private bool _saved;
}
