using System.ComponentModel;
using System.Windows;
using SupermarketPos.Wpf.ViewModels;

namespace SupermarketPos.Wpf.Views;

public partial class ScannedProductWindow : Window
{
    private readonly ProductsViewModel _model;

    public ScannedProductWindow(ProductsViewModel model)
    {
        InitializeComponent();
        SizeToContent=SizeToContent.Manual;
        Width=Math.Min(900,SystemParameters.WorkArea.Width-40);Height=Math.Min(900,SystemParameters.WorkArea.Height-40);
        _model = model;
        DataContext = model;
        _model.PropertyChanged += CloseWhenEditorFinishes;
    }

    private void CloseWhenEditorFinishes(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(ProductsViewModel.IsEditorOpen) || _model.IsEditorOpen) return;
        DialogResult = _model.ProductSaved;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_model.IsEditorOpen && _model.SaveCommand.IsRunning)
            e.Cancel = true;
        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        _model.PropertyChanged -= CloseWhenEditorFinishes;
        if (_model.IsEditorOpen) _model.CancelEditCommand.Execute(null);
        base.OnClosed(e);
    }
}
