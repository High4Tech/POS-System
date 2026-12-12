using CommunityToolkit.Mvvm.ComponentModel;
using SupermarketPos.Wpf.Localization;

namespace SupermarketPos.Wpf.ViewModels;

public sealed partial class ProductEditViewModel
{
    [ObservableProperty]private string _warrantyMode="duration";
    [ObservableProperty]private string _warrantyUnit="months";
    [ObservableProperty]private int _warrantyCount;
    [ObservableProperty]private DateTime? _warrantyDate;
    public bool WarrantyIsDuration=>WarrantyMode=="duration";
    public bool WarrantyIsFixed=>WarrantyMode=="fixed";
    public BusinessFormChoice[] WarrantyModes=>new[]{"duration","fixed"}.Select(c=>new BusinessFormChoice(c,LocalizationManager.Instance["Warranty_"+c])).ToArray();
    public BusinessFormChoice[] WarrantyUnits=>new[]{"days","months","years"}.Select(c=>new BusinessFormChoice(c,LocalizationManager.Instance["Warranty_"+c])).ToArray();
    public IEnumerable<int> WarrantyCounts=>Enumerable.Range(1,WarrantyUnit=="days"?3653:WarrantyUnit=="years"?10:120);
    partial void OnWarrantyModeChanged(string value){OnPropertyChanged(nameof(WarrantyIsDuration));OnPropertyChanged(nameof(WarrantyIsFixed));SyncWarrantyMonths();}
    partial void OnWarrantyUnitChanged(string value){if(!WarrantyCounts.Contains(WarrantyCount))WarrantyCount=0;OnPropertyChanged(nameof(WarrantyCounts));SyncWarrantyMonths();}
    partial void OnWarrantyCountChanged(int value)=>SyncWarrantyMonths();
    partial void OnWarrantyMonthsChanged(string value){if(WarrantyIsDuration&&WarrantyUnit=="months"&&int.TryParse(value,out var count)&&count>0)WarrantyCount=count;}
    private void SyncWarrantyMonths()=>WarrantyMonths=WarrantyEnabled&&WarrantyIsDuration&&WarrantyUnit!="days"?(WarrantyCount*(WarrantyUnit=="years"?12:1)).ToString(System.Globalization.CultureInfo.InvariantCulture):"0";
    private void LoadWarranty(SupermarketPos.Domain.Entities.Product? product)
    {
        WarrantyMode=product?.WarrantyFixedUntil is not null?"fixed":"duration";
        WarrantyUnit=product?.WarrantyDays>0?"days":"months";
        WarrantyCount=product?.WarrantyDays>0?product.WarrantyDays:product?.WarrantyMonths>0?product.WarrantyMonths:0;
        WarrantyDate=product?.WarrantyFixedUntil;
        _warrantyEnabled=product?.HasWarranty==true;OnPropertyChanged(nameof(WarrantyEnabled));SyncWarrantyMonths();
    }
    public int WarrantyDaysForSave=>WarrantyEnabled&&WarrantyIsDuration&&WarrantyUnit=="days"?WarrantyCount:0;
    public DateTime? WarrantyDateForSave=>WarrantyEnabled&&WarrantyIsFixed?WarrantyDate:null;
}
