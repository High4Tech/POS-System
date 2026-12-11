using CommunityToolkit.Mvvm.ComponentModel;
namespace SupermarketPos.Wpf.ViewModels;
public sealed partial class ProductBarcodeDraft:ObservableObject
{
    [ObservableProperty]private string _code="";
    [ObservableProperty]private string _unit="piece";
}
