using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Extensions.DependencyInjection;
using SupermarketPos.Wpf;
using SupermarketPos.Wpf.Common;
using SupermarketPos.Wpf.Localization;
using SupermarketPos.Wpf.ViewModels;
using SupermarketPos.Wpf.Views;

internal static partial class Program
{
    private static void InventoryFilterLayoutChecks(ProductsView view,ProductsViewModel model,Window window,string screens)
    {
        Assert(!Descendants(view).OfType<CheckBox>().Any(c=>c.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.ParentBinding.Path.Path=="LowStockOnly"),"Inventory has no duplicate low-stock checkbox");
        var summary=(TextBlock)view.FindName("InventorySummary");var filters=(ScrollViewer)view.FindName("InventoryFilters");
        Assert(summary.Parent==filters.Parent&&summary.TransformToAncestor(view).Transform(new Point()).X>=filters.TransformToAncestor(view).Transform(new Point(filters.ActualWidth,0)).X,"Inventory count and quantity sit to the right of the filter row");
        model.StockState="low";Pump();var rows=model.VisibleProducts.Cast<ProductRowViewModel>().ToArray();
        Assert(rows.Length>0&&rows.All(r=>r.IsLowStock),"Stock dropdown retains the low-stock filter");
        model.StockState="all";Pump();Assert(model.VisibleProducts.Cast<ProductRowViewModel>().Count()>rows.Length,"All stock restores products after the low-stock filter");
        var table=(DataGrid)view.FindName("InventoryTable");var bar=(DockPanel)view.FindName("InventoryFilterBar");
        Assert(table.TransformToAncestor(view).Transform(new Point()).Y-bar.TransformToAncestor(view).Transform(new Point(0,bar.ActualHeight)).Y<12,"Empty selection and message areas leave no gap above the inventory table");
        Capture(window,System.IO.Path.Combine(screens,"inventory-filter-summary.png"));
    }
    private static void ProductFormCorrectionChecks(IServiceProvider sp,MainWindow window,ProductsView view,ProductsViewModel model,string screens)
    {
        var login=new LoginView{DataContext=sp.GetRequiredService<MainViewModel>().Login};
        sp.GetRequiredService<MainViewModel>().Login.Username="admin";
        var loginWindow=new Window{Content=login,Width=500,Height=700};loginWindow.Show();loginWindow.Activate();Pump();
        var username=(TextBox)login.FindName("UsernameField");Assert(username.IsKeyboardFocused&&username.SelectedText=="admin","Sign-in focuses and selects the username for immediate typing");loginWindow.Close();window.Activate();
        window.WindowState=WindowState.Normal;window.Width=1100;window.Height=760;Pump();
        var editor=Descendants(view).OfType<ProductEditorView>().Single();var scroll=(ScrollViewer)editor.FindName("EditorScroll");
        var details=Descendants(editor).OfType<Expander>().Single(e=>e.IsVisible);var card=(Border)view.FindName("ProductDialogCard");var width=card.ActualWidth;
        model.Editor.TrackSerial=true;model.Editor.WarrantyEnabled=true;details.IsExpanded=true;Pump();
        Assert(Math.Abs(card.ActualWidth-width)<1&&!Ancestors(editor).OfType<Viewbox>().Any(),"Expanding Details preserves form width and text scale");
        Assert(scroll.ScrollableHeight>0,"Expanded form scrolls at the available height");
        var footer=(Border)editor.FindName("ActionFooter");var save=(Button)editor.FindName("SaveProductButton");
        Assert(Descendants(footer).OfType<TextBlock>().Any(t=>t.GetBindingExpression(TextBlock.TextProperty)?.ParentBinding.Path.Path=="ProductError"),"Validation errors remain visible in the sticky action area");
        var footerTop=footer.TransformToAncestor(editor).Transform(new Point()).Y;scroll.ScrollToEnd();Pump();
        Assert(Math.Abs(footer.TransformToAncestor(editor).Transform(new Point()).Y-footerTop)<1&&footer.ActualHeight>0,"Footer stays visible while the body scrolls");
        Assert(Math.Abs(save.ActualWidth-(footer.ActualWidth-footer.Padding.Left-footer.Padding.Right))<1&&footer.Background is not null,"Save Product spans the complete action area on its own background");
        var paths=Descendants(editor).OfType<TextBox>().Select(t=>t.GetBindingExpression(TextBox.TextProperty)?.ParentBinding.Path.Path).ToArray();
        Assert(!paths.Any(p=>p is "Editor.Sku" or "Editor.BatchLot" or "Editor.CatalogDetails"),"SKU, lot and free-text catalog details are absent from the form");
        Assert(!Descendants(editor).OfType<TextBlock>().Any(t=>t.IsVisible&&t.Text==LocalizationManager.Instance["Trade_SerialHelp"]),"IMEI guidance is available through hover rather than a paragraph");
        Assert(Descendants(editor).OfType<SupermarketPos.Wpf.Views.FieldInfo>().Single().ToolTip is ToolTip,"IMEI help uses a native hover tooltip");
        Assert(Descendants(editor).OfType<ComboBox>().Count(c=>c.IsVisible&&c.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.ParentBinding.Path.Path=="Editor.CategoryId")==1,"Exactly one visible category selector is present");
        Assert(model.Editor[nameof(ProductEditViewModel.WarrantyCount)]==LocalizationManager.Instance["Validation_Required"],"Enabling warranty does not invent a duration");
        model.Editor.WarrantyUnit="years";model.Editor.WarrantyCount=2;Assert(model.Editor.WarrantyMonths=="24","Year selections retain calendar-month warranty semantics");
        model.Editor.WarrantyUnit="days";model.Editor.WarrantyCount=45;Assert(model.Editor.WarrantyDaysForSave==45&&model.Editor.WarrantyMonths=="0","Day selections remain exact days");
        Pump();Capture(window,System.IO.Path.Combine(screens,"product-warranty-days.png"));
        model.Editor.WarrantyMode="fixed";model.Editor.WarrantyDate=new DateTime(2030,6,1);Assert(model.Editor.WarrantyDateForSave==new DateTime(2030,6,1)&&model.Editor.WarrantyDaysForSave==0,"Fixed warranty expiry is a separate calendar selection");
        Pump();Assert(Descendants(editor).OfType<DatePicker>().Any(p=>p.IsVisible&&p.GetBindingExpression(DatePicker.SelectedDateProperty)?.ParentBinding.Path.Path=="Editor.WarrantyDate"),"Fixed-date warranty displays its calendar field");
        Capture(window,System.IO.Path.Combine(screens,"product-form-expanded-sticky.png"));
        model.Editor.WarrantyEnabled=false;model.Editor.TrackSerial=false;details.IsExpanded=false;scroll.ScrollToTop();window.WindowState=WindowState.Maximized;Pump();
    }
    private static IEnumerable<DependencyObject> Ancestors(DependencyObject item)
    {
        for(var parent=System.Windows.Media.VisualTreeHelper.GetParent(item);parent is not null;parent=System.Windows.Media.VisualTreeHelper.GetParent(parent))yield return parent;
    }
    private static async Task ProductCardCorrectionChecks(PosView view,PosViewModel model,string screens,Window window)
    {
        var product=model.ProductTiles.First(t=>t.Product.StockQuantity>5&&t.Product.UnitPrice>0).Product;
        model.SearchText=product.Name;Pump();
        Border Card()=>Descendants(view).OfType<Border>().First(b=>b.DataContext is RegisterProductTile tile&&tile.Product.Id==product.Id&&System.Windows.Data.BindingOperations.GetMultiBindingExpression(b,FrameworkElement.WidthProperty) is not null);
        async Task ClickCard(){Card().RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,0,MouseButton.Left){RoutedEvent=UIElement.MouseLeftButtonUpEvent});if(model.AddFromResultsCommand.ExecutionTask is{} task)await task;Pump();}
        await ClickCard();await ClickCard();Assert(model.Lines.Single().Line.Quantity==2&&((RegisterProductTile)Card().DataContext).CartQuantity==2,"Clicking the product card body increments its cart quantity on every click");
        var plus=Descendants(Card()).OfType<Button>().Single(b=>Equals(b.Content,"+"));typeof(Button).GetMethod("OnClick",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(plus,null);if(model.AddFromResultsCommand.ExecutionTask is{} add)await add;Pump();
        Assert(model.Lines.Single().Line.Quantity==3,"The plus button adds once without a duplicate card click");
        var container=(Border)view.FindName("CartContainer");var table=(DataGrid)view.FindName("CartTable");
        Assert(container.BorderThickness==new Thickness(0)&&container.Padding==new Thickness(0)&&Math.Abs(table.TransformToAncestor(container).Transform(new Point()).X)<1,"Cart frame is removed and the table begins at the container edge");
        Assert(((ScrollViewer)view.FindName("ProductResults")).Padding.Left>=12,"Product cards retain their content padding");
        Capture(window,System.IO.Path.Combine(screens,"sales-card-padding-and-cart.png"));model.RemoveLineCommand.Execute(model.Lines.Single());model.SearchText="";
    }
}
