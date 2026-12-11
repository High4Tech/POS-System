using CommunityToolkit.Mvvm.Input;
using SupermarketPos.Infrastructure.Business;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Views;
namespace SupermarketPos.Wpf.ViewModels;
public sealed partial class ProductsViewModel
{
    private readonly RetailInventory _retailInventory;
    private readonly RetailReferenceCatalog _retailCatalog;
    [RelayCommand]private Task BrowseRetailTemplateAsync()=>QuickEntryCommand.ExecuteAsync(null);
    [RelayCommand]private async Task LoadRetailCategoriesAsync()
    {
        if(IsPharmacy||!CanManageStock)return;
        try{var count=await _retailInventory.LoadCategoryTemplateAsync();ImportMessage=count+" · "+Localization.LocalizationManager.Instance["Settings_Saved"];await RefreshAsync();}
        catch(Exception e){ImportError=Localization.LocalizationManager.Instance[e.Message];}
    }
}
