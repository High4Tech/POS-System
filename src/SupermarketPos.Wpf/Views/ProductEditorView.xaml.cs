using System.Windows.Controls;

namespace SupermarketPos.Wpf.Views;

public partial class ProductEditorView : UserControl
{
    private bool _barcodeAttached;
    public ProductEditorView()
    {
        InitializeComponent();
        Loaded+=(_,_)=>{if(!_barcodeAttached&&DataContext is ViewModels.ProductsViewModel model){ProductNameSearch.Content=model.CreateProductSearch();model.EntrySaved+=FocusNext;model.AttachBarcodeField(BarcodeField);model.AttachBarcodeField(MedicineBarcodeField);model.AttachBarcodeField(MedicinePackBarcodeField,package:true);model.AttachBarcodeField(PackageBarcodeField,package:true);_barcodeAttached=true;}};
        Unloaded+=(_,_)=>{if(DataContext is ViewModels.ProductsViewModel model)model.EntrySaved-=FocusNext;_barcodeAttached=false;};
    }
    private void FocusNext()=>Dispatcher.BeginInvoke(new Action(()=>
    {
        if(DataContext is not ViewModels.ProductsViewModel{IsEditorOpen:true} model)return;
        if(model is {IsPharmacy:true,MedicineNameSearch:MedicineSearchBox medicine})medicine.Input.Focus();
        else if(model.Editor.ShowBarcode)BarcodeField.Focus();else if(ProductNameSearch.Content is ComboBox input)input.Focus();
    }));
}
